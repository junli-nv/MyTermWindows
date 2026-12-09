# Development backlog

[简体中文](BACKLOG.zh-CN.md) · [Developer guide](DEVELOPMENT.en.md)

Windows maintains a WPF workspace, Microsoft's native terminal engine and independent SSH/SFTP/Codex modules. No browser fallback or separate VT/layout engine is maintained. Current source targets 2.0.0; an implementation is not a release acceptance result.

| Item | Current implementation | Acceptance / remaining work |
| --- | --- | --- |
| Workspace and tabs | Configuration/Session/Edit/View/Help, optional compact toolbar; tab drag and keyboard ordering, horizontal overflow list, rename/reconnect/close commands | Real workspace tests preserve HWND/output, select overflow targets and close only intended tabs. Physical drag still needs a reliable pointer environment. |
| SSH/SFTP linkage | Resizable right-side panel per actual SSH pane; explicit session title/endpoint, immutable route snapshot, OSC 7 navigation | Three-hop fixtures verify duplicate-profile directories, switching, close/reconnect, local-tab placeholder and per-session disposal. Shells without OSC 7 use manual paths. |
| Session actions and inline hops | Tab history/configuration, per-session saved logs, direct per-hop editor with staged credentials; file actions in SFTP context menu and recursive deletion | Require actual edited three-hop route, four theme/language combinations, cancellation/symlink boundaries and busy close on the final package. |
| Splits and broadcast | Up to four independent panes per tab; resize dividers; explicit broadcast targets, persistent warning and immediate stop; Codex excluded | Actual keyboard commands execute in selected targets and do not reach an unselected session. Recheck final portable package. |
| Connection navigation | Double-click/Enter, group create/rename/dissolve and physical drag in/out; search/favorite/recent filters and extra Connect controls removed | Four theme/language combinations drag through actual mouse input and verify persisted IDs/credentials. Imported metadata is preserved. |
| Codex workflow | Per-association approval modes and inline actions, SSH conversation metadata/catalog, direct SFTP transfer tools with explicit file approval, login continuation, MCP health and external read-only registration | Synthetic CLI plus real Windows three-hop SSH and four-state visible workflow gates are mandatory. Real-account/model acceptance is separate. Windows OpenSSH does not support ControlMaster reuse; independent channels may authenticate again. See [Codex](CODEX.en.md). |
| Native search and colors | Upstream native search across physical wraps; previous/next/case/no-match; keyword rules, ANSI precedence and local/full-screen opt-ins | Real settings, Unicode/emoji Find/Copy and continued shell input verified; continue scroll, resize and full-screen stress on the final package. |
| Native history and bold-bright | Runtime scrollback limit up to 32,700 lines; estimated shared budget; native intense-color mode | Real Save and old-content eviction verified. Shared-budget stress and final full-app performance report required. |
| Input and rendering | Initial ConPTY size matches native viewport; redundant resizes avoided; bounded batched keyboard queue; shortcut suppression cleared across focus changes | Retained regressions cover background-tab corruption and rapid long commands. Full theme/language/menu regression must finish before release. |
| Advanced native appearance | Selection foreground and cursor text colors retain old values but remain disabled | Not implemented. Extend maintained upstream APIs, then validate actual effects; do not imitate them by rewriting output. |
| Field/environment coverage | Real UIA/keyboard runner and isolated loopback SSH suites | Unrelated OS pickers, IME candidates, DPI/GPU matrix and actual WSL Linux sessions remain unverified on this machine. Do not label these passed. |

Before publishing: pass all required suites on the final extracted archive, update both languages and local installation/shortcut, publish only to MyTermWindows, retain all existing releases/tags unless the user explicitly requests deletion. Keep failures and coverage gaps explicit. Follow [actual UI regression requirements](UI-REGRESSION.en.md).

trzsz acceptance now includes actual native-terminal upload/download pickers, binary hashes and cancellation over direct and three-hop loopback SSH. The terminal context menu explains the required remote trz/tsz installation; Windows rz/sz remains unsupported.

Native/WPF boundary regression now covers exact keyboard bytes and Unicode, menu routing/no key leakage, Windows system menus, actual wheel input with visible text queried through COM UIA, resize, minimize/restore, auxiliary-window focus and cancelled close. Menus group SSH/Codex management; preferences omit duplicate managers/About. IME candidates and the full DPI/GPU/multiple-monitor matrix still require separate acceptance.

Native SSH file/folder drops now use an HWND OLE target and trzsz. A separate controlled process provides actual FileDrop data; direct/three-hop transfers compare full Unicode binary hashes and preserve source files. Four language/theme cancellation combinations are exercised. Virtual mail attachments and network paths remain unsupported.

[Cross-platform interaction review](UX-COMPATIBILITY.en.md) records remaining SFTP drag-in/out, encrypted full-configuration backups, editable split shortcuts, Unicode whitespace selection and native appearance differences. Mouse selection/scroll/bell settings are implemented in native API 2; final real desktop acceptance remains mandatory.

tmux defect acceptance is a release gate: full visible-row/copy-viewport integrity, precision wheel without zoom, focus and detached ordinary history, local plus production transfer filter, and explicitly authorized Linux SSH through Windows built-in sshd jump gates. See DEVELOPMENT; touchscreen/touchpad hardware and untested tmux/OS/GPU combinations remain separate coverage.
