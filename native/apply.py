"""Apply bounded MyTerm extensions to the pinned Microsoft Terminal source cache.

Only exact upstream input hashes or this patch's own already-patched files are
accepted. No parser/text-layout implementation is replaced.
"""
from pathlib import Path
import hashlib
import shutil
import sys

root = Path(__file__).resolve().parent
source = Path(sys.argv[1]).resolve()
checks = {
    'src/cascadia/TerminalCore/TerminalApi.cpp': '2d268c765ecf5f4a8ffdcaaab16071131102709fcdf794760a819c29ade01bce',
    'src/types/UiaTextRangeBase.cpp': '8e1ce2ac05357a45a7637cbd2fc0e1c57de0003205f8e9963b82422f990b00bf',
    'src/terminal/adapter/adaptDispatch.cpp': '08ec2ebffaadc0f4c7470aacb013bf5b46b4c50cd156d8eb49936ef805d0f1ff',
    'src/buffer/out/textBuffer.cpp': 'dc25f6e18843c2edad5c74ca32a16e376d3c03b227fc2a35cda3735c4b3061ad',
    'src/cascadia/TerminalControl/HwndTerminalAutomationPeer.hpp': '2fdfd43e917cd0db5688b128b72bf054deed63d2d0d790f2368bc3658d057ba1',
    'src/types/ScreenInfoUiaProviderBase.cpp': 'b80e1d0d87b5737144bd2ef3e7a70ae28af83452f8fb20cae8f150f254a64b76',
    'src/cascadia/TerminalControl/HwndTerminal.hpp': '9b081708b2bc8bae8b63b6048a51be8d969cc1313d8378676aab25dbf45a33f7',
    'src/cascadia/TerminalControl/HwndTerminal.cpp': 'bc057edbe746318ba51185e73df08bc791f4d3339f13b39c744942a28fc8f40c',
    'src/cascadia/TerminalCore/Terminal.hpp': 'dee0a164738cc2c2af043804ef9700c8069032530b879701be0796aec1877562',
    'src/cascadia/TerminalCore/Terminal.cpp': 'a9e2e70d6ecd3aa1cbb80221be1c5531884a67e840d0f65362ed4669f89d5ae6',
    'src/cascadia/TerminalControl/HwndTerminalAutomationPeer.cpp': 'c7d9262f8e33db79ec7a414ec22b8607bd17d5eef7d3c873234e08c4b5f678da',
}
originals = {}
for relative, expected in checks.items():
    path = source / relative
    backup = path.with_name(path.name + '.myterm-original')
    data = backup.read_bytes() if backup.exists() else path.read_bytes()
    if hashlib.sha256(data).hexdigest() != expected:
        raise SystemExit('Unsupported upstream source: ' + relative)
    if not backup.exists():
        backup.write_bytes(data)
    originals[relative] = data.decode('utf-8-sig').replace('\r\n', '\n')

def replace(text, old, new, count=1):
    if text.count(old) != count:
        raise SystemExit('Upstream patch context changed: ' + old[:90])
    return text.replace(old, new)

# SAFEARRAY owns an AddRef; retain the local ComPtr and pass the COM interface,
# rather than a detached implementation pointer. Matches upstream ownership fix.
uia = replace(originals['src/types/ScreenInfoUiaProviderBase.cpp'], 'range.Detach()', 'static_cast<ITextRangeProvider*>(range.Get())', 2)
(source / 'src/types/ScreenInfoUiaProviderBase.cpp').write_text(uia, encoding='utf-8')

header = originals['src/cascadia/TerminalControl/HwndTerminal.hpp']
header = replace(header, '#include "../../buffer/out/textBuffer.hpp"', '#include "../../buffer/out/textBuffer.hpp"\n#include "../../buffer/out/search.h"')
header = replace(header, 'private:\n    struct TsfDataProvider', '#include "MyTermKeywordDeclarations.inc"\nprivate:\n    struct TsfDataProvider')
cpp = originals['src/cascadia/TerminalControl/HwndTerminal.cpp']
cpp = replace(cpp, '    _terminal->ClearSelection();\n\n    RETURN_IF_FAILED(_renderEngine->SetWindowSize(windowSize));', '    _myTermRestore();\n    _terminal->ClearSelection();\n\n    RETURN_IF_FAILED(_renderEngine->SetWindowSize(windowSize));')
cpp = replace(cpp, '    dimensions->height = size.height;\n\n    return S_OK;', '    dimensions->height = size.height;\n    _myTermDecorate();\n    return S_OK;')
cpp = replace(cpp, '    _terminal->Write(data);', '    _myTermRestore();\n    _terminal->Write(data);\n    _myTermDecorate();\n    if (!_myTermRules.empty()) _renderer->TriggerRedrawAll();')
cpp = replace(cpp, '        auto& renderSettings = publicTerminal->_terminal->GetRenderSettings();', '        publicTerminal->_myTermRestore();\n        auto& renderSettings = publicTerminal->_terminal->GetRenderSettings();')
cpp = replace(cpp, '    if (publicTerminal)\n    {\n', '    if (publicTerminal)\n    {\n        if (uMsg == WM_APP + 0x54D)\n        {\n            const auto owner = GetAncestor(hwnd, GA_ROOT);\n            if (reinterpret_cast<WPARAM>(publicTerminal->_uiaProvider.Get()) != wParam || !IsWindowVisible(hwnd) || !IsWindowEnabled(owner) || GetAncestor(GetForegroundWindow(), GA_ROOT) != owner) return 0;\n            ::SetFocus(hwnd);\n            return GetFocus() == hwnd;\n        }\n')
cpp = replace(cpp, '            _uiaEngine = std::make_unique', '            _uiaProvider->MyTermSetWindow(_hwnd.get());\n            _uiaEngine = std::make_unique')
peer_header = originals['src/cascadia/TerminalControl/HwndTerminalAutomationPeer.hpp']
peer_header = replace(peer_header, '    void RecordKeyEvent(const WORD vkey);', '    void RecordKeyEvent(const WORD vkey);\n    void MyTermSetWindow(HWND window) noexcept { _myTermWindow = window; }\n    IFACEMETHODIMP SetFocus() noexcept override;')
peer_header = replace(peer_header, '    bool _notificationsUnavailable{};', '    bool _notificationsUnavailable{};\n    HWND _myTermWindow{};')
(source / 'src/cascadia/TerminalControl/HwndTerminalAutomationPeer.hpp').write_text(peer_header, encoding='utf-8')
peer_cpp = originals['src/cascadia/TerminalControl/HwndTerminalAutomationPeer.cpp']
peer_cpp = replace(peer_cpp, '    if (propertyId == UIA_ClassNamePropertyId)', '    if (propertyId == UIA_HasKeyboardFocusPropertyId)\n    {\n        GUITHREADINFO info{ sizeof(info) };\n        pVariant->vt = VT_BOOL;\n        pVariant->boolVal = GetGUIThreadInfo(GetWindowThreadProcessId(_myTermWindow, nullptr), &info) && info.hwndFocus == _myTermWindow ? VARIANT_TRUE : VARIANT_FALSE;\n    }\n    else if (propertyId == UIA_ClassNamePropertyId)')
peer_cpp += '\n#include "MyTermUiaFocus.inc"\n'
cpp = replace(cpp, '            publicTerminal->_singleClickTouchdownPos = std::nullopt;', '            publicTerminal->_myTermSelectionReleased(lParam);\n            publicTerminal->_singleClickTouchdownPos = std::nullopt;')
start = cpp.index('    // This formula enables the number of clicks')
end = cpp.index('    this->_renderer->TriggerSelection();', start)
cpp = cpp[:start] + "    _myTermSelectionStarted(cursorPosition / fontSize, clickCount);\n    if (clickCount == 1)\n    {\n        _terminal->ClearSelection();\n    }\n    _singleClickTouchdownPos = cursorPosition;\n    _lastMouseClickTimestamp = std::chrono::steady_clock::now();\n    _lastMouseClickPos = cursorPosition;\n" + cpp[end:]
# Classify real input by its Windows queue timestamp, not dispatcher latency.
header = replace(header, 'std::chrono::steady_clock::time_point _lastMouseClickTimestamp{};', 'DWORD _lastMouseClickTimestamp{};')
header = replace(header, '_NumberOfClicks(til::point clickPos, std::chrono::steady_clock::time_point clickTime)', '_NumberOfClicks(til::point clickPos, DWORD clickTime)')
cpp = replace(cpp, '_NumberOfClicks(til::point point, std::chrono::steady_clock::time_point timestamp)', '_NumberOfClicks(til::point point, DWORD timestamp)')
cpp = replace(cpp, 'const auto delta{ timestamp - _lastMouseClickTimestamp };', 'const auto delta{ std::chrono::milliseconds{ static_cast<DWORD>(timestamp - _lastMouseClickTimestamp) } };')
cpp = replace(cpp, '_NumberOfClicks(cursorPosition, std::chrono::steady_clock::now())', '_NumberOfClicks(cursorPosition, static_cast<DWORD>(GetMessageTime()))')
cpp = replace(cpp, '_lastMouseClickTimestamp = std::chrono::steady_clock::now();', '_lastMouseClickTimestamp = static_cast<DWORD>(GetMessageTime());')
cpp += '\n#include "MyTermKeywords.inc"\n'
cpp += '\n#include "MyTermMouse.inc"\n#include "MyTermDrag.inc"\n'
cpp = replace(cpp, '        if (_IsMouseMessage(uMsg))', '        if (publicTerminal->_myTermPreferredMouse(uMsg, wParam, lParam)) return 0;\n        if (_IsMouseMessage(uMsg))')
cpp = replace(cpp, '    if (_focused == focused)', '    if (!focused) _myTermCancelDrag();\n    if (_focused == focused)')
move_start = cpp.index('HRESULT HwndTerminal::_MoveSelection(')
move_end = cpp.index('void HwndTerminal::_ClearSelection()', move_start)
move_part = cpp[move_start:move_end]
move_part = replace(move_part, '    const til::size fontSize', '    if (_myTermDrag == MyTermDrag::Selecting && !_myTermDragValidLocked()) { _myTermDrag = MyTermDrag::Cancelled; _terminal->ClearSelection(); _renderer->TriggerSelection(); return S_OK; }\n    const til::size fontSize')
cpp = cpp[:move_start] + move_part + cpp[move_end:]
cpp = replace(cpp, '        if (distanceSquared >= maxDistanceSquared)\n', '        if (distanceSquared < std::max(1, maxDistanceSquared)) return S_OK; // Preserve click/line selection until an actual drag begins.\n\n        if (distanceSquared >= maxDistanceSquared)\n')
core = originals['src/cascadia/TerminalCore/Terminal.hpp']
core = replace(core, 'public:\n    struct TestDummyMarker', 'public:\n    bool MyTermIsAlternate() const noexcept { return _inAltBuffer(); }\n    struct TestDummyMarker')
core = replace(core, '    bool MyTermIsAlternate() const noexcept { return _inAltBuffer(); }', '    bool MyTermIsAlternate() const noexcept { return _inAltBuffer(); }\n    HRESULT MyTermSetHistory(int lines) noexcept { _scrollbackLines = std::clamp(lines, 0, 32700); if (_inAltBuffer()) { _deferredResize = _altBufferSize; return S_FALSE; } return UserResize(_mutableViewport.Dimensions()); }')
core = replace(core, '    bool MyTermIsAlternate() const noexcept', '    const std::wstring& MyTermWordDelimiters() const noexcept { return _wordDelimiters; }\n    void MyTermWordDelimiters(std::wstring_view value) { _wordDelimiters = value; }\n    bool MyTermIsAlternate() const noexcept')
core = replace(core, '    struct TestDummyMarker', '''    uint64_t MyTermPointerEpoch() const noexcept { return _myTermPointerEpoch; }
    uint32_t MyTermMouseModes() const noexcept {
        using Mode = ::Microsoft::Console::VirtualTerminal::TerminalInput::Mode;
        return (_terminalInput.GetInputMode(Mode::DefaultMouseTracking) ? 1u : 0u) |
            (_terminalInput.GetInputMode(Mode::ButtonEventMouseTracking) ? 2u : 0u) |
            (_terminalInput.GetInputMode(Mode::AnyEventMouseTracking) ? 4u : 0u) |
            (_terminalInput.GetInputMode(Mode::SgrMouseEncoding) ? 8u : 0u) |
            (_terminalInput.GetInputMode(Mode::Utf8MouseEncoding) ? 16u : 0u);
    }
private:
    uint64_t _myTermPointerEpoch{};
public:
    struct TestDummyMarker''')
core_api = originals['src/cascadia/TerminalCore/TerminalApi.cpp']
for function in ['UseAlternateScreenBuffer(const TextAttribute& attrs)', 'UseMainScreenBuffer()']:
    core_api = replace(core_api, 'void Terminal::' + function + '\n{', 'void Terminal::' + function + '\n{\n    ++_myTermPointerEpoch;')
(source / 'src/cascadia/TerminalCore/TerminalApi.cpp').write_text(core_api, encoding='utf-8')
core_cpp = originals['src/cascadia/TerminalCore/Terminal.cpp']
core_cpp = replace(core_cpp, '    const auto keyDown = SynthesizeKeyEvent(true, 1, vkey, scanCode, ch, states.Value());\n    return _getTerminalInput().HandleKey(keyDown);', '''    const auto keyDown = SynthesizeKeyEvent(true, 1, vkey, scanCode, ch, states.Value());
    auto output = _getTerminalInput().HandleKey(keyDown);
    // VK_PACKET has no scan code, so SendKeyEvent cannot forward its key-up.
    // Complete synthetic text events through the native encoder. Otherwise
    // adjacent equal characters can coalesce into a repeat-count record in
    // conhost, which some Windows console/SSH consumers do not preserve.
    using InputMode = ::Microsoft::Console::VirtualTerminal::TerminalInput::Mode;
    if (scanCode == 0 && (vkey == VK_PACKET || vkey == 0) && _terminalInput.GetInputMode(InputMode::Win32))
    {
        auto keyUp = keyDown;
        keyUp.Event.KeyEvent.bKeyDown = FALSE;
        auto released = _getTerminalInput().HandleKey(keyUp);
        if (released) { if (output) output->append(*released); else output = std::move(released); }
    }
    return output;''')
core_cpp = replace(core_cpp, '    if (viewportSize == oldDimensions)', '    if (viewportSize == oldDimensions && (_inAltBuffer() || _mainBuffer->GetSize().Height() == std::clamp(viewportSize.height + _scrollbackLines, 1, SHRT_MAX)))')
for relative, data in [('src/cascadia/TerminalControl/HwndTerminal.hpp', header), ('src/cascadia/TerminalControl/HwndTerminal.cpp', cpp), ('src/cascadia/TerminalCore/Terminal.hpp', core), ('src/cascadia/TerminalCore/Terminal.cpp', core_cpp)]:
    (source / relative).write_text(data, encoding='utf-8')
for name in ['MyTermKeywordDeclarations.inc', 'MyTermKeywords.inc', 'MyTermMouse.inc', 'MyTermDrag.inc', 'MyTermUiaFocus.inc']:
    shutil.copy2(root / name, source / 'src/cascadia/TerminalControl' / name)
for name, data in [('HwndTerminal', cpp), ('HwndTerminalAutomationPeer', peer_cpp)]:
    data = replace(data, '#include "pch.h"', '#include "MyTermNativePch.h"')
    (source / ('src/cascadia/TerminalControl/MyTerm' + name + '.cpp')).write_text(data, encoding='utf-8')
print('Applied MyTerm keyword/search extensions to verified upstream source.')

# Match the delimiter check already used by native forward word expansion.
# Without it, a word at column zero incorporates a preceding wrapped space.
text_buffer = originals['src/buffer/out/textBuffer.cpp']
start = text_buffer.index('til::point TextBuffer::_GetDelimiterClassRunStart(')
end = text_buffer.index('til::point TextBuffer::_GetDelimiterClassRunEnd(', start)
part = text_buffer[start:end]
part = replace(part, 'if (!row.WasWrapForced())', 'if (!row.WasWrapForced() || _GetDelimiterClassAt({ bufferSize.RightInclusive(), nextPos.y }, wordDelimiters) != initialDelimClass)')
text_buffer = text_buffer[:start] + part + text_buffer[end:]
(source / 'src/buffer/out/textBuffer.cpp').write_text(text_buffer, encoding='utf-8')

# A complete row overwritten before an explicit cursor move did not wrap.
# Retaining its old wrap flag merges unrelated tmux records after redraw.
adapter = originals['src/terminal/adapter/adaptDispatch.cpp']
adapter = replace(adapter, '    // Finally, attempt to set the adjusted cursor position back into the console.', '    if (cursor.GetDelayEOLWrap() && row != cursorPosition.y)\n    {\n        page.Buffer().GetMutableRowByOffset(cursorPosition.y).SetWrapForced(false);\n    }\n\n    // Finally, attempt to set the adjusted cursor position back into the console.')
(source / 'src/terminal/adapter/adaptDispatch.cpp').write_text(adapter, encoding='utf-8')

# Preserve UIA's exclusive final column at the end of an alternate buffer.
# CopyRequest otherwise clamps it to the last inclusive cell and omits it.
uia_text = originals['src/types/UiaTextRangeBase.cpp']
uia_text = replace(uia_text, '        const auto req = TextBuffer::CopyRequest{ buffer, _start, _end, _blockRange, true, false, false, true };', '        auto req = TextBuffer::CopyRequest{ buffer, _start, _end, _blockRange, true, false, false, true };\n        if (!_blockRange && _end == bufferSize.EndExclusive()) req.end = { bufferSize.Width(), bufferSize.Height() - 1 };')
(source / 'src/types/UiaTextRangeBase.cpp').write_text(uia_text, encoding='utf-8')
