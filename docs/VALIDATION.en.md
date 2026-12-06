# Windows 0.5 validation

[简体中文](VALIDATION.zh-CN.md) · [Development](DEVELOPMENT.en.md)

Environment: Windows Server 2022 x64, .NET SDK 10.0.404, Windows OpenSSH, WebView2, interactive desktop. Reports/screenshots ship in the separate validation ZIP.

| Suite | Coverage |
| --- | --- |
| --self-test | Arguments, profiles/settings and invalid-input preservation, theme palettes, locales, DPAPI identity isolation and actual helper IPC, SFTP packet/path bounds, history filtering/gzip, MCP scope/history/revocation, authenticated SOCKS/DNS/data flow, ConPTY Unicode/paste/exit/cancellation |
| --smoke-test | Real WebView2, settings apply/cancel, independent tabs, keys, 120 pasted lines, 4000 Unicode lines, wrapping/copy/resize/final drain, highlighting, selection, history memory, SFTP/Codex entries, three Codex sections, Chinese/English toolbar, screenshots |
| --ssh-integration | Temporary loopback sshd: key login, alias, one/two jumps, detailed identities, HTTP/SOCKS direct/first-hop proxy, private auth environment/login callback, SFTP Unicode and binary hash round trip/atomic overwrite/rename/delete, MCP rejection/approved real execution, ConPTY SSH, password challenge cancellation |

Password encryption and saved-password retrieval through the real helper are verified, including bad-token rejection. The real SSH fixture only tests a password challenge and cancellation: **successful real password-authenticated SSH login is not verified**.

Optional --codex-mcp-live-test requires installed/signed-in Codex and network/proxy. It shares only a synthetic marker through a test MCP binding and writes sanitized JSON, never user SSH history or credentials. Its outcome is separate from deterministic suites.

Unverified: actual X11 graphics, successful password login to a user server, every SFTP server/IME, Windows 10/11 desktops and macOS backup compatibility. Forwarding arguments are checked, not every end-to-end forwarding scenario. Missing features are in the [parity matrix](PARITY.en.md).

Release checks: allowlist packaging, SHA256, extraction to a path with spaces, core rerun, same binaries installed locally. Reports/screenshots stay outside the app ZIP. Never package user settings, passwords, keys or browser test caches.

For this preview, the live Codex probe also passed: list_sessions → capture_history → read_history_page returned the synthetic marker. MCP capability variable names must be explicitly listed in the Codex server env_vars configuration; their secret values remain outside command arguments.
