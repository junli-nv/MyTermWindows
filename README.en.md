# MyTerm Windows 1.1.0 user guide

[简体中文](README.zh-CN.md) · [Development guide](docs/DEVELOPMENT.en.md) · [Configuration checklist](docs/PARITY.en.md)

## Install and update

Download the Windows x64 portable ZIP from [MyTermWindows Releases](https://github.com/junli-nv/MyTermWindows/releases), extract the entire folder and run `MyTerm.Windows.exe`.
The .NET runtime is included. The terminal uses Microsoft’s native control; no WebView2 Runtime is required. SSH/SFTP use Windows OpenSSH Client; install and sign in to Codex CLI separately.
Targets are Windows 10 22H2 / Windows 11 x64. Automated validation currently runs on Windows Server 2022.

Local development publishing updates the fixed `dist/MyTermWindows` installation and its desktop shortcut.
The installer refuses to terminate running SSH sessions to replace files; close the application before publishing.
User settings, credentials and keys are stored separately from the executable.

## Language and preferences

Use **Configuration → Settings…**, then **Language / 语言**, to select System, Simplified Chinese or English. Selecting a language updates open windows and saves immediately. Cancel or Close keeps this choice; other settings still require Save.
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
Use **Settings → SSH passwords** or **Configuration → Password manager** to update, copy or delete saved passwords.
Ordinary passwords are scoped to the connection/account identity. OTPs, private-key passphrases and host-key confirmations are not automatically saved.
Rejected cached passwords stop being reused. Native SSH host-key verification remains enabled.

The jump-host library stores individual hosts and authentication options. Add and order them in a destination connection.
Library updates apply on the next connection; exported destination profiles retain password-free snapshots.
Ambiguous prompts never receive a guessed destination password.

SSH supports unauthenticated HTTP / SOCKS5 proxies. For jump chains, the proxy reaches the first hop.
SSH and Codex proxy settings are separate. Local `-L`, remote `-R` and dynamic SOCKS `-D` rules start after the main SSH login. Open **Session → Port forwarding manager** or the toolbar button to inspect each rule, disable it or retry a failed listener. Independent SSH channels use the same authentication/jumps/proxy configuration; they do not reuse a ControlMaster. A failed listener leaves the main terminal running. Closing SSH stops its forwarding channels. Listener readiness does not guarantee destination reachability.
X11 options are forwarded to native OpenSSH and additionally require a compatible Windows X server and xauth.

## SFTP

Use the **SFTP** toolbar button, **Session → SFTP file transfer**, or a server context menu.
Select a server or SSH tab, then **Connect SFTP**.
Windows opens an independent SSH subsystem connection using the same configuration and stored credentials; additional host-key or interactive prompts may appear.

- Browse directories, go up, enter a path and refresh.
- Upload/download multiple files or directory trees, with progress, stop and overwrite confirmation.
- Create directories, rename items and remove files or empty directories.
- Upload to a temporary file, then use OpenSSH atomic replacement where supported. Servers without atomic replacement use a backup/restore commit; a failed restore reports the retained backup path.
- Download to `.part` before replacing the destination. Cancellation retains matching temporary files and metadata. Reconnect, then select the same source and destination to resume. Upload identity includes a source SHA256; downloads check connection, remote path, size and modification time. Retained bytes are validated. Clean download cancellations save a local checksum, allowing only missing bytes to be fetched; uncheckpointed crashes require a prefix check. Do not remove partials or change the source. Conflicts offer Overwrite/Skip and batch-wide equivalents; progress shows newly transferred throughput.
- Do not automatically follow symbolic links/junctions. Depth and entry counts are bounded. Invalid Windows filenames are reported rather than silently renamed.

## Codex integration

Use **Configuration → Codex integration** or the **Codex integration** toolbar button. There is no separate conversation sidebar.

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

Menus are ordered Configuration, Session, Edit, View, Help. Configuration contains settings (including fonts), passwords, keys, jump hosts, Codex settings and private-key permission repair. Session contains new sessions, connection editing/testing, imports/exports, SFTP, Codex access and forwarding. View controls the sidebar, toolbar, status bar and fullscreen. Help contains documentation, diagnostics and About. The compact toolbar retains new/connect, SFTP, Codex and forwarding.

SSH tabs bundle official MIT-licensed trzsz-go 1.2.1. Run remote `trz` to upload or `tsz file` to download; install compatible trzsz commands on the remote host first. File/directory pickers and protocol progress come from the bundled component. Use the SSH terminal context menu to upload selected files/folders; confirm an empty shell prompt because the drag-upload protocol clears unsubmitted input and runs remote trz. Ctrl+C cancels the protocol. A jump server tmux may require `trzsz --relay ssh ...` on the onward connection. This is trzsz support, not ZMODEM support. Windows ZMODEM and physical tmux/device combinations remain unverified.

## 1.1.0 SSH and dialog fixes

Use **Configuration → SSH private-key permissions** (also available from the key manager and connection editor) to inspect a private key and repair its owner/access rules for the current Windows account. The tool backs up the original ACL metadata under KeyPermissionBackups, does not change key contents and does not elevate automatically. Imported app-owned keys receive private access rules.

Authentication, connection-editor and Codex proxy password fields have a Show password switch. The password manager explicitly reveals the selected saved password; switching selection, deactivating or closing the window clears its plaintext display. Updating a saved password has a Save password button. Management windows have explicit Done/Close controls; SSH alias import has Import and Cancel.

Use **Session → Test connection**, the connection editor or jump manager to authenticate through the configured SSH route. Detailed jump routes first test the first hop and its ability to reach the next SSH server, then authenticate to the destination through the complete chain. Native alias routes test the complete route. Tests execute no remote command and retain normal host-key verification. Multi-level chains remain supported; the editor shows their order with Move up/Move down controls.
Language selection in Configuration → Settings → Language applies and saves immediately. Cancel/Close retains the language, while other unsaved settings remain unchanged. Restore defaults retains your current language.

## Default local terminal, Cygwin and optional WSL

Open Configuration → Settings → Terminal → Default local shell. Choose Windows PowerShell, Command Prompt, PowerShell 7, Cygwin Bash or WSL, then Save. New local terminal and Ctrl+T follow this preference. Session → New Cygwin terminal / New WSL terminal open that shell once without changing your default.

Cygwin must already be installed. MyTerm detects registered installations and C:\cygwin64 / C:\cygwin, or accepts the root you choose (containing bin/bash.exe and bin/cygwin1.dll). Bash runs embedded with --login -i; no external mintty is used. PATH and TERM changes apply only to the shell process. A configured Windows starting directory is retained through login; blank uses Cygwin's home directory.

WSL is optional and must have an installed distribution. Leave the distribution field blank for the system default or enter an installed name; Detect WSL distributions lists available names. The app checks availability before opening and never installs WSL or changes its default distribution. Requires a wsl.exe supporting --cd; blank starting directory uses Linux home. This machine has no usable WSL distribution, so actual Linux-session interaction is not yet verified. See https://learn.microsoft.com/en-us/windows/wsl/basic-commands and https://www.cygwin.com/cygwin-ug-net/setup-env.html.
Application theme: Configuration → Settings → Theme and font. Follow Windows app color reads application mode, which can differ from system/taskbar mode. Choose Dark explicitly to use dark controls independently; terminal colors have a separate setting.

## 1.1.0 terminal identity, live authorization and theme fixes

Interactive ConPTY sessions declare TERM=xterm-256color, COLORTERM=truecolor, TERM_PROGRAM=MyTerm and the app version. Inherited NO_COLOR is removed from that child environment; the launcher and redirected probes are unchanged. Restart an already running Codex tab to inherit the corrected environment.

Configuration → Codex execution authorization opens the active-association editor. Used/remaining commands and expiry refresh locally. Apply keeps used commands, restarts the grant duration from now and updates future command acceptance immediately. Renew/reset is separate. Accepted jobs keep their captured limits; changes during an approval prompt are rechecked before a new SSH job starts. Read-only/revoked associations cannot acquire execution access here. Each command still requires approval. Defaults can be changed separately or saved along with an active edit.

New settings default to Dark, Nord and a hidden toolbar. View → Toolbar toggles and persists visibility. Existing explicit theme choices remain saved until changed. Application confirmation/error windows now use the app theme, including close-session, delete and SSH host-key prompts. Jump/SSH editor brushes update live; expanders, checkboxes, scrollbars, dropdowns, tables, tooltips and Codex panels use shared theme resources. About credits Junli Zhang and links to this Windows repository.

The bottom Check configuration action is replaced by Check connection, which immediately authenticates the current draft route without executing a remote command. The duplicate connection-test action inside the authentication section is removed.
## Native terminal in 1.1.0

The browser terminal has been replaced by a Microsoft native WPF terminal control. SSH, SFTP and Codex remain MyTerm features. Find uses Ctrl+Shift+F; the search bar occupies its own row rather than covering a native window.

Keyword decorations, custom/shared scrollback budgets, custom selection/cursor text colors, bold-bright and advanced selection/alternate-scroll options are not exposed by this control. Their previous values are preserved, and the unavailable controls are disabled with notes. ANSI colors, normal native selection and session log rotation remain available. See [architecture and acceptance](docs/NATIVE-TERMINAL.en.md).
