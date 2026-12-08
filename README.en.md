# MyTerm Windows 1.2.2 user guide

[简体中文](README.zh-CN.md) · [Developer guide](docs/DEVELOPMENT.en.md) · [Backlog](docs/BACKLOG.en.md)

MyTerm Windows is an independent WPF application using Microsoft's native terminal control, ConPTY and Windows OpenSSH, focused on SSH/SFTP and Codex.

## Install and update

Download the x64 portable ZIP from [Releases](https://github.com/junli-nv/MyTermWindows/releases), extract the complete folder and run `MyTerm.Windows.exe`. .NET and native terminal dependencies are included. SSH/SFTP require Windows OpenSSH Client; install and sign in to Codex CLI separately.

Targets are Windows 10 22H2 / Windows 11 x64; current validation runs on Windows Server 2022 x64. This is a stable release; see [validation scope](docs/VALIDATION.en.md) for tested behavior and limits.

Close the application before replacing its complete program folder. Development scripts use `dist/MyTermWindows` and the **MyTerm Windows** desktop shortcut. User data is stored independently; updating does not migrate or clear preferences.

## Menus and preferences

Menus are **Configuration, Session, Edit, View, Help**. Configuration holds settings, keys, passwords, jumps, Codex configuration/grants and private-key permissions. Session holds new/connect/test, imports/exports, SFTP, Codex access and forwarding. Help opens documentation, diagnostics and About.

**Configuration → Settings → Language** selects System, Simplified Chinese or English. Language applies and saves immediately, including when you cancel the dialog. Other ordinary preferences require Save. User input, server names, filenames and terminal output remain unchanged.

New settings default to Dark, Nord and a hidden toolbar. **View → Toolbar** toggles and saves visibility. **Theme & Fonts** separately controls application theme, terminal light/dark, presets, font and size. Windows application color mode may differ from system/taskbar mode.

The native control supports ANSI palettes, keyword highlighting (including ANSI precedence), configurable scrollback up to 32,700 lines, an estimated shared scrollback budget and bold-bright colors. Selection foreground/cursor text colors and advanced selection/alternate-scroll modes remain disabled; their saved values are preserved. See the [backlog](docs/BACKLOG.en.md).


The optional toolbar uses compact vector icons with labels, grouped into new sessions, connection actions and session tools (SFTP/Codex/forwarding). Disabled actions follow the current selection. Show it with View → Toolbar.

## Local terminals

Choose the default local shell in **Configuration → Settings → Terminal behavior**: Windows PowerShell, Command Prompt, installed PowerShell 7, Cygwin Bash or WSL. Save; new local terminals and Ctrl+T then use it. Session can also open Cygwin/WSL once without changing the default.

Cygwin must be installed; detect it or choose a root containing `bin/bash.exe` and `bin/cygwin1.dll`. Bash runs embedded without mintty. WSL requires an installed distribution and wsl.exe supporting `--cd`; a blank distribution selects the system default. MyTerm never installs distributions or changes their defaults. Actual WSL Linux interaction remains unverified on the current test machine.

## SSH, passwords and jumps

Create a connection with host, user, port and authentication options. Blank user/port values may inherit OpenSSH configuration. Supported options include Host aliases, Include, key/agent and password/interactive authentication, multiple jumps, first-hop HTTP/SOCKS5 proxies, compression, timeouts and diagnostics.

Save passwords in the connection editor or authentication prompt. MyTerm encrypts its own records with Windows DPAPI CurrentUser. Blank fields retain records; the clear option deletes on save. **Configuration → SSH → Password manager** reveals, updates or deletes records. Selection changes, deactivation and closing clear revealed text. OTPs, key passphrases and host-key confirmations are not automatically saved; native host-key verification remains enabled.

**Configuration → SSH → Jump manager** stores independent jump hosts. Add and order them in the destination connection, including multiple hops. Library changes apply on the next connection. **Check connection / Test connection** authenticates the current route, including next-hop reachability for detailed chains, without executing a remote command. A probe does not replace interactive terminal acceptance.

For “private key permissions too open,” use **Configuration → SSH → SSH key manager → Check / Repair Permissions** to inspect/repair ownership and access for the current account. ACL metadata is backed up; key contents are unchanged and no automatic elevation occurs. App-owned imported key copies receive private permissions.

**Session → Port forwarding manager** supports local `-L`, remote `-R` and dynamic SOCKS `-D`, with independent stop/retry. Channels use the connection's authentication/jumps/proxy and stop when SSH closes. A ready listener does not guarantee destination reachability. X11 options go to OpenSSH and require a separately configured compatible X server and xauth; complete X11 workflows are not claimed.

## SFTP and trzsz

Select a server or SSH tab, open **Session → SFTP file transfer** (also available from toolbar/server context menu), then Connect SFTP. It opens an independent SSH subsystem connection using the same configuration/credentials; additional authentication may be required.

Browse directories; transfer files/trees in batches; create, rename and delete entries; inspect progress, stop and handle conflicts. Transfers use `.myterm-part-*` staging files plus metadata. Cancellation retains both; reconnect and select identical source/destination to resume. Do not change the source or remove staging/metadata. Existing bytes are validated. Upload commit prefers atomic replacement, with backup/rollback otherwise. Recursive transfers do not automatically follow links.

SSH terminals bundle trzsz-go 1.2.2; install compatible `trz`/`tsz` remotely. Run remote `trz` to upload or `tsz file` to download. The SSH context menu also offers uploads. Keep an idle prompt first: the protocol clears unsubmitted input and starts remote trz. Ctrl+C cancels. Some jump/tmux arrangements require relay configuration. **ZMODEM is not supported.**

## Codex

Open **Configuration → Codex → Access and Configuration**, or the toolbar entry. Codex runs as the native CLI without a separate chat sidebar.

Choose the CLI, sign-in/status checks and inherited or dedicated HTTP/SOCKS5 proxies. Dedicated proxies affect only Codex launched by MyTerm, independently of SSH. SOCKS5 uses an authenticated loopback HTTP CONNECT bridge without changing system-wide proxy settings.

SSH access explicitly selects one running SSH tab and grants history reading and command execution separately. MCP exposes only that session, with no password/private-key API. Every command requires confirmation. Independent command channels do not share the interactive shell's directory, environment or tmux state. Closing either associated tab or revoking access ends authorization. Local cancellation cannot guarantee stopping detached remote processes.

**Configuration → Codex → Execution Grants** edits live duration, command allowance, command size, timeout and output limits. Apply preserves consumed commands; renew/reset is separate. New jobs are rechecked after pending approval. Defaults are 15 minutes, 20 commands, 4096 bytes, 60 seconds and 1 MiB.

Local work selects a project and starts/resumes native Codex using `workspace-write` and `on-request`. Terminal children receive `TERM=xterm-256color` and `COLORTERM=truecolor`; xterm here names terminal capabilities, not a web-rendering dependency.

## Logs, data and shortcuts

Automatic logging defaults off. Configure global/per-connection policy, compression, line count, file size and total retention. Shared history-memory budgets do not take effect. Logs can contain sensitive output and are not automatically sent to Codex. Manage logs in settings or export current output from the terminal context menu.

| Shortcut | Action |
| --- | --- |
| Ctrl+T / Ctrl+N | Local terminal / new SSH connection |
| Ctrl+Tab / Ctrl+Shift+Tab | Switch tabs |
| Ctrl+Shift+W | Close tab; Ctrl+W retains shell behavior |
| Ctrl+, / Ctrl+Shift+F | Settings / terminal find |
| Ctrl+Insert / Shift+Insert | Copy / paste; Ctrl+C interrupts by default |
| Ctrl+plus/minus/0, Ctrl+wheel | Font zoom/reset |
| Alt+Enter | Fullscreen |

User data lives under `%LOCALAPPDATA%/MyTermWindows`: `settings.json`, `servers.json`, `jumps.json`, `Credentials/`, `Keys/` and `History/`. Connection exports exclude passwords and private-key contents. DPAPI records cannot be directly migrated between Windows accounts.

Author: Junli Zhang. Track issues and future work in this Windows repository. [UI regression requirements](docs/UI-REGRESSION.en.md) require actual visible-window interaction; screenshots cannot establish acceptance.

## Workspace navigation

Drag tabs to reorder, use Ctrl+Shift+PageUp/PageDown, or select any session from the overflow arrow. View offers horizontal/vertical splits (up to four panes per tab) and explicit broadcast targets. The broadcast warning remains visible until stopped; Codex terminals are excluded. Each pane retains its own shell, SSH route and linked SFTP window.

Favorites and Recently used filter the existing connection sidebar without changing connection IDs. Codex access preselects the active SSH pane; live execution limits remain available from Configuration. Native search supports previous/next, case sensitivity and Chinese/emoji matches across physical wraps. Escape closes the find bar.

SFTP is linked per running SSH session, including separate windows for duplicate connections. “Go to terminal directory” follows a valid OSC 7 file URI reported by the interactive shell; plain prompts are not parsed and no hidden pwd command is injected. Enable OSC 7 in the remote shell prompt or use the SFTP path bar. Reconnect retains the session’s profile snapshot, hops and proxy.

## SSH groups and trzsz transfers

Use the group button beside the sidebar heading, or **Manage SSH Groups…** in the server context menu, to create groups, move connections, rename or dissolve groups. The connection editor still accepts group names directly. Dissolving keeps connections and credentials. Empty groups are local; connection exports retain each connection’s group field.

MyTerm bundles the trzsz client. Install [trzsz](https://trzsz.github.io/) on the remote host too, with `trz` and `tsz` in its PATH.

- Upload: enter `trz` at an empty remote shell prompt and select local files; use `trz -d` for folders. The terminal context menu also offers **trzsz Upload Files…**.
- Download: enter `tsz filename`, or `tsz -d directory`, then choose a local destination.
- After cancelling, wait until the transfer ends and the shell prompt returns before typing. Multi-hop connections need no extra setup. The separate `rz/sz` protocol is unsupported by this Windows integration.

The Codex SSH access page has a fixed **Save Configuration / Start Codex Tab / Close** footer. Save stores defaults; Start creates access to the selected SSH tab.

## Menus and terminal keys

- Configuration → Settings: language, theme/font, highlighting, terminal behavior, cursor/history, keys, mouse and window preferences.
- Configuration → SSH: credentials, keys, jump hosts and connection groups. Private-key permission repair is inside the key manager.
- Configuration → Codex: Access and Configuration, and Execution Grants. The Codex toolbar button is a shortcut to the same hub.
- Session: create/connect/test, SFTP, forwarding, import/export and close. The plus menu only creates sessions.
- Help: guide, diagnostics and About.

With terminal focus, Tab/Shift+Tab, navigation/editing keys, function keys and ordinary Ctrl/Alt combinations go to Microsoft's native terminal. Explicit application shortcuts remain available. F10 and bare Alt do not switch the terminal into application menu mode. Menus and settings retain normal Windows Tab navigation and Escape behavior. Ctrl+Shift+P is the recommended Settings shortcut; the Ctrl+comma compatibility binding remains unverified on this desktop.
