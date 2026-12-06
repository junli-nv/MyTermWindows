# Windows 0.6.1 validation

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

In the earlier 0.5 validation, the live Codex probe passed: list_sessions → capture_history → read_history_page returned the synthetic marker. MCP capability variable names must be explicitly listed in the Codex server env_vars configuration; their secret values remain outside command arguments.

## 0.6 additions

The isolated SSH suite now exercises upload interruption/reconnect/resume, download interruption/reconnect/resume and byte-for-byte results, clean resume fetching only missing bytes, and rejection of corrupted partials. Native -L/-R/-D each forward actual bytes and close their listeners on disable; listener conflict/retry and subsequent SSH availability are exercised. Bundled trzsz-go wraps native SSH and transfers real binary files with Unicode names in both directions through ConPTY. Fixture upload uses an explicit cmd shell and an executed sentinel, avoiding assumptions about terminal cursor escape sequences. Main menu structure, command availability without SSH, Chinese/English menu headers, toolbar and dialog screenshots are part of desktop smoke.

These checks use isolated Windows OpenSSH. Linux/tmux paths, directory-heavy trzsz sessions, protocol cancellation timing, X11 graphics and every SFTP implementation still need field validation. Non-posix-rename compatibility replacement and successful backup cleanup are tested by disabling the optional capability on the real SFTP client; a failed rollback is not yet injected. Existing 0.5 real Codex network-probe evidence is historical; unchanged Codex deterministic checks still run.

The SSH fixture uses a configuration filename containing spaces. Real one/two-hop, inherited-jump and first-hop proxy paths exercise the application authentication/launch code. This retains the failing baseline from native implicit ProxyJump path splitting.

## 0.6.1 regression scope

All automated SSH tests use isolated loopback servers and synthetic keys; saved customer profiles are never regression fixtures. The real SSH suite includes three-level ProxyJump, authenticated connectivity without a remote command, and first-hop forwarding verified by an SSH handshake. Core checks prove a permissive disposable key is rejected by native ssh-keygen, repair its ACL, verify unchanged key bytes and ACL metadata backup, then load the same key successfully. Ordinary non-key files are refused without ACL changes.

Desktop checks verify the exact Configuration / Session / Edit / View / Help menu order, English translations, toolbar/status visibility switches, management Done buttons, password reveal/edit/hide, clearing plaintext on deactivation/close/selection change, and the private-key permissions UI. Smoke profiles and credentials live in an isolated test directory, never the user's normal profile store.
Language regression selects Chinese, English and System without saving, checks immediate UI and on-disk changes, preserves an invalid unrelated draft, and verifies Cancel/reopen retain the chosen language.

The trzsz upload fixture waits for both final size and readable hash-equivalent contents: Windows may retain the receiver's exclusive file handle briefly after the final write.
