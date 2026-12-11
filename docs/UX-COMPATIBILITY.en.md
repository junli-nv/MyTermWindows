# Interaction behavior and known limits

[简体中文](UX-COMPATIBILITY.zh-CN.md) · [Backlog](BACKLOG.en.md)

This document records current Windows behavior and known limits, based in part on an earlier user-requested interaction review. It is not a fresh audit of another platform. Windows independently uses Microsoft's native renderer and Windows conventions. Follow-up items are deferred without a schedule; reassess them when actual use reveals a problem or the user requests them. See the [current status and deferred work](BACKLOG.en.md).

| Workflow | Current Windows behavior | Limits / continuing regression |
| --- | --- | --- |
| Selection settings | Configuration → Settings → Terminal; single-click word / double-click logical line, alternative double-click word mode, character drag and Alt block selection | Validate actual clipboard contents and retained selections; soft wraps depend on native buffer metadata. |
| Clipboard and mouse | Configurable right-click menu/paste/Enter; Shift+right-click menu; auto-copy, middle paste and Ctrl+plus/minus/0 font scaling; immediate persistence | Exact receiver bytes must prove one action per gesture, including bracketed Unicode paste. Keyboard context menus remain available. |
| tmux and full-screen tools | Native application mouse reporting; Shift forces local selection; Standard/Fast/Pages scrolling; built-in Codex uses Standard | Conservative full-edge continuation recovery uses existing native cells. Visible vertical borders restrict line selection to that pane’s physical row; multi-row logical recovery inside split panes remains a gap. Same-style borderless panes and full-width hard lines are ambiguous. |
| SSH authentication and routing | Password/key management, private-key permission repair, inline ordered hops, saved hop library, proxies and forwarding | Use isolated real terminal input/output over direct and multi-hop routes, not a successful configuration probe. |
| SFTP and transfers | Session-linked right dock, context actions, recursive deletion, resume; native SSH file/folder drops through trzsz | SFTP-grid file dragging, drag-out downloads and optional floating panels are deferred. Existing SSH terminal drops are supported. |
| Sessions and workspace | Group drag-in/out, tab history/configuration, independent splits and selective broadcast | User-editable split shortcuts and preservation of arbitrary split proportions are deferred. |
| Configuration backup | Connection import/export; Windows credentials protected for the current Windows user | No portable encrypted backup of all settings and credentials. Never describe connection export as a complete backup. |
| Appearance | Dark/light themes, native ANSI/keyword colors and integer font sizes | Selection foreground/cursor text colors stay disabled. Fractional small font sizes and window opacity require native capability evaluation. |
| Diagnostics | Explicit diagnostic session and redacted export for bug reports | Never include terminal contents, credentials or connection inventories by default. |
| Platform conventions | Ctrl shortcuts, Alt rectangle selection, Windows menus; PowerShell/cmd/Cygwin/optional WSL | macOS Command/Option and trackpad gesture details are adapted to Windows, not copied literally. |

Selection edge cases include special Unicode whitespace, hard-line/soft-wrap distinctions, repeated copy-mode scrolling and pane boundaries. Windows whitespace delimiters currently cover space, tab, CR and LF; the broader Unicode whitespace set remains a gap. Full IME, touchpad hardware, DPI/GPU/multiple-monitor/RDP variations, real WSL distributions and real-account Codex sign-in require separately recorded acceptance. An automated fixture is evidence only for its actual executed cases.

Preferred local drag is now optional and off by default under Terminal Behavior. When enabled, unmodified drags select locally even with application mouse tracking; clicks are delivered on release, and wheel/Shift behavior is preserved. Automatic copy is independent. The program's own left-drag action is replaced. See the current user guide and mandatory mouse/tmux regressions.
