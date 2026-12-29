# Current status and deferred work

[简体中文](BACKLOG.zh-CN.md) · [Developer guide](DEVELOPMENT.en.md) · [Validation scope](VALIDATION.en.md)

Windows independently maintains the WPF workspace, Microsoft's native terminal control and SSH/SFTP/Codex modules. Current source targets 2.1.0. The recorded 2.0.6 baseline passed all seven suites: core, smoke, real UI, performance, mouse, tmux and isolated SSH. Results and coverage boundaries are recorded in the release validation archive and [2.0.6 validation record](https://github.com/junli-nv/MyTermWindows/releases/download/windows-v2.0.6/MyTermWindows-v2.0.6-validation.zip).

At the user's request, the improvements below are deferred without a development schedule. Reassess them when actual use reveals a problem or the user requests the feature. Continue fixing existing behavior and running its required regressions.

## Implemented and covered by regression

| Area | Current behavior |
| --- | --- |
| Workspace | Configuration/Session/Edit/View/Help menus; optional toolbar hidden by default; tab ordering/overflow/rename/close; SSH group drag-in/out; up to four panes per tab and selective broadcast. |
| SSH | Password/key management, private-key permission repair, inline ordered hops and saved hop library, proxies and forwarding; bundled Microsoft OpenSSH client. Production terminal input/output over direct and multi-hop routes is covered by isolated Windows sshd tests. |
| SFTP and trzsz | Session-linked right dock, title/endpoint, context actions, recursive deletion, resume and disconnect on panel close; SSH terminal file/folder drops through trzsz. Remote trz/tsz is required; Windows rz/sz is unsupported. |
| Codex | Native CLI, dedicated proxy, login continuation, SSH conversation records, per-command/association Always Allow, live quotas, independent file approval, MCP health and external read-only registration. Bottom authorization bar defaults to one row, saves expanded/hidden preferences and temporarily expands for approval before restoring them. |
| Native terminal | ANSI/keyword colors, cross-wrap Find/Copy, runtime history up to 32,700 lines, estimated shared history budget, mouse selection/scrolling and tmux history/focus regressions. Parsing and text layout remain native. |
| Performance and lifecycle | Full process-tree measurements at 1/5/10/20 tabs, real input response, native-window cleanup and owned child-process exit reports exist. Measurements on this machine are not memory caps or proof of every stress boundary. |

See the [interaction notes](UX-COMPATIBILITY.en.md) and [Codex guide](CODEX.en.md) for details.

## Deferred; reassess when needed

| Item | Current boundary |
| --- | --- |
| SFTP grid drag/drop and floating dock | Grid drag-in uploads, drag-out downloads and an optional floating panel are not implemented. SSH terminal trzsz drops already exist. Virtual mail attachments and network-path drops are also unsupported. |
| Encrypted full-configuration backup | Connection import/export is not a portable encrypted backup of all settings and credentials. Credentials remain protected for the current Windows user. |
| Split customization | Editable split shortcuts and saved arbitrary proportions/layouts are not implemented. |
| Idle rendering CPU | Short idle samples contain intermittent high values. The source has not been profiled; lifecycle/response acceptance does not establish an idle-CPU improvement. |
| Selection boundaries | Visible vertical borders restrict whole-line selection to the pane's physical row. Multi-row logical recovery inside splits and broader Unicode whitespace delimiters remain gaps; same-style borderless panes are ambiguous. |
| Advanced native appearance | Selection foreground and cursor text colors retain old values but remain disabled. Fractional font sizes and opacity need native capability evaluation; never imitate support by rewriting terminal output. |

## Environments not yet covered

Dedicated acceptance is still missing for real Codex account/model requests, external IDE reload, WSL distribution/OS combinations beyond Ubuntu 24.04 on Windows 10 19045, IME candidate windows, physical touchpad/touchscreen and the full DPI/GPU/multiple-monitor/RDP matrix. Synthetic CLI tests, Unicode injection or one passing environment cannot establish those cases. The 2.0.3 WSL startup fix passed actual menu/keyboard/native-output checks in both themes/languages on that Windows 10 environment, followed by the user's manual confirmation.

Windows OpenSSH does not support ControlMaster connection reuse; independent execution channels may authenticate again. This is a current platform limitation, not a commitment to replace the SSH backend.

## Gates retained for relevant changes

Follow [actual UI regression requirements](UI-REGRESSION.en.md) on the final extracted package, serially interacting with visible windows in both languages/themes and checking actual effects. Screenshots or correct properties do not establish a pass. Use isolated loopback services and synthetic credentials. Compare every tmux viewport row, actual scroll state and clipboard in local and production-filter routes; loopback hops use Windows built-in sshd. A dedicated Linux node needs fresh, explicit authorization for that run; otherwise report it as untested.

Abort affected acceptance when external remote-control pointer synchronization interferes. Resume on an idle, unlocked, interactive desktop. VNC is a currently usable option; this does not claim RDP is unusable everywhere.

Keep source, both languages, installed documentation and portable documentation synchronized. Publish only to MyTermWindows. Retain releases/tags by default. A fresh request to remove old releases applies only to that cleanup; do not also delete tags or restore automatic future cleanup. Preserve original bytes of historical accepted program/validation archives; later documentation corrections may be supplied separately with checksums.

Codex 2.1 work additionally defers opt-in system toast/sound notifications and tab-caption badges. Bottom Jobs/Questions counts are implemented.
