# macOS configuration parity — Windows 0.5

[简体中文](PARITY.zh-CN.md) · [User guide](../README.en.md)

Reference: macOS Sources/MyTerm/SettingsTabs.swift, related preference views and Codex settings. A matching category does not imply identical platform-specific behavior.

| Category / feature | Windows implementation | Remaining difference |
| --- | --- | --- |
| Language | System, Chinese, English; live switching | Native OS dialogs follow Windows language |
| Theme and font | Nine presets, app/terminal themes, font/size, six colors, 16 ANSI colors, bright bold, preview | No macOS transparency/vibrancy |
| Output highlighting | Ordered literal keyword rules, case/word options, local/alternate scope, preserve ANSI | Viewport decorations; renderer performance differs |
| Terminal behavior | Selection, alternate scrolling, bell, keyboard/mouse, scrollback | No split panes/shortcuts; Windows key conventions |
| History | Global/per-profile policy, gzip, line/memory/file/total limits, view/export/delete | Windows format; memory is a scrollback estimate |
| Jump hosts | Reusable library, individual accounts/ports/keys, ordered multihop, route-aware passwords | Native OpenSSH internals |
| SSH passwords | App-owned encrypted save/update/copy/delete, editor/authentication dialog | DPAPI CurrentUser; not portable across accounts |
| SSH keys | App private-key import, public-key view/copy, reference-aware deletion | External paths/agent remain supported |
| Connections | Host aliases, authentication, appearance/font overrides, history, diagnostics, compression/timeouts | No complete macOS backup import |
| SSH proxy | Unauthenticated HTTP/SOCKS5, direct or first hop | Separate from Codex; no authenticated SSH proxy |
| Forwarding/X11 | Local/remote/dynamic forwarding editor, X11 and DISPLAY | External X server/xauth needed; actual display unverified |
| SFTP | Visible entry, independent auth, browse, recursive/batch upload/download, progress/stop, mkdir/rename/delete, staged replacement | No resume, remote editor or recursive remote delete |
| Codex configuration | Configuration, SSH access, local work; executable/login/status; own HTTP/SOCKS5 proxy | Conversation sidebar removed as requested |
| Codex SSH access | Selected-tab MCP, output/history pages, separate consent, command confirmation, limits/expiry/renewal, cancel/revoke | No persistent always-allow; separate command environment |
| Codex advanced | Native CLI new/resume and associated SSH terminal | No clusters or external IDE registration |
| Transfer protocols | SFTP | No trzsz/ZMODEM |

The first seven settings categories follow macOS order. Windows additionally retains cursor/buffer, keyboard, mouse, window and About. Missing features are documented without nonfunctional switches.
