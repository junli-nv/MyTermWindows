For current native acceptance, see [1.1.0 native terminal](NATIVE-TERMINAL.en.md). The material below is historical.

# Historical Windows 1.0.1 validation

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

## 1.0.0 terminal jump fix

Reproduced the production-path failure: Windows OpenSSH launches the GUI ProxyCommand helper with null stderr under trzsz/ConPTY. Duplicating that handle aborted the helper before the first jump, producing kex_exchange_identification / UNKNOWN port 65535 even though the redirected connection probe passed. The helper now attaches to the parent console, preserves binary stdin/stdout, recovers stderr and keeps the nested SSH child on that console. Headless callers have a valid NUL stderr fallback; native diagnostic writes cannot throw a secondary invalid-handle exception.

The current-user loopback regression installs no SYSTEM task/service. It covers one/two/three alias or detailed library hops through authentication/trzsz/ConPTY/helper, HTTP/SOCKS5 at the first hop, cancellation closing all fixture TCP connections, and reconnect. Actual rendered WebView2 terminals execute input in the destination shell over a two-hop alias and three-hop library route, reconnect and close cleanly. Input echo cannot satisfy the independent output-line assertion. Captures use WebView2 preview because WPF bitmap capture cannot include the child browser surface.

Fixture data is isolated from saved customer profiles. These tests use temporary loopback Windows OpenSSH and synthetic keys. They do not prove every remote server configuration or successful password-authenticated multihop login. See mandatory SSH acceptance criteria in the developer guide.
Cygwin/WSL scope: core checks cover saved optional installation/distribution choices, missing explicit Cygwin refusal, WSL argument boundaries and UTF-16-list parsing. Desktop checks use the actual installed Cygwin Bash, an isolated HOME, a Unicode/space starting directory and executed output, then exit. WSL has no usable distribution on this machine; actual Linux shell interaction remains unverified.

Theme checks separately exercise Dark, Light and Windows application-color System mode, with real dropdown/menu surface assertions and captures. Windows system/taskbar color can differ from application color; Follow Windows uses application color. Native OS file pickers remain OS-managed.

## 1.0.1 terminal identity, live authorization and theme fixes

Interactive ConPTY sessions declare TERM=xterm-256color, COLORTERM=truecolor, TERM_PROGRAM=MyTerm and the app version. Inherited NO_COLOR is removed from that child environment; the launcher and redirected probes are unchanged. Restart an already running Codex tab to inherit the corrected environment.

Configuration → Codex execution authorization opens the active-association editor. Used/remaining commands and expiry refresh locally. Apply keeps used commands, restarts the grant duration from now and updates future command acceptance immediately. Renew/reset is separate. Accepted jobs keep their captured limits; changes during an approval prompt are rechecked before a new SSH job starts. Read-only/revoked associations cannot acquire execution access here. Each command still requires approval. Defaults can be changed separately or saved along with an active edit.

New settings default to Dark, Nord and a hidden toolbar. View → Toolbar toggles and persists visibility. Existing explicit theme choices remain saved until changed. Application confirmation/error windows now use the app theme, including close-session, delete and SSH host-key prompts. Jump/SSH editor brushes update live; expanders, checkboxes, scrollbars, dropdowns, tables, tooltips and Codex panels use shared theme resources. About credits Junli Zhang and links to this Windows repository.

The bottom Check configuration action is replaced by Check connection, which immediately authenticates the current draft route without executing a remote command. The duplicate connection-test action inside the authentication section is removed.
Automated coverage: real ConPTY child environment under TERM=dumb/NO_COLOR inheritance; toolbar persistence; dark/light window and confirmation-button audits; live editor changes; menu open/close, isolated copy/delete and default-shell execution; single/multiple SSH jumps; live quota decrease/increase, used-count preservation and approval-race rejection. menu-coverage-result.txt records every main-menu entry state and distinguishes native picker/help/clipboard scope from actions actually executed. OS pickers are not automated; user clipboard is never pasted. WSL Linux interaction remains unverified because no distribution is installed.

Disconnected-RDP captures: the test process enables the WPF ShouldRenderEvenWhenNoDisplayDevicesAreAvailable switch and software rendering, then captures the actual control visual tree. Screenshots are rejected if they contain no rendered variation. This test-only switch is not enabled during normal application startup. Hardware-specific rendering and OS-native file picker themes are outside this automated check.
