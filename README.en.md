# MyTerm Windows 2.0.6 user guide

[简体中文](README.zh-CN.md) · [Developer guide](docs/DEVELOPMENT.en.md) · [Backlog](docs/BACKLOG.en.md)

MyTerm Windows is an independent WPF application using Microsoft's native terminal control, ConPTY and Windows OpenSSH, focused on SSH/SFTP and Codex.

## Install and update

Download the x64 portable ZIP from [Releases](https://github.com/junli-nv/MyTermWindows/releases), extract the complete folder and run `MyTerm.Windows.exe`. .NET and native terminal dependencies are included. SSH/SFTP use the bundled OpenSSH client; no Windows OpenSSH Client installation is required; install and sign in to Codex CLI separately.

The `OpenSSH` folder includes the Microsoft-published Windows client, SFTP/SCP tools, key tools, native crypto dependency, auxiliary executables and licenses. No system OpenSSH client, .NET or Visual C++ runtime installation is required for the default workflow. Keep the complete folder together. SSH configuration/keys/known_hosts stay in `%USERPROFILE%/.ssh` by default; per-connection configuration overrides remain available. MyTerm records stay in `%LOCALAPPDATA%/MyTermWindows`, outside the installation. No SSH server or agent service is installed. MyTerm terminal children prepend the bundled OpenSSH and Transfer directories to their own PATH, so ssh/sftp/scp/trz/tsz commands are available without changing system PATH. Cygwin/WSL are optional external terminal environments; hardware tokens may require vendor middleware. Codex remains a separate installation.

Targets are Windows 10 22H2 / Windows 11 x64; current validation runs on Windows Server 2022 x64. This is a stable release; see [validation scope](docs/VALIDATION.en.md) for tested behavior and limits.

Close the application before replacing its complete program folder. Development scripts use `dist/MyTermWindows` and the **MyTerm Windows** desktop shortcut. User data is stored independently; updating does not migrate or clear preferences.

## Menus and preferences

The compact native workbench uses a session tree, central terminal and resizable right SFTP pane, small consistent controls and themed selection states. The interface palette is separate from terminal color presets.

Menus are **Configuration, Session, Edit, View, Help**. Configuration holds settings, SSH management, Codex configuration/grants and **Exit MyTerm**. Session holds new/edit/test/reconnect, imports/exports, SFTP, forwarding and Close current tab. Help contains Diagnostics and About.

**Configuration → Settings → Language** selects System, Simplified Chinese or English. Language applies and saves immediately, including when you cancel the dialog. Mouse actions and Terminal selection/full-screen scrolling/bell settings also apply and save immediately. Other ordinary preferences require Save. User input, server names, filenames and terminal output remain unchanged.

New settings default to Dark, Nord and a hidden toolbar. **View → Toolbar** toggles and saves visibility. **Theme & Fonts** separately controls application theme, terminal light/dark, presets, font and size. Windows application color mode may differ from system/taskbar mode.

The native control supports ANSI palettes, keyword highlighting (including ANSI precedence), configurable scrollback up to 32,700 lines, an estimated shared scrollback budget and bold-bright colors. Selection foreground and cursor text colors remain disabled; their saved values are preserved. See the [backlog](docs/BACKLOG.en.md).


The optional toolbar provides new sessions, reconnect, SFTP, Codex access, **Execution grants** and forwarding. Show it with View → Toolbar; it remains hidden by default.

## Local terminals

Choose the **Default local terminal** in **Configuration → Settings → Terminal behavior**. Windows PowerShell, CMD, PowerShell 7, Cygwin and WSL each have an independent configuration page. Editing another page does not change the default terminal. Save; new local terminals and Ctrl+T use the selected default. Session can also open Cygwin/WSL once without changing it.

Cygwin must be installed; detect it or choose a root containing `bin/bash.exe` and `bin/cygwin1.dll`. Bash runs embedded without mintty. Its starting directory uses a Windows path; leave it empty for the Cygwin home selected by the login configuration. WSL has separate Windows process and Linux starting directories; the latter defaults to the Linux home and becomes the generated `--cd` argument. A blank distribution selects the system default. WSL remains an optional installation; MyTerm does not install it or change the system default distribution. Real Ubuntu 24.04/WSL2 interaction was validated on Windows 10 19045 with WSL 3.0.1; other environments have separate coverage limits.

Each page offers an optional executable path, custom launch arguments, the actual command preview and **Test launch** using the unsaved profile in a native terminal. Custom arguments replace the automatic argument list exactly; for WSL this disables automatic distribution/`--cd` fields. The Windows process working directory still applies. Legacy shared starting-directory values are preserved when first loaded; after saving the new pages, each terminal's values are independent.

By default, a process exit retains its tab and output. Ctrl+D goes to the running shell; once the session has ended, a fresh Ctrl+D closes that pane, or the tab if it is the last pane. Holding the first Ctrl+D does not close the ended pane through key repeats. R/r reopens a local terminal or reconnects SSH; the status bar, Session menu and tab context menu also expose this action. Text editors and inactive panes do not consume R. The optional automatic-close preference remains available. A shell's own logout scripts can clear its screen independently of MyTerm.

**Terminal Behavior → Prefer terminal text selection on left drag** is off by default. Enable it to drag-select when Vim, tmux or Codex owns the mouse. Small movements and clicks reach the program on release; the wheel is unchanged. Local selection replaces the program's left-drag actions. Windows drag thresholds classify the gesture before sending a press. Copy on select remains independent; Shift+drag still works. Focus/capture loss or screen changes cancel unfinished gestures. The setting saves immediately and survives closing or cancelling Settings.

## SSH, passwords and jumps

See [jump-host requirements and troubleshooting](docs/SSH-JUMP-HOSTS.en.md).

Create a connection with host, user, port and authentication options. Blank user/port values may inherit OpenSSH configuration. Supported options include Host aliases, Include, key/agent and password/interactive authentication, multiple jumps, first-hop HTTP/SOCKS5 proxies, compression, timeouts and diagnostics.

Automatic mode tries keys first and limits unrelated identities when a key is selected. Only OpenSSH-confirmed key exhaustion before any challenge or successful login allows one same-tab password retry; key-only mode never falls back. Cancelling password entry retains the old record; a successful remembered change updates it in place. Named hops are resolved individually, and ambiguous prompts require manual input.

Save passwords in the connection editor or authentication prompt. MyTerm encrypts its own records with Windows DPAPI CurrentUser. Blank fields retain records; the clear option deletes on save. **Configuration → SSH → Password manager** reveals, updates or deletes records. Selection changes, deactivation and closing clear revealed text. OTPs, key passphrases and host-key confirmations are not automatically saved; native host-key verification remains enabled.

Expand **Jump chain / ProxyJump** in the SSH connection editor and click **Add hop…** to configure host, user, port, authentication and optional OpenSSH configuration for each level. Edit, reorder or remove levels directly. Saved jump hosts are optional via **Add from jump library**; the advanced alias path is an alternative, not an additional route. Hop passwords are staged in memory until the parent connection is saved, then encrypted separately; cancelling the parent writes none. Unsaved connection checks can use these in-memory hop passwords. Library metadata edits do not alter copied routes. **Configuration → SSH → Jump manager** remains available for reusable single hosts. **Check connection / Test connection** authenticates the current route, including next-hop reachability for detailed chains, without executing a remote command. A probe does not replace interactive terminal acceptance.

For “private key permissions too open,” use **Configuration → SSH → SSH key manager → Check / Repair Permissions** to inspect/repair ownership and access for the current account. ACL metadata is backed up; key contents are unchanged and no automatic elevation occurs. App-owned imported key copies receive private permissions.

**Session → Port forwarding manager** supports local `-L`, remote `-R` and dynamic SOCKS `-D`, with independent stop/retry. Channels use the connection's authentication/jumps/proxy and stop when SSH closes. A ready listener does not guarantee destination reachability. X11 options go to OpenSSH and require a separately configured compatible X server and xauth; complete X11 workflows are not claimed.

## SFTP and trzsz

Select an open SSH tab (or its active split pane), open **Session → SFTP file transfer** or the toolbar SFTP button, then Connect SFTP. Files appear in a resizable right sidebar, with the exact SSH title and endpoint always visible. Switching tabs switches the linked panel; local/Codex tabs show a placeholder. Sidebar selection alone never retargets SFTP. Each panel uses an independent SSH subsystem with the session’s saved route/credentials; additional authentication may be required. Clicking the SFTP × closes and disconnects every cached SFTP panel. Busy operations require confirmation and are stopped on confirmation; SSH terminals continue running. Reopening creates a disconnected panel. Switching SSH tabs alone retains their independent SFTP connections; closing one SSH session disposes only its panel.

Right-click the file list (or use **More actions…**) for upload/download, new folder, rename, delete, terminal directory and refresh. F2 renames, Delete removes and F5 refreshes. A right-click on an unselected row selects that row; a right-click on a selected row preserves the multiple selection.

Deletion supports nonempty folder trees and permanently removes their contents after confirmation. Links are removed without walking their targets. Root deletion is refused; detected type/canonical-path changes stop the operation. Cancellation or failure can leave an already-deleted subset: there is no rollback, and refreshed results/counts should be checked. SFTP v3 cannot guarantee atomic protection against an adversary concurrently replacing paths.

Browse directories; transfer files/trees in batches; create, rename and delete entries; inspect progress, stop and handle conflicts. Transfers use `.myterm-part-*` staging files plus metadata. Cancellation retains both; reconnect and select identical source/destination to resume. Do not change the source or remove staging/metadata. Existing bytes are validated. Upload commit prefers atomic replacement, with backup/rollback otherwise. Recursive transfers do not automatically follow links.

SSH terminals bundle trzsz-go 1.2.1; install compatible `trz`/`tsz` remotely. Run remote `trz` to upload or `tsz file` to download. The SSH context menu also offers uploads. Keep an idle prompt first: the protocol clears unsubmitted input and starts remote trz. Ctrl+C cancels. Some jump/tmux arrangements require relay configuration. **ZMODEM is not supported.**


Drag local files or folders from Explorer into the **SSH terminal content area**. Confirm that this session is at an idle shell prompt; trzsz then starts the remote upload into that shell’s current directory. Multiple files and recursive folders are supported, including spaces and Unicode names. Cancel leaves the remote shell unchanged and local sources are always retained. The same route works through SSH jump hosts. Remote `trz` must be installed and on PATH. Local/Codex terminals do not accept this upload drop. Only actual files/folders on local drive-letter paths are supported; virtual mail attachments/network paths are rejected. Select up to 1,000 items with at most 24,000 UTF-8 bytes of combined quoted paths per batch.

SFTP directory navigation retains the previous complete listing while awaiting a response. The file list remains selectable/scrollable; conflicting actions are unavailable until completion. Its own theme template also keeps disconnected/disabled and empty states out of system light chrome. Failed navigation restores the actual current path and retains its listing.

## Codex

Open **Configuration → Codex → Access and configuration**. Configure CLI, login and a dedicated HTTP/SOCKS5 proxy; login checks and conversation metadata operations use the same private proxy. Starting a task checks login and continues it after device login when needed. Local work uses native Codex with workspace-write / on-request.

For SSH, select a running target and then create or continue a conversation. Search and filter by saved SSH identity, rename records or change the storage location for future conversations. A record removal preserves Codex history and files. Conversations cannot open twice concurrently; switching targets shows a warning and creates fresh authorization. The terminal banner identifies the current SSH target.

The fixed execution bar provides **Allow once / Always allow / Reject**, mode switching, quota/expiry, current-command cancellation and execution settings. Always allow is limited to the current association’s duration and budget. New configurations default to 60 minutes / 300 commands, 16 KiB commands, 4 MiB output, a 60-second reminder, a 600-second hard limit and a separate 60-second transfer limit. Existing settings are preserved. Renewal applies limits, resets usage and cancels old work locally. Read every retained output page first. Timeout, truncation or tool cancellation permits independent queries under a valid grant after reporting the gap; never blindly retry side effects. Clicking Cancel command pauses execution until an explicit UI resume. SSH launch overrides can apply to one launch; edit defaults separately. Local launches do not save SSH limits. Independent Windows OpenSSH channels may authenticate again; they do not share the original connection, cwd or tmux state.

Codex can upload/download files and recursive directories using MyTerm SFTP tools, including validated resume. Every transfer requires separate confirmation even in command Always allow mode. MCP interface health and optional external registration are available in configuration; external clients cannot borrow internal execution grants. See the [complete Codex guide](docs/CODEX.en.md) for scope, limits and cancellation semantics.

## Logs, data and shortcuts

Automatic logging defaults off. Configure global/per-connection policy, compression, line count, file size and total retention. Shared history-memory budgets estimate and divide retained native scrollback; they do not cap total process memory. Logs can contain sensitive output and are not automatically sent to Codex. Manage logs in settings or export current output from the terminal context menu.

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

Drag tabs to reorder, use Ctrl+Shift+PageUp/PageDown, or select any session from the overflow arrow. View offers horizontal/vertical splits (up to four panes per tab) and explicit broadcast targets. The broadcast warning remains visible until stopped; Codex terminals are excluded. Each pane retains its own shell, SSH route and linked SFTP panel.

Double-click a connection or press Enter to connect. Drag it onto a group heading/member to move it into that group; drop on **Drop here to remove from group** to ungroup it. The group manager remains available for creating/renaming/dissolving groups. Search, Favorites/Recently used filters and the extra Connect button have been removed; imported metadata is preserved. Codex access preselects the active SSH pane; live execution grants are available from Configuration and the toolbar. Native search supports previous/next, case sensitivity and Unicode across physical wraps.

SFTP is linked per running SSH session, including separate right-side panels for duplicate connections. “Go to terminal directory” follows a valid OSC 7 file URI reported by the interactive shell; plain prompts are not parsed and no hidden pwd command is injected. Enable OSC 7 in the remote shell prompt or use the SFTP path bar. Right-click a tab for **Session history** (its retained terminal output and scoped saved logs) or **Session configuration**. Opening history does not enable disk logging. Configuration saves apply to new connections and reconnect; the current SSH connection retains its original route. Reconnect reads the latest saved profile and resets its old SFTP connection.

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

## Reporting problems

Open **Help → Diagnostics** and start a new recording before reproducing the issue. Mark the problem time, stop and export the ZIP; attach it with expected/actual behavior and steps to reproduce. The package includes JSON and Chinese/English summaries. Recording is off by default, lasts at most 15 minutes and keeps the latest 5,000 events in memory; older-event loss is reported. It records dimensions, focus, scrolling, byte counts and MCP request/reply state, never terminal text, credentials, hostnames, paths or configuration files. Closing the diagnostic window keeps recording; exiting MyTerm clears it. Nothing is uploaded automatically. An empty/passing report is not proof that an intermittent failure is absent.


## Resources with multiple tabs

Idle panes stop polling output; active output uses bounded batches and reusable buffers. Closing tabs releases their native terminal windows immediately. The shared history-memory setting is an estimate for terminal buffers, not a total process-memory cap; Windows shells, SSH helpers and the WPF/runtime base also use memory. The portable package is Windows x64 and retains the standalone .NET/WPF runtime.

## Mouse and terminal selection

Choose **Configuration → Settings → Terminal** for selection, full-screen scrolling and bell behavior; choose **Mouse** for auto-copy, right-click and middle-click. Windows font scaling uses Ctrl+plus/minus/0; wheel/touchpad gestures only scroll. Legacy mouse zoom stays disabled with an explanation. These choices save immediately, including on Cancel. New preferences use single-click word and right-click Paste; existing choices are preserved. In Single-click word mode, release selects a word/string and double-click selects its logical line. In Double-click word mode, a single click clears, the first double-click selects a word and a later double-click of the same word selects the line. Drag remains character selection; Alt+drag is rectangular. Shift+right-click, Apps and Shift+F10 open the menu. Shift bypasses application mouse reporting for local selection.

Full-screen Fast scroll uses four steps per wheel notch; Pages sends Page Up/Down. Ordinary shell history uses native scrolling; built-in Codex uses Standard. Logical-line recovery in full-screen redraws is conservative: full terminal edge, non-whitespace continuation and matching attributes; visible pane borders limit selection to that pane’s physical row. Borderless same-style panes and full-width hard lines can be ambiguous. See the [interaction review](docs/UX-COMPATIBILITY.en.md).
