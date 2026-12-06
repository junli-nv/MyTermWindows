# MyTerm Windows 0.6 user guide

[简体中文](README.zh-CN.md) · [Development guide](docs/DEVELOPMENT.en.md) · [Configuration checklist](docs/PARITY.en.md)

## Install and update

Download the Windows x64 portable ZIP from [MyTermWindows Releases](https://github.com/junli-nv/MyTermWindows/releases), extract the entire folder and run `MyTerm.Windows.exe`.
The .NET runtime is included. Microsoft Edge WebView2 Runtime is required. SSH/SFTP use Windows OpenSSH Client; install and sign in to Codex CLI separately.
Targets are Windows 10 22H2 / Windows 11 x64. Automated validation currently runs on Windows Server 2022.

Local development publishing updates the fixed `dist/MyTermWindows` installation and its desktop shortcut.
The installer refuses to terminate running SSH sessions to replace files; close the application before publishing.
User settings, credentials and keys are stored separately from the executable.

## Language and preferences

Use **Tools → Settings…**, then **Language / 语言**, to select System, Simplified Chinese or English. Save to update open application windows immediately.
Terminal output, filenames, server names and user input are not translated.

The main settings sections follow macOS: Language, Theme and font, Output highlighting, Terminal behavior, Jump hosts, SSH passwords and SSH keys.
Additional Windows keyboard, mouse, window and scrollback options are retained.
Themes include the nine macOS presets, six editable colors, a 16-color ANSI palette and bright-bold behavior.
Highlight rules support ordering, whole words, case sensitivity and preservation of existing ANSI colors. Highlighting changes rendering only.

## SSH and saved passwords

Create or edit a connection with its name, host, username and port. Blank usernames/ports inherit OpenSSH configuration.
Automatic, password/interactive and key/agent authentication, native Host aliases and Include, multi-hop ProxyJump, a detailed jump-host library,
compression, timeouts, diagnostics and port forwarding are supported.

Save a password in the connection editor or select **Remember password** in the authentication dialog.
MyTerm owns its encrypted password records; Windows uses DPAPI CurrentUser protection.
Blank password fields retain an existing record. Select the clear-password option and save to remove it.
Use **Settings → SSH passwords** or **Tools → Password manager** to update, copy or delete saved passwords.
Ordinary passwords are scoped to the connection/account identity. OTPs, private-key passphrases and host-key confirmations are not automatically saved.
Rejected cached passwords stop being reused. Native SSH host-key verification remains enabled.

The jump-host library stores individual hosts and authentication options. Add and order them in a destination connection.
Library updates apply on the next connection; exported destination profiles retain password-free snapshots.
Ambiguous prompts never receive a guessed destination password.

SSH supports unauthenticated HTTP / SOCKS5 proxies. For jump chains, the proxy reaches the first hop.
SSH and Codex proxy settings are separate. Local `-L`, remote `-R` and dynamic SOCKS `-D` rules start after the main SSH login. Open **Connection → Port forwarding manager** or the toolbar button to inspect each rule, disable it or retry a failed listener. Independent SSH channels use the same authentication/jumps/proxy configuration; they do not reuse a ControlMaster. A failed listener leaves the main terminal running. Closing SSH stops its forwarding channels. Listener readiness does not guarantee destination reachability.
X11 options are forwarded to native OpenSSH and additionally require a compatible Windows X server and xauth.

## SFTP

Use the **SFTP** toolbar button, **Connection → SFTP file transfer**, or a server context menu.
Select a server or SSH tab, then **Connect SFTP**.
Windows opens an independent SSH subsystem connection using the same configuration and stored credentials; additional host-key or interactive prompts may appear.

- Browse directories, go up, enter a path and refresh.
- Upload/download multiple files or directory trees, with progress, stop and overwrite confirmation.
- Create directories, rename items and remove files or empty directories.
- Upload to a temporary file, then use OpenSSH atomic replacement where supported. Servers without atomic replacement use a backup/restore commit; a failed restore reports the retained backup path.
- Download to `.part` before replacing the destination. Cancellation retains matching temporary files and metadata. Reconnect, then select the same source and destination to resume. Upload identity includes a source SHA256; downloads check connection, remote path, size and modification time. Retained bytes are validated. Clean download cancellations save a local checksum, allowing only missing bytes to be fetched; uncheckpointed crashes require a prefix check. Do not remove partials or change the source. Conflicts offer Overwrite/Skip and batch-wide equivalents; progress shows newly transferred throughput.
- Do not automatically follow symbolic links/junctions. Depth and entry counts are bounded. Invalid Windows filenames are reported rather than silently renamed.

## Codex integration

Use **Tools → Codex integration** or the **Codex integration** toolbar button. There is no separate conversation sidebar.

**Codex configuration** contains executable selection, sign-in/status checks, inherited or dedicated HTTP/SOCKS5 proxies, authentication and HTTPS diagnostics.
SOCKS5 uses a loopback HTTP CONNECT bridge with random credentials and upstream destination DNS.
The proxy affects only Codex processes launched by MyTerm; it does not change global Windows or SSH proxy settings.

**SSH session access** lets you select an open SSH tab and explicitly choose history access and command execution before starting an associated Codex terminal.
The MCP interface exposes only that authorized SSH session: bounded output/history pages, an approved independent SSH command channel and cancellation.
It exposes no password/private-key management API. Every command requires confirmation.
Configure duration, command allowance, command size, timeout and output limits. Renew the original Codex association without creating another tab.
Closing either associated tab or stopping access revokes permissions.
The independent command channel does not share the terminal's current directory, environment or tmux state.
Cancelling the local SSH process does not guarantee termination of already detached remote processes.

**Local work** selects a project directory and starts or resumes native Codex, using Codex's own workspace-write sandbox and on-request approvals.

## History, data and shortcuts

Automatic logging is off by default. Configure global and per-connection follow/always/never policies, gzip, line/memory/file/total limits independently.
Rotation uses uncompressed size; total retention uses actual disk usage. The memory budget estimates scrollback, not total process memory.
Logs may contain sensitive displayed text and are not automatically sent to Codex. View/export/delete them in Settings.
The terminal context menu can export current output even with automatic logging disabled.

Ctrl+Tab / Ctrl+Shift+Tab switch tabs; Ctrl+Shift+W closes a tab. Ctrl+W remains the shell's delete-word shortcut.
Ctrl+Insert / Shift+Insert copy/paste; Ctrl+C sends interrupt by default. Optional Ctrl+Shift and Windows clipboard modes are available.
Ctrl+, opens settings; Ctrl+plus/minus/0 and Ctrl+wheel change font size; Alt+Enter toggles fullscreen.

User data is under `%LOCALAPPDATA%/MyTermWindows`:
`settings.json` (preferences), `servers.json` (connections), `jumps.json` (jump library), `Credentials/` (encrypted passwords),
`Keys/` (app-owned private-key copies) and `History/` (logs).
Connection exports contain neither passwords nor private-key contents. Protect this data; DPAPI records are not a directly portable backup across Windows accounts.

## Validation and remaining differences

This is a Windows preview. See the [validation record](docs/VALIDATION.en.md) and [macOS configuration checklist](docs/PARITY.en.md).
Split panes, ZMODEM, full backup migration, Codex SSH conversation management and external IDE registration remain incomplete. trzsz and SFTP resume are implemented with the scope described below.

## Windows menus and trzsz

File contains new sessions and import/export; Edit contains clipboard and connection editing; View contains sidebar/full screen; Connection contains SFTP, reconnect and port forwarding; Tools contains Codex, credentials, settings and diagnostics; Help contains the guide and About. The compact toolbar retains new/connect, SFTP, forwarding and Codex. Menu access keys and existing terminal shortcuts are preserved.

SSH tabs bundle official MIT-licensed trzsz-go 1.2.1. Run remote `trz` to upload or `tsz file` to download; install compatible trzsz commands on the remote host first. File/directory pickers and protocol progress come from the bundled component. Use the SSH terminal context menu to upload selected files/folders; confirm an empty shell prompt because the drag-upload protocol clears unsubmitted input and runs remote trz. Ctrl+C cancels the protocol. A jump server tmux may require `trzsz --relay ssh ...` on the onward connection. This is trzsz support, not ZMODEM support. Windows ZMODEM and physical tmux/device combinations remain unverified.
