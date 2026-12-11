// Input ownership only. Native selection and VT mouse encoding remain Microsoft's.
bool HwndTerminal::_myTermDragValidLocked() const
{
    return _terminal && _focused && _terminal->MyTermPointerEpoch() == _myTermDragEpoch &&
        _terminal->MyTermMouseModes() == _myTermDragMode &&
        _terminal->GetViewport().Top() == _myTermDragTop &&
        _terminal->GetViewport().Dimensions() == _myTermDragGrid &&
        til::size{ _actualFont.GetSize() } == _myTermDragFont;
}
void HwndTerminal::_myTermCancelDrag()
{
    if (!_terminal || _myTermDrag == MyTermDrag::None) return;
    const auto lock = _terminal->LockForWriting();
    if (_myTermDrag == MyTermDrag::Selecting) { _terminal->ClearSelection(); _renderer->TriggerSelection(); }
    _myTermDrag = MyTermDrag::Cancelled;
    _singleClickTouchdownPos = std::nullopt;
}
bool HwndTerminal::MyTermCanCopyOnRelease()
{
    if (!_terminal) return false;
    const auto lock = _terminal->LockForReading();
    if (_myTermDrag != MyTermDrag::None) return _myTermDrag == MyTermDrag::Selecting && _myTermDragValidLocked();
    return !_terminal->IsTrackingMouseInput() || GetKeyState(VK_SHIFT) < 0;
}
bool HwndTerminal::_myTermPreferredMouse(UINT message, WPARAM keys, LPARAM position)
{
    if (!_terminal) return false;
    if (message == WM_CAPTURECHANGED || message == WM_CANCELMODE) { _myTermCancelDrag(); return false; }
    if (message != WM_LBUTTONDOWN && message != WM_LBUTTONDBLCLK && message != WM_MOUSEMOVE && message != WM_LBUTTONUP) return false;
    if (_myTermDrag == MyTermDrag::None && (!_myTermPreferDrag || message == WM_MOUSEMOVE || message == WM_LBUTTONUP)) return false;
    const bool modifiers = GetKeyState(VK_SHIFT) < 0 || GetKeyState(VK_CONTROL) < 0 || GetKeyState(VK_MENU) < 0 || GetKeyState(VK_LWIN) < 0 || GetKeyState(VK_RWIN) < 0;
    if (message == WM_LBUTTONDOWN || message == WM_LBUTTONDBLCLK)
    {
        _myTermCancelDrag(); _myTermDrag = MyTermDrag::None;
        if (!_myTermPreferDrag || modifiers || !_CanSendVTMouseInput()) return false;
        {
            const auto lock = _terminal->LockForReading();
            _myTermDragEpoch = _terminal->MyTermPointerEpoch(); _myTermDragMode = _terminal->MyTermMouseModes();
            _myTermDragTop = _terminal->GetViewport().Top(); _myTermDragGrid = _terminal->GetViewport().Dimensions();
            _myTermDragFont = til::size{ _actualFont.GetSize() };
        }
        _myTermDragPress = position; _myTermDrag = MyTermDrag::Pending;
        SetCapture(_hwnd.get()); return true;
    }
    if (_myTermDrag == MyTermDrag::None || (message != WM_MOUSEMOVE && message != WM_LBUTTONUP)) return false;
    bool valid;
    { const auto lock = _terminal->LockForReading(); valid = _myTermDragValidLocked(); }
    if (!valid || modifiers || (message == WM_MOUSEMOVE && !(keys & MK_LBUTTON))) _myTermCancelDrag();
    if (message == WM_MOUSEMOVE)
    {
        if (_myTermDrag == MyTermDrag::Pending)
        {
            if (std::abs(GET_X_LPARAM(position) - GET_X_LPARAM(_myTermDragPress)) < std::max(1, GetSystemMetrics(SM_CXDRAG)) &&
                std::abs(GET_Y_LPARAM(position) - GET_Y_LPARAM(_myTermDragPress)) < std::max(1, GetSystemMetrics(SM_CYDRAG))) return true;
            const auto lock = _terminal->LockForWriting();
            if (!_myTermDragValidLocked() || _myTermDragFont.area() == 0) { _myTermDrag = MyTermDrag::Cancelled; return true; }
            _terminal->ClearSelection(); _terminal->SetBlockSelection(false);
            _myTermLogicalLineSelected = false; _myTermWordSelected = false; _myTermRepeatWord = false; _multiClickCounter = 0;
            _singleClickTouchdownPos = std::nullopt;
            _terminal->SetSelectionAnchor(til::point{ GET_X_LPARAM(_myTermDragPress), GET_Y_LPARAM(_myTermDragPress) } / _myTermDragFont);
            _myTermDrag = MyTermDrag::Selecting;
        }
        if (_myTermDrag == MyTermDrag::Selecting) LOG_IF_FAILED(_MoveSelection(position));
        return true;
    }
    if (_myTermDrag == MyTermDrag::Pending)
    {
        // A click is delivered on release. Use native encoding with the original
        // press position and explicit button states, independent of GetKeyState.
        std::wstring output;
        {
            const auto lock = _terminal->LockForReading();
            if (_myTermDragValidLocked() && _myTermDragFont.area() != 0) for (const bool down : { true, false })
            {
                const auto point = down ? _myTermDragPress : position;
                auto text = _terminal->SendMouseEvent(til::point{ GET_X_LPARAM(point), GET_Y_LPARAM(point) } / _myTermDragFont,
                    down ? WM_LBUTTONDOWN : WM_LBUTTONUP, {}, 0, { down, false, false });
                if (text) output.append(*text);
            }
        }
        if (!output.empty()) _WriteTextToConnection(output);
    }
    _myTermDrag = MyTermDrag::None; _singleClickTouchdownPos = std::nullopt;
    if (GetCapture() == _hwnd.get()) ReleaseCapture();
    return true;
}
extern "C" __declspec(dllexport) HRESULT __stdcall MyTermPreferLocalDrag(void* terminal, int enabled)
try { RETURN_HR_IF_NULL(E_INVALIDARG, terminal); static_cast<HwndTerminal*>(terminal)->MyTermPreferLocalDrag(enabled != 0); return S_OK; } CATCH_RETURN()
extern "C" __declspec(dllexport) int __stdcall MyTermCanCopyOnRelease(void* terminal)
try { return terminal && static_cast<HwndTerminal*>(terminal)->MyTermCanCopyOnRelease() ? 1 : 0; } catch (...) { return 0; }
