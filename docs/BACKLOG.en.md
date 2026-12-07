# Development backlog

[简体中文](BACKLOG.zh-CN.md) · [Developer guide](DEVELOPMENT.en.md)

Direction: a WPF workspace with Microsoft's native terminal control, focusing on SSH/SFTP and Codex. The former web terminal is retired without a fallback implementation. Windows evolves independently.

These are pending items, not implemented features or promises for this release. Borrow interaction ideas from mature terminals; review licensing and maintenance cost before adopting code or dependencies.

The compact toolbar with vector icons, labels and three command groups is implemented in 1.1.1. The workspace item below covers remaining refinements.

| Priority | Pending work | Reference direction | Acceptance criteria |
| --- | --- | --- | --- |
| P1 | Remaining workspace spacing, menu groups and icon consistency | Windows Terminal, Tabby and WindTerm information hierarchy; conventional Windows applications | Keep Configuration/Session/Edit/View/Help order; optional frequent-action toolbar, infrequent actions in menus; real interaction in both languages/themes without clipping, white remnants or focus defects |
| P1 | Tab interactions | Mature rename, drag ordering, overflow, close and reconnect workflows | Actual multi-tab mouse/keyboard use; correct close targets, preserved input/output on switches, accessible current session during overflow |
| P1 | SSH/SFTP workflow integration | MobaXterm connection workflow and WindTerm session organization | Correct target/directory for active SSH session; consistent hops/proxy/credentials; no cross-session routing on switch/reconnect; isolated multi-hop/resume acceptance |
| P1 | Native rendering and input performance regression | Windows Terminal native rendering/lifecycle design | Real-window cold start, theme/tab switches and resizing without white flashes; responsive input under output load; repeatable full-process-tree memory, response and cleanup measurements |
| P2 | Search, selection and copy | Search navigation in Windows Terminal and other mature terminals | Real terminal next/previous/case, physical wraps, Chinese/emoji, no-match feedback and keyboard dismissal; correct focus restoration |
| P2 | Split panes and broadcast feasibility | Windows Terminal panes and Tabby/WindTerm multi-session interactions | Validate native focus/sizing/lifecycle first; explicit broadcast targets and visible scope, immediate disable, no input sent to unintended sessions |
| P2 | Connection tree and command efficiency | WindTerm session organization and conventional Windows shortcuts | Evaluate groups, search, recent connections, favorites and shortcuts; retain configuration compatibility and mouse/keyboard access |
| P2 | Simpler Codex workflow | Native CLI integrated with SSH sessions | Clear configuration/proxy/connection/grant/live-quota paths, visible authorization target and immediate revocation; no standalone chat panel |
| P3 | Appearance/scrollback capabilities not exposed by the native control | Maintained upstream implementations and public APIs | Verify actual API support first; keep keyword highlighting, shared scrollback budgets and selection foreground options disabled with explanations until supported; do not build another terminal layout engine |

Before each item, inspect the then-current upstream implementation and propose concrete changes. Validate using the [interactive UI regression requirements](UI-REGRESSION.en.md), recording results and coverage gaps. References inform design; they do not imply an architecture migration or reintroduction of Electron/web rendering.
