// Native mouse policy. Selection expansion and input encoding remain Microsoft's.
HRESULT HwndTerminal::MyTermConfigureMouse(int selection, int scrolling, bool disableBell)
{
    RETURN_HR_IF(E_INVALIDARG, selection < 0 || selection > 2 || scrolling < 0 || scrolling > 2);
    const auto lock = _terminal->LockForWriting();
    if (!_myTermMouseConfigured) _myTermOriginalDelimiters = _terminal->MyTermWordDelimiters();
    if (_myTermScrollMode != scrolling) _myTermWheelRemainder = 0;
    if (_myTermSelectionMode != selection) { _myTermWordSelected = false; _myTermRepeatWord = false; _multiClickCounter = 0; _lastMouseClickPos = { -1, -1 }; }
    _myTermSelectionMode = selection; _myTermScrollMode = scrolling; _myTermDisableBell = disableBell; _myTermMouseConfigured = true;
    _terminal->MyTermWordDelimiters(selection == 0 ? _myTermOriginalDelimiters : L" \t\r\n");
    _terminal->SetWarningBellCallback([this]() { if (!_myTermDisableBell) MessageBeep(MB_OK); });
    return S_OK;
}
void HwndTerminal::_myTermSelectionStarted(til::point cell, unsigned int clicks)
{
    _myTermLogicalLineSelected = false;
    if (clicks == 1)
    {
        auto bufferCell = cell; bufferCell.y += _terminal->GetViewport().Top();
        _myTermRepeatWord = _myTermWordSelected && _terminal->IsSelectionActive() && bufferCell >= _terminal->GetSelectionAnchor() && bufferCell < _terminal->GetSelectionEnd();
        _myTermWordSelected = false;
    }
    if (clicks >= 2)
    {
        const bool line = _myTermSelectionMode == 1 || clicks >= 3 || (_myTermSelectionMode == 2 && _myTermRepeatWord);
        if (line) _myTermSelectLine(cell);
        else _terminal->MultiClickSelection(cell, ::Terminal::SelectionExpansion::Word);
        _myTermWordSelected = !line;
    }
}
void HwndTerminal::_myTermSelectionReleased(LPARAM)
{
    if (!_terminal || _myTermSelectionMode != 1 || _multiClickCounter != 1 || !_singleClickTouchdownPos || GetKeyState(VK_MENU) < 0) return;
    const auto lock = _terminal->LockForWriting();
    const til::size size{ _actualFont.GetSize() }; if (size.area() == 0) return;
    _terminal->MultiClickSelection(*_singleClickTouchdownPos / size, ::Terminal::SelectionExpansion::Word);
    _myTermWordSelected = true; _renderer->TriggerSelection();
}
bool HwndTerminal::MyTermWheel(WPARAM wParam, LPARAM lParam)
{
    if (!_terminal || GetKeyState(VK_SHIFT) < 0 || GetKeyState(VK_MENU) < 0) return false;
    bool alternate, tracking, alternateScroll;
    { const auto lock = _terminal->LockForReading(); alternate = _terminal->MyTermIsAlternate(); tracking = _terminal->IsTrackingMouseInput(); alternateScroll = _terminal->ShouldSendAlternateScroll(WM_MOUSEWHEEL, GET_WHEEL_DELTA_WPARAM(wParam)); }
    if (!tracking && (!alternate || !alternateScroll)) { _myTermWheelRemainder = 0; return false; }
    _myTermWheelRemainder += GET_WHEEL_DELTA_WPARAM(wParam);
    const int steps = std::clamp(_myTermWheelRemainder / WHEEL_DELTA, -10, 10); _myTermWheelRemainder %= WHEEL_DELTA;
    const auto direction = steps >= 0 ? WHEEL_DELTA : -WHEEL_DELTA;
    for (int n = 0; n < std::abs(steps); ++n)
    {
        if (alternate && _myTermScrollMode == 2)
        {
            for (const bool down : { true, false })
            {
                ::Microsoft::Console::VirtualTerminal::TerminalInput::OutputType text;
                { const auto lock = _terminal->LockForWriting(); text = _terminal->SendKeyEvent(steps > 0 ? VK_PRIOR : VK_NEXT, 0, {}, down); }
                if (text) _WriteTextToConnection(*text);
            }
        }
        else for (int k = 0; k < (alternate && _myTermScrollMode == 1 ? 4 : 1); ++k)
        {
            POINT point{ GET_X_LPARAM(lParam), GET_Y_LPARAM(lParam) }; ScreenToClient(_hwnd.get(), &point);
            const til::size font{ _actualFont.GetSize() }; if (font.area() == 0) return true;
            const ::Microsoft::Console::VirtualTerminal::TerminalInput::MouseButtonState buttons{ GetKeyState(VK_LBUTTON)<0,GetKeyState(VK_MBUTTON)<0,GetKeyState(VK_RBUTTON)<0 };
            ::Microsoft::Console::VirtualTerminal::TerminalInput::OutputType text;
            { const auto lock = _terminal->LockForReading(); text = _terminal->SendMouseEvent(til::point{ point.x, point.y } / font,WM_MOUSEWHEEL,{},static_cast<short>(direction),buttons); }
            if(text)_WriteTextToConnection(*text);
        }
    }
    return true;
}
extern "C" __declspec(dllexport) HRESULT __stdcall MyTermConfigureMouse(void* terminal, int selection, int scrolling, int disableBell)
try { RETURN_HR_IF_NULL(E_INVALIDARG, terminal); return static_cast<HwndTerminal*>(terminal)->MyTermConfigureMouse(selection, scrolling, disableBell != 0); } CATCH_RETURN()
extern "C" __declspec(dllexport) int __stdcall MyTermMouseWheel(void* terminal, uintptr_t wParam, intptr_t lParam)
try { return terminal && static_cast<HwndTerminal*>(terminal)->MyTermWheel(static_cast<WPARAM>(wParam), static_cast<LPARAM>(lParam)) ? 1 : 0; } catch (...) { return 0; }

const wchar_t* HwndTerminal::MyTermSelectionText()
{
    const auto lock = _terminal->LockForWriting();
    const bool logical = _myTermLogicalLineSelected && _terminal->IsSelectionActive() && _terminal->GetSelectionAnchor() == _myTermLineStart && _terminal->GetSelectionEnd() == _myTermLineEnd;
    const auto data = _terminal->RetrieveSelectedTextFromBuffer(logical);
    return wil::make_cotaskmem_string_nothrow(data.plainText.c_str()).release();
}
extern "C" __declspec(dllexport) const wchar_t* __stdcall MyTermSelectionText(void* terminal)
try { return terminal ? static_cast<HwndTerminal*>(terminal)->MyTermSelectionText() : nullptr; } catch (...) { return nullptr; }
extern "C" __declspec(dllexport) void __stdcall MyTermClearSelection(void* terminal)
try { if (terminal) static_cast<HwndTerminal*>(terminal)->MyTermClearSelection(); } catch (...) {}

// Selection policy over Microsoft's existing cell buffer, not a VT/layout engine.
// Full-screen redraws may erase wrap metadata. Recover only an unbroken run at
// the full terminal edge with matching attributes; visible pane borders opt out.
void HwndTerminal::_myTermSelectLine(til::point cell)
{
    auto& buffer = _terminal->GetTextBuffer();
    const auto width = buffer.GetSize().Width();
    const auto height = buffer.GetSize().Height();
    const auto top = _terminal->GetViewport().Top();
    const auto connects = [&](int y) {
        const auto& row = buffer.GetRowByOffset(y);
        if (row.WasWrapForced()) return true;
        if (!_terminal->MyTermIsAlternate()) return false;
        const auto& next = buffer.GetRowByOffset(y + 1);
        const auto firstText = row.GetText(), nextText = next.GetText();
        if (row.GetLastNonSpaceColumn() < width || firstText.empty() || nextText.empty()) return false;
        const auto separator = [](std::wstring_view text) { return text.find_first_of(L"|\u2502\u2503\u2551") != std::wstring_view::npos; };
        if (separator(firstText) || separator(nextText) || iswspace(firstText.back()) || iswspace(nextText.front())) return false;
        return row.GetAttrByColumn(width - 1) == next.GetAttrByColumn(0);
    };
    int first = std::clamp<int>(cell.y + top, 0, height - 1), last = first;
    int left = 0, right = width - 1;
    if (_terminal->MyTermIsAlternate())
    {
        const auto& row = buffer.GetRowByOffset(first);
        for (int x = 0; x < width; ++x)
        {
            const auto glyph = row.GlyphAt(x);
            if (glyph.find_first_of(L"\u2502\u2503\u2551") == std::wstring_view::npos) continue;
            if (x < cell.x) left = x + 1;
            else if (x > cell.x) { right = x - 1; break; }
        }
    }
    if (left == 0 && right == width - 1)
    {
        while (first > 0 && connects(first - 1)) --first;
        while (last + 1 < height && connects(last)) ++last;
    }
    _terminal->SetSelectionAnchor({ left, first - top });
    _terminal->SetSelectionEnd({ right, last - top }, ::Terminal::SelectionExpansion::Char);
    _myTermLineStart = _terminal->GetSelectionAnchor(); _myTermLineEnd = _terminal->GetSelectionEnd();
    _myTermLogicalLineSelected = true;
}
