// MyTerm native keyword decoration. Microsoft upstream files retain their MIT notices.
// Original cell attributes are restored BEFORE every write and resize. Neither
// incoming/output text nor the parser's current rendition attributes are rewritten.
static bool MyTermWordCharacter(wchar_t character)
{
    WORD type{};
    return character == L'_' || (GetStringTypeW(CT_CTYPE1, &character, 1, &type) && (type & (C1_ALPHA | C1_DIGIT)));
}

void HwndTerminal::_myTermRestore()
{
    auto& buffer = _terminal->GetTextBuffer();
    if (_myTermOriginalBuffer == &buffer)
    {
        for (const auto& original : _myTermOriginal)
        {
            buffer.GetMutableRowByOffset(original.row).ReplaceAttributes(original.column, original.column + 1, original.attributes);
        }
    }
    _myTermOriginal.clear();
    _myTermOriginalBuffer = nullptr;
    _myTermViewportTop = -1;
}

void HwndTerminal::_myTermDecorate()
{
    if (_myTermRules.empty() || (!(_myTermOptions & 2) && _terminal->MyTermIsAlternate())) return;
    auto& buffer = _terminal->GetTextBuffer();
    const auto viewport = _terminal->GetViewport();
    const int width = viewport.Width();
    const int height = viewport.Height();
    if (width <= 0 || height <= 0 || static_cast<int64_t>(width) * height > 1048576) return;
    _myTermOriginalBuffer = &buffer;
    _myTermViewportTop = viewport.Top();
    std::vector<unsigned char> assigned(static_cast<size_t>(width) * height);
    size_t longest = 1;
    for (const auto& rule : _myTermRules) longest = std::max(longest, rule.term.size());
    const int lastRow = std::min(viewport.BottomInclusive(), buffer.GetSize().Height() - 1);
    for (const auto& rule : _myTermRules)
    {
        // Look behind the viewport for matches that wrap onto its first row.
        for (int line = std::max(0, viewport.Top() - static_cast<int>(longest)); line <= lastRow; ++line)
        {
            const auto& first = buffer.GetRowByOffset(line);
            const auto firstText = first.GetText();
            std::wstring text(firstText);
            struct Piece { int row; size_t offset; size_t length; };
            std::vector<Piece> pieces{ { line, 0, firstText.size() } };
            int next = line;
            while (text.size() < firstText.size() + longest + 1 && buffer.GetRowByOffset(next).WasWrapForced() && next + 1 < buffer.GetSize().Height())
            {
                const auto tail = buffer.GetRowByOffset(++next).GetText();
                pieces.push_back({ next, text.size(), tail.size() });
                text.append(tail);
                if (pieces.size() > 130) break;
            }
            size_t position = 0;
            while (position < firstText.size())
            {
                const auto found = FindStringOrdinal(FIND_FROMSTART, text.data() + position, gsl::narrow_cast<int>(text.size() - position), rule.term.data(), gsl::narrow_cast<int>(rule.term.size()), !(rule.flags & 1));
                if (found < 0) break;
                const size_t begin = position + found;
                const size_t end = begin + rule.term.size();
                position = begin + std::max<size_t>(1, rule.term.size());
                if (begin >= firstText.size()) break;
                bool before = begin > 0 && MyTermWordCharacter(text[begin - 1]);
                if (begin == 0 && line > 0 && buffer.GetRowByOffset(line - 1).WasWrapForced())
                {
                    const auto preceding = buffer.GetRowByOffset(line - 1).GetText();
                    before = !preceding.empty() && MyTermWordCharacter(preceding.back());
                }
                if ((rule.flags & 2) && (before || (end < text.size() && MyTermWordCharacter(text[end])))) continue;
                std::vector<MyTermOriginal> cells;
                bool conflict = false;
                for (const auto& piece : pieces)
                {
                    if (piece.row < viewport.Top() || piece.row > lastRow || begin >= piece.offset + piece.length || end <= piece.offset) continue;
                    const auto& row = buffer.GetRowByOffset(piece.row);
                    const auto firstChar = static_cast<ptrdiff_t>(begin > piece.offset ? begin - piece.offset : 0);
                    const auto lastChar = static_cast<ptrdiff_t>(std::min(end - piece.offset, piece.length) - 1);
                    const int left = std::max(viewport.Left(), row.GetLeadingColumnAtCharOffset(firstChar));
                    const int right = std::min(viewport.RightExclusive(), row.GetTrailingColumnAtCharOffset(lastChar) + 1);
                    for (int column = left; column < right; ++column)
                    {
                        const auto index = static_cast<size_t>(piece.row - viewport.Top()) * width + column - viewport.Left();
                        auto attributes = row.GetAttrByColumn(column);
                        if (assigned[index] || ((_myTermOptions & 1) && !attributes.GetForeground().IsDefault())) { conflict = true; break; }
                        cells.push_back({ piece.row, column, attributes });
                    }
                    if (conflict) break;
                }
                if (conflict) continue;
                for (const auto& cell : cells)
                {
                    _myTermOriginal.push_back(cell);
                    auto attributes = cell.attributes;
                    attributes.SetForeground(rule.color);
                    buffer.GetMutableRowByOffset(cell.row).ReplaceAttributes(cell.column, cell.column + 1, attributes);
                    assigned[static_cast<size_t>(cell.row - viewport.Top()) * width + cell.column - viewport.Left()] = 1;
                }
            }
        }
    }
}

HRESULT HwndTerminal::MyTermSetRules(const wchar_t* const* terms, const uint32_t* colors, const uint32_t* flags, uint32_t count, uint32_t options)
{
    RETURN_HR_IF(E_INVALIDARG, count > 1024 || (options & ~3u) || (count && (!terms || !colors || !flags)));
    std::vector<MyTermRule> rules;
    for (uint32_t i = 0; i < count; ++i)
    {
        RETURN_HR_IF(E_INVALIDARG, !terms[i] || (flags[i] & ~3u));
        const auto length = wcsnlen_s(terms[i], 129);
        RETURN_HR_IF(E_INVALIDARG, length == 0 || length > 128);
        rules.push_back({ std::wstring(terms[i], length), colors[i], flags[i] });
    }
    const auto lock = _terminal->LockForWriting();
    _myTermRestore(); _myTermRules = std::move(rules); _myTermOptions = options;
    _myTermDecorate(); _renderer->TriggerRedrawAll();
    return S_OK;
}

void HwndTerminal::MyTermRefreshKeywords()
{
    const auto lock = _terminal->LockForWriting();
    if (!_myTermRules.empty() && _terminal->GetViewport().Top() != _myTermViewportTop)
    {
        _myTermRestore(); _myTermDecorate(); _renderer->TriggerRedrawAll();
    }
}

extern "C" __declspec(dllexport) uint32_t __stdcall MyTermNativeApiVersion() { return 2; }
extern "C" __declspec(dllexport) HRESULT __stdcall MyTermSetKeywordRules(void* terminal, const wchar_t* const* terms, const uint32_t* colors, const uint32_t* flags, uint32_t count, uint32_t options)
try { RETURN_HR_IF_NULL(E_INVALIDARG, terminal); return static_cast<HwndTerminal*>(terminal)->MyTermSetRules(terms, colors, flags, count, options); } CATCH_RETURN()
extern "C" __declspec(dllexport) HRESULT __stdcall MyTermRefreshKeywords(void* terminal)
try { RETURN_HR_IF_NULL(E_INVALIDARG, terminal); static_cast<HwndTerminal*>(terminal)->MyTermRefreshKeywords(); return S_OK; } CATCH_RETURN()

HRESULT HwndTerminal::MyTermFind(LPCWSTR query, uint32_t flags, int* count, int* current)
{
    RETURN_HR_IF(E_INVALIDARG, !query || !count || !current || wcsnlen_s(query, 1025) > 1024);
    const auto lock = _terminal->LockForWriting();
    _myTermRestore();
    const auto options = flags & 1 ? SearchFlag::None : SearchFlag::CaseInsensitive;
    const bool reverse = (flags & 2) != 0;
    if ((flags & 4) || _myTermSearch.IsStale(*_terminal, query, options)) _myTermSearch.Reset(*_terminal, query, options, reverse);
    else _myTermSearch.FindNext(reverse);
    _myTermSearch.SelectCurrent();
    *count = gsl::narrow_cast<int>(_myTermSearch.Results().size());
    *current = gsl::narrow_cast<int>(_myTermSearch.CurrentMatch());
    _terminal->SetSearchHighlights(_myTermSearch.Results());
    _terminal->SetSearchHighlightFocused(*current < 0 ? SIZE_MAX : static_cast<size_t>(*current));
    _terminal->ScrollToSearchHighlight(0);
    _myTermDecorate(); _renderer->TriggerRedrawAll();
    return S_OK;
}

extern "C" __declspec(dllexport) HRESULT __stdcall MyTermFind(void* terminal, LPCWSTR query, uint32_t flags, int* count, int* current)
try { RETURN_HR_IF_NULL(E_INVALIDARG, terminal); return static_cast<HwndTerminal*>(terminal)->MyTermFind(query, flags, count, current); } CATCH_RETURN()

HRESULT HwndTerminal::MyTermConfigure(int history, bool brightBold)
{
    RETURN_HR_IF(E_INVALIDARG, history < 0 || history > 32700);
    const auto lock = _terminal->LockForWriting();
    _myTermRestore();
    RETURN_IF_FAILED(_terminal->MyTermSetHistory(history));
    auto& settings = _terminal->GetRenderSettings();
    settings.SetRenderMode(Microsoft::Console::Render::RenderSettings::Mode::IntenseIsBright, brightBold);
    settings.SetRenderMode(Microsoft::Console::Render::RenderSettings::Mode::IntenseIsBold, true);
    _myTermDecorate(); _renderer->TriggerRedrawAll();
    return S_OK;
}
extern "C" __declspec(dllexport) HRESULT __stdcall MyTermConfigure(void* terminal, int history, int brightBold)
try { RETURN_HR_IF_NULL(E_INVALIDARG, terminal); return static_cast<HwndTerminal*>(terminal)->MyTermConfigure(history, brightBold != 0); } CATCH_RETURN()
