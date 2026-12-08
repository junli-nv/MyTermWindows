// UIA SetFocus must move actual HWND focus, not just report success.
IFACEMETHODIMP HwndTerminalAutomationPeer::SetFocus() noexcept
{
    if (!IsWindow(_myTermWindow) || !IsWindowVisible(_myTermWindow)) return UIA_E_ELEMENTNOTAVAILABLE;
    DWORD_PTR focused{};
    if (!SendMessageTimeoutW(_myTermWindow, WM_APP + 0x54D, reinterpret_cast<WPARAM>(this), 0, SMTO_ABORTIFHUNG | SMTO_BLOCK, 2000, &focused)) { const auto error = GetLastError(); return HRESULT_FROM_WIN32(error ? error : ERROR_TIMEOUT); }
    return focused ? S_OK : UIA_E_INVALIDOPERATION;
}
