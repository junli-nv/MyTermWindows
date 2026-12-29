# Windows developer guide

[简体中文](DEVELOPMENT.zh-CN.md) · [User guide](../README.en.md) · [Backlog](BACKLOG.en.md)

## Build and install

Use Windows x64 and .NET SDK 10. Run `build/prepare-openssh-client.ps1` for the pinned bundled client; Windows built-in sshd is a loopback regression prerequisite only. Dependencies are pinned in `src/packages.lock.json`.

```powershell
./native/build.ps1
./build/prepare-openssh-client.ps1
./build/build-transfer-bridge.ps1
dotnet restore src/MyTerm.Windows.csproj --locked-mode -r win-x64
dotnet publish src/MyTerm.Windows.csproj -c Release -r win-x64 --self-contained true --no-restore -o dist/MyTermWindows-v2.1.0
./build/package-v2.1.0.ps1 -Phase App
Expand-Archive dist/MyTermWindows-v2.1.0-win-x64.zip "dist/Verified MyTerm 2.1.0"
./build/validate-v2.1.0.ps1 -OutputDirectory "dist/Verified MyTerm 2.1.0/MyTermWindows"
./build/validate-v2.1.0.ps1 -OutputDirectory "dist/Verified MyTerm 2.1.0/MyTermWindows" -Ssh
./build/package-v2.1.0.ps1 -Phase Evidence -EvidenceDirectory "dist/Verified MyTerm 2.1.0/MyTermWindows"
./build/install-local.ps1 -SourceDirectory "dist/Verified MyTerm 2.1.0/MyTermWindows"
./run.ps1
```

`build.ps1 -Publish` builds a candidate, preferring `tools/dotnet/dotnet.exe` if present. Validate the final extracted package before explicitly running `build/install-local.ps1 -SourceDirectory <extracted-directory>`. Installation stages files, retains the previous version and points the desktop shortcut to `dist/MyTermWindows/MyTerm.Windows.exe`. Close the installed app first: replacement refuses to terminate active SSH sessions. AppData is independent of program updates.

## Architecture

WSL command lines must leave ordinary option tokens unquoted. On Windows 10 with WSL 3.0.1, `wsl.exe "--cd" "~"` is interpreted as a Linux command and exits 127, while `wsl.exe --cd ~` works. `WslIntegration.CommandLine` quotes only arguments containing whitespace/quotes or empty values; only the WSL branch of ConPtySession uses it. Preserve the existing quoting route for SSH and other programs. A parsed argument array alone cannot establish WSL compatibility.

On a machine with an installed distribution and an unlocked desktop, run the final extracted executable with `--smoke-test --interactive-ui --uia-input --wsl-ui-test`. It uses isolated application settings and actual menu/keyboard input, and checks rendered shell output for default-home launch, explicit distribution plus a space-containing directory, and WSL as the default Ctrl+T shell in both themes/languages. `wsl-ui-result.txt` must contain all four state markers and the final completion marker. An unavailable WSL environment is untested, never a pass. A real external machine requires authorization for that specific run; do not include its credentials, inventory or private diagnostics in release evidence.

| Area | Files and contract |
| --- | --- |
| Application | Program.cs, MainWindow.cs/XAML; helper modes precede WPF/console initialization |
| Terminal | ConPtySession.cs, TerminalPane.Native.cs, NativeTerminalConnection.cs, NativeTerminalAutomation.cs; ConPTY + Microsoft native control |
| Preferences | AppSettings.cs, SettingsWindow.cs, TerminalPreferences.cs; validate before atomic persistence |
| Localization | L10n.cs, Locales/en*.json; Chinese canonical strings, English overlays, live switching |
| Connections | Profiles.cs, ProfileDialog.cs, ConnectionLibraries.cs, SshNetworkOptions.cs; native OpenSSH resolution |
| Authentication | SshCredentialStore.cs, SshAuthentication.cs; DPAPI records, authenticated per-session local pipes |
| SFTP | SftpClient.cs, SftpWindow.cs; bounded SFTP v3 over independent OpenSSH subsystem |
| Codex | CodexConnectionWindow.cs, CodexIntegration.cs, CodexProxy.cs, CodexSocksProxy.cs; native CLI, child-only proxy environment |
| SSH MCP | CodexSshAssociation.cs, CodexExecutionPreferences.cs; explicit tab binding, consent, pagination, command queue |
| Logs | SessionHistory.cs; bounded background writer, gzip and retention |

Keep win-x64 publishing and bundled ConPTY. Copying only the executable is insufficient. Reset inherited redirected standard handles before creating ConPTY children. Build and Publish both generate required MyTerm.Askpass.exe from the apphost.

ProxyCommand must contain an actual quoted helper path: OpenSSH does not expand Windows environment variables there. LocalCommand uses shell expansion and differs. Detailed jump aliases use private temporary configuration files, cleaned on disposal.

## Security and lifecycle

Never commit or package passwords, PATs, key contents or Codex authentication. Never put secrets in arguments or diagnostics. Password records are scoped to profile/account/route, with DPAPI CurrentUser and restricted ACLs. OTPs/passphrases are not reusable passwords. Preserve native host-key checking.

SSH MCP uses per-association random capabilities and same-user pipes. Execution supports per-command or session Always Allow with quotas/expiry; local file transfers always require separate approval. Startup history review is optional; explicit later history requests remain possible. See [Codex workflow](CODEX.en.md). Independent Windows OpenSSH channels do not reuse the terminal connection or cwd; one scheduler fences ordinary operations for each SSH target; only explicitly independent jobs in the same live background association can share up to three slots.

Preserve SFTP temporary staging, atomic replacement capability checks, protocol bounds, traversal protection and refusal to follow links recursively. Logs may contain sensitive terminal output despite encrypted credential storage.

## Validation and release

Run the published executable with `--self-test` for core/native checks and `--smoke-test` from an interactive desktop for native terminal/UI component checks. Reports are written beside the executable; use a disposable output directory. Optional administrative `--ssh-integration <WindowsUser>` uses temporary loopback sshd instances and ephemeral keys without changing the system SSH service. See [validation](VALIDATION.en.md).

Add English resources for new Chinese UI strings. Preserve user data, filenames and terminal output verbatim. `build/check-locales.ps1` validates the checked-in standalone translation dictionaries.

Publish only to the independent MyTermWindows repository. Portable packages must include Locales, Transfer, Docs, helpers, native DLLs and licenses. Package evidence separately, record SHA256 hashes and document the actual [validation scope](VALIDATION.en.md). Credentials/publication state never belong in source. The owner-specific GitHub uploader is intentionally excluded from source releases.

Windows jump paths use SshJumpProxy.cs via the askpass helper: quote native child arguments and directly inherit duplicated binary stdio handles. This avoids implicit OpenSSH ProxyJump splitting -F paths containing spaces. Create suspended, assign the kill-on-close job, then resume. Preserve original credential scopes and first-hop proxy behavior.

## Mandatory SSH jump acceptance

SSH multi-level jumping is required. Do not declare a feature fixed/completed from configuration parsing, a successful jump-host login, or a successful connection probe alone. Reproduce the reported failure, retain the failing regression, and verify the corrected published portable executable through the production path: SshAuthentication → trzsz stream filter → one ConPTY → ProxyCommand helper → ordered jump hosts → destination terminal.

Cover single, two and three jump hosts; both native alias routes and the saved detailed jump-host library; explicit per-hop identities and space-containing configuration/install paths. Check actual destination authentication, terminal output and interactive input/response, reconnect, cancellation and child-process cleanup. Preserve host-key checking and first-hop proxy routing. Test failures must be investigated and rerun after a concrete correction; never substitute a weaker check or report completion with the reported failure unresolved.

Use isolated loopback SSH servers and synthetic credentials first. Customer infrastructure may only be used for a specifically authorized test and must never become an automated regression fixture. Report exactly what was tested, the results, and remaining unverified behavior. Publish matching source, portable binaries and evidence, replace the local installation safely, and keep Chinese/English documentation in sync.
## Independent Windows development and version policy

MyTermWindows is a standalone Windows project. Its roadmap, configuration/data formats, releases and versions evolve independently. Do not inspect, synchronize or align another platform repository unless explicitly requested. All translations needed to build are checked into src/Locales; build/check-locales.ps1 reads only this repository and never imports another project.

Stable releases begin with 1.0.0. Use major.minor.patch, with minor and patch each in 0..12. After 1.0.12 use 1.1.0; after 1.12.12 use 2.0.0. The project rejects out-of-range minor/patch values during build. Do not infer this project's version from any other platform.

Local terminal defaults, Cygwin root and optional WSL distribution live in AppSettings. Preserve child-only Cygwin environment settings when duplicating a session. Use installed Cygwin for real rendered-shell regression when available. WSL argument/config tests are not proof of Linux-session support; record actual availability and do not automatically install distributions or change system defaults.
Theme regression covers real light/dark dialogs, jump editors, popups, lists, scrollbars, checkboxes and menu actions. Offscreen-rendering switches are confined to noninteractive component checks and disabled for actual UI and SSH desktop acceptance. Interactive terminal identity belongs in TerminalEnvironment; leave redirected probes alone. The public grant editor only renews/reset counts; revalidate authorization after pending approval. Legacy complete 15-minute/20-command defaults migrate to 60 minutes/300 commands once; customized limits and explicitly saved old-sized limits remain unchanged.

## Current native architecture

See [native terminal architecture and acceptance](NATIVE-TERMINAL.en.md). The old browser renderer and its dedicated build/benchmark paths have been removed. Keep SSH/Codex logic independent of renderer APIs.

UI acceptance checklist: [UI-REGRESSION.en.md](UI-REGRESSION.en.md). UI fixes must retain a failing state-specific regression before the fix.

## Interactive UI regression is required before release

UI changes require real mouse/keyboard or UI Automation actions through user entry points on a visible, unlocked Windows desktop, with assertions on actual outcomes. Correct screenshots do not establish correct display or interaction. Screenshots, offscreen rendering, pixel counts and direct internal handler calls cannot establish UI acceptance. Existing smoke/component checks do not replace this requirement.

Follow [UI regression and acceptance requirements](UI-REGRESSION.en.md): record actions and assertions for both languages/themes, all menu entry points and affected workflows. Run GUI checks serially, verify test-process ownership before input, and retain failures and unexecuted cases with reasons. Test the final extracted archive before installation/publication; never report untested items as passed.

[Backlog / 后续开发事项](BACKLOG.en.md)

## Release sequence

1. Run `build/check-native-boundary.ps1`, `build/check-docs.ps1` and `build/check-locales.ps1`; restore locked dependencies and publish to a clean disposable directory.
2. Run `build/validate-v2.1.0.ps1 -OutputDirectory <directory>` for core, native components and the UI Automation/keyboard walkthrough. Run again with `-Ssh` (add `-LinuxFixtureProfile <private-fixture.json>` only for an explicitly authorized Linux run) for live SSH integration, including the dedicated Linux fixture explicitly authorized for that run. The runner rejects stale/wrong-version binaries. GUI suites require a visible unlocked desktop and run serially.
3. Package with `build/package-v2.1.0.ps1 -PublishedDirectory <directory>`, extract to a path containing spaces and verify the file manifest. Validate the extracted executable and keep per-suite results, actual input mode, failures and coverage gaps.
4. Install the validated extracted folder with `build/install-local.ps1 -SourceDirectory <folder>`. Verify the fixed installation and shortcut, then publish matching source, portable archive, evidence and SHA256 checksums to the Windows repository.

`build.ps1 -Publish` is a development convenience that publishes and installs immediately; it does **not** run acceptance or authorize skipping the release sequence. The GitHub workflow builds and uploads artifacts; it does **not** perform real desktop acceptance or automatically establish a verified GitHub Release. Update versioned script paths when advancing the version.

Native build instructions and boundaries are maintained in [the native architecture guide](NATIVE-TERMINAL.en.md). The performance runner `--smoke-test --interactive-ui --uia-input --performance-test` measures the full application process tree, confirmed shell response (including 280 ms of input-driver waits), background-output responsiveness and child cleanup. It is not a first-paint or keystroke-to-photon benchmark.

## Transfer and manager regression

Every release affecting terminal input or SSH must run actual `trz` upload and `tsz` download via visible native terminals over direct and three-hop loopback routes. Operate real Windows file/destination pickers, verify full binary SHA256, cancel a picker, then execute a new shell command. A ConPTY-only transfer or configured default destination does not replace picker acceptance. Use a synthetic HOME and wait for the transfer to return to the prompt before typing again.

The four theme/language combinations must also select populated credentials/key rows, reveal/hide a synthetic credential, open the selected public key, move focus and refresh. Create/move/rename/dissolve groups through the sidebar and check persisted connection identity and credentials. Exercise all Codex footer actions at minimum size; synthetic launch callbacks cover button routing, while SSH/MCP integration separately covers actual execution. Real account login/model calls remain outside these fixtures.

## Native HWND and WPF input boundary

The WPF host can consume navigation before the child HWND receives it. NativeTerminalInput filters keyboard messages only for the focused terminal HWND. It retains Windows TranslateMessage and Microsoft's native key translation; do not construct replacement VT sequences. WPF mouse capture takes precedence for menus, dropdowns and drags. Root SC_KEYMENU handling prevents F10/bare Alt from entering an invisible Win32 menu loop while preserving Alt+Space and Alt+F4. Preserve WM_SYSCHAR: converting it into WM_CHAR duplicates Alt text.

Retain the failing real SSH Tab-completion regression. The raw receiver checks Tab/Shift+Tab, arrows, Home/End, Insert/Delete, PageUp/PageDown, Backspace/Escape/Enter, F1–F12, control/editing chords and Alt input for exact bytes and native focus, including absence of Win32 menu mode. Run local, direct SSH and three-hop routes. Also exercise WPF Tab navigation, popup Escape, explicit app shortcuts, tab changes, resize, minimize/restore, background output with WPF Unicode typing, and cancelling Alt+F4. Final existing split/broadcast, Cygwin, native search/color, transfer and child-cleanup suites remain mandatory. Actual IME candidate windows and a complete cross-monitor DPI/GPU matrix require their own environment; Unicode injection is not IME acceptance.

Microsoft's [message-loop interoperability documentation](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/sharing-message-loops-between-win32-and-wpf) describes the filter/preprocess boundary. Keep the public filter registration and root hooks scoped to the pane lifetime and remove both on disposal. Test foreground/background panes and WPF dialogs, rather than forcing terminal focus globally.

The GUI driver must release only its own injected Ctrl/Shift/Alt key-downs in a finally block after an abort. New key-downs/text always require foreground ownership. The out-of-process MyTerm.UiaProbe uses the public CUIAutomation COM API for actual visible text; the legacy managed GetVisibleRanges/GetText path crashed the client on this OS. This is a test-client boundary, not a screenshot substitute. Native SAFEARRAY text-range ownership also follows the upstream balanced COM-pointer pattern.

Native UIA SetFocus must perform the operation: the pinned provider originally returned S_OK without focusing. The bounded override dispatches to the HWND owner thread, validates the current provider identity and visible/enabled foreground owner, and reports the actual result. Native UIA actions in the driver assert GetFocus against the requested HWND after every focus operation. Message forwarding must use SendMessageW; ANSI thunking corrupts Chinese/emoji. The keyboard receiver retains its process handle and verifies exact sentinel bytes, real exit status and a subsequent executed shell response; a transient end-of-process console line alone is insufficient.

## Docked SFTP, group dragging and diagnostics

SFTP is a UserControl in its own right-hand grid column, never a reparented Window and never overlaid on the native HWND airspace. Cache panels by live SessionTab.Id, keep each immutable SSH route snapshot, and update visibility from the active split/tab. Always display title plus endpoint; a local/Codex tab must show a placeholder. Switching tabs preserves each connection. SFTP × disconnects/disposes all cached panels, confirming cancellation first if busy; SSH sessions continue. Disposing one linked SSH session cancels/disposes only its panel. Dialogs and pickers use Window.GetWindow(panel). Test same-profile sessions with different OSC 7 paths, actual listings, switching, confirmed close/reconnect and closing one session over three-hop loopback SSH.

Group moves use real OLE drag/drop from the connection row to a group header/member or the explicit ungroup target. Only this window's private data format and existing connection ID are accepted. Preserve IDs, route fields and credentials; save atomically through the existing store. In all four theme/language combinations, inject real pointer press/movement/release and verify the saved group after both directions. Release an injected mouse-down in finally after abort; never send text/new downs to an external foreground process. Keyboard-accessible group management remains available.

Help contains Diagnostics and About; documentation stays in the package without a menu launcher. Exit MyTerm belongs under Configuration and must not appear as an ambiguous Session exit. The toolbar exposes Codex execution grants independently of access configuration.

Diagnostics defaults off. Start a 15-minute in-memory 5,000-event ring, mark the issue time, stop and export through the actual Save dialog. A closed diagnostic window keeps recording; exiting clears it. Use only typed metadata: app/OS/runtime/native capability, anonymous session ID/kind, dimensions/focus/scroll state, byte counts and MCP request/reply/error events. Never collect commands, terminal text, tokens, hostnames, paths, exceptions, user files or configuration. Export only diagnostic.json and both language summaries. No automatic upload or automatic failure attribution. Test stop/expiry/overflow/clear and real GUI export; execute a synthetic private sentinel, then verify it and the user path are absent from the archive. An empty trace or a healthy sample is not proof an intermittent issue is fixed.

## Native file drop acceptance

Register an OLE IDropTarget on each actual SSH terminal HWND with OleInitialize/RegisterDragDrop; revoke it before destroying the pane and balance the OLE initialization. WPF routed Drop does not cross native HWND airspace. Accept CF_HDROP/HGLOBAL only, bound file counts/path sizes, free STGMEDIUM, and return Copy so sources cannot be deleted. Post upload initiation after the OLE callback and share validation/confirmation with context uploads. Keep local/Codex panes out of this path. Suppress keyboard writes during the helper’s drag-detection interval; do not broadcast upload paths.

Use a separate controlled WPF process as the file source, locate its explicitly published HWND and verify process ownership. Perform real pointer press/movement/release into the visible native terminal; do not call Drop/upload handlers directly. Keep the synthetic source over the owned workspace to avoid unrelated foreground windows. An OLE return may follow a confirmation dialog: answer the visible dialog before waiting for the source’s Copy result. Exercise cancelled drops in both languages/themes and verify fresh shell I/O. Transfer a file plus nested Unicode folder over direct and three-hop routes, compare complete binary SHA256, and verify the source remains. The final portable evidence/install gate requires the three-hop drop/hash completion marker. Non-file virtual attachments and network paths are unsupported.

API contracts: [RegisterDragDrop](https://learn.microsoft.com/en-us/windows/win32/api/ole2/nf-ole2-registerdragdrop) and [IDropTarget](https://learn.microsoft.com/en-us/windows/win32/api/oleidl/nn-oleidl-idroptarget).

## SFTP directory-navigation state regression

Reproduce with actual nested/Up/Backspace, path Go/Enter, empty directory, invalid path and F5 navigation over isolated three-hop SSH in all four theme/language combinations. SftpClient.RequestDelayForCheck inserts a bounded delay around real requests only in the explicit isolated SSH integration process; it does not replace server responses or apply to normal sessions. Keep old rows until the replacement is complete and let actual row selection operate while waiting. Normalize trailing path separators in assertions; Windows SFTP can return equivalent directory spellings. After a directory commit, wait for the requested row container to be visible and laid out before clicking it; receiving ItemsSource is earlier than WPF container generation. Before UIA Go, wait for the full injected keyboard text to reach the WPF edit control; an Invoke action can overtake queued character input.

The baseline is retained in sftp-navigation-before-v1.2.5.txt: navigation disabled the list and the actual ListBoxChrome reported a #FFF4F4F4 BackgroundOverlay. The system Chrome draws this disabled overlay independently of the themed Background. SFTP therefore uses a dedicated Border/ScrollViewer template and does not disable the whole listing just for a request. Keep GridView headers, horizontal scrolling, theme resources and disconnected semantics. Supplementary template/property inspection diagnoses the cause; acceptance still requires visible real UIA/mouse/keyboard navigation and actual server/listing results. Screenshots, pixel counts and Background checks alone are insufficient. Require all four completion markers in the final navigation report and retain the baseline with published evidence.


## Session actions, inline hops and SFTP operations

Keep the native workbench compact: session tree, central terminal and right SFTP dock, consistent small controls, theme resources for active/inactive rows and popups. The interface palette is independent of terminal presets; toolbar visibility remains a saved preference.

Use the tab context menu for retained output and session configuration. History must read the clicked tab's active pane and show only its saved log IDs, including earlier log rotations/reconnects; it must not enable logging. A saved SSH edit affects new connections/reconnect, while an existing connection and its SFTP route remain unchanged until reconnect. Reconnect reads the latest saved profile and disposes its old SFTP panel.

The connection editor builds a detailed chain directly, with optional library selection. Copied hop metadata is authoritative for that route; later library edits must not silently replace it. Stage per-hop passwords in memory, use them for an unsaved probe, and persist only after the outer connection is saved. Cancel writes no credentials. Advanced alias routes and detailed chains are alternatives.

File operations belong in the SFTP context menu with a More actions entry for discovery. Delete requires an explicit permanent recursive warning and supports cancellation/partial-failure reporting. Preflight LSTAT and canonical directory checks refuse roots and detected changes, cap depth/items and do not traverse symlinks. A Windows directory link may require RMDIR after REMOVE fails; LSTAT must still identify a link before this fallback. SFTP v3 does not offer atomic no-follow operations against hostile concurrent path replacement; do not claim it does. Already-deleted contents cannot be restored by cancel. Close × disconnects every cached SFTP subsystem, confirming busy cancellation; switching tabs alone preserves connections.

Mandatory cases: in both languages/themes, build three levels by visible editor input, edit/reorder/remove and cancel the parent, then connect the resulting three-hop route through the actual terminal. Open history/configuration from a different tab's context, check scoped output and unchanged running sessions. Right-click real SFTP rows, decline then confirm nested Unicode deletion, stop after an acknowledged deletion and retry. Protocol tests must verify root refusal, pre-cancellation, a symlink outside the selected tree and preserved target contents. Exercise busy close No/Yes, reopen disconnected and explicitly reconnect; preserve other SSH panes. Use actual UIA scrolling/selection or real pointer input, never direct handlers. Record all four completion markers in session-access-result.txt and sftp-delete-result.txt before packaging/install.


## Multi-tab resource checks

Terminal output wakes a bounded 16 ms batch only while data is queued; idle panes stop their output timers. Byte/character conversion reuses shared pooled buffers, cleared on return. Disk logging owns a separate copy. One 120 ms maintenance timer services visible keyword viewports instead of polling every hidden pane; native history budgets rebalance as panes attach/detach. Unchanged terminal themes are not reapplied for unrelated preferences. Blocking anonymous-pipe reads and process waits use dedicated long-running tasks rather than occupying the shared pool needed by input/UI continuations. Closing a pane explicitly disposes its native HwndHost on the UI thread after input hooks, extensions and process ownership are released. Do not use working-set trimming or forced GC to manufacture lower figures.

Compare the same visible-window workload at 1/5/10/20 tabs: parent and entire process-tree private bytes/working set, 3 s idle CPU (one-core percent), managed allocation, actual echoed input, foreground response during background output, close 19 tabs and check that exactly one original native terminal HWND remains. Close the app and require zero surviving owned child processes. CPU samples are short and quantized; managed allocation is not resident memory, and a shared history estimate is not a process memory cap. Retain performance-before-v1.2.6.json with the accepted performance-result.json. This portable release targets Windows x64 and does not package an unused ARM64 console host; do not claim ARM64-emulation acceptance. Full .NET/WPF runtime dependencies remain included for standalone use.


Cross-process drag acceptance must acknowledge a real pointer selection in the source process before dragging. Send the absolute move and button-down in the same SendInput batch, since a separate positioning packet can be superseded on RDP desktops. Require the source window to own the hit point, preserve process-ownership guards, and still verify actual OLE Copy, confirmation and destination hashes. Missing mouse-down is a failed driver run, never a passed upload or permission to call Drop directly.


Native Find must complete the newly visible bar layout before focusing its query box. Regression must wait for actual HWND focus to leave the terminal and for the complete Unicode query to arrive in the edit field before Enter. Continue through native wrapped Find/Copy and return to an actual shell command; never accept query text accidentally sent to the shell.

### Mouse and tmux acceptance

Native API 2 owns the complete right-click gesture; upstream DOWN and application UP must never both paste. Clipboard reads preserve native selection. Mouse/selection/scroll/bell choices apply immediately through real UI changes. Run `build/prepare-tmux-fixture.ps1` for pinned test-only tmux 3.7b (Cygwin labels it a test package), libevent and ncurses; these are not shipped with MyTerm. Cygwin script/zstd and Python are prerequisites. The fixture uses a raw PTY byte bridge, isolated HOME/socket/config and a test-only U+D83D=2 width override for Cygwin’s UTF-16 emoji conversion; it never modifies user tmux settings or proves all Cygwin Unicode combinations.

Run separate serial `--mouse-ui-test` and `--tmux-ui-test` suites with the interactive smoke flags on the final extracted package. Mouse acceptance covers four theme/language states, physical selection, repeated right-click, exact bracketed Unicode bytes, both selection modes, disabled auto-copy/middle, disabled legacy mouse zoom, keyboard scaling, menus/Enter, Standard/Fast/Pages and application mouse/Shift selection. tmux acceptance must assert actual mode/scroll/cursor changes and independently known copied records after consecutive page up twice, page down and line navigation, then real shell input. An unchanged screen, screenshot or property alone cannot pass. Preserve the duplicate-paste baseline.

Selection operates on Microsoft’s existing cell buffer and selection APIs. Full-screen recovery only joins a full-width unbroken non-whitespace continuation with matching attributes, limiting selection to the pane’s physical row at visible borders; it is not a separate renderer or VT parser. Same-style borderless panes and full-width hard line breaks remain ambiguous. Special Unicode whitespace, sound-device bell output, touchpad hardware and full IME/DPI/GPU/multi-monitor coverage require separate acceptance.

### tmux history integrity and a single ConPTY

The maintained remote path is Microsoft native control → upstream trzsz stream filter → one private Microsoft ConPTY → Windows OpenSSH. The project-built `Transfer/MyTerm.Trzsz.exe` uses the public trzsz-go 1.2.1 filter APIs through current-user-only pipes and does not start a PTY. Build it with `build/build-transfer-bridge.ps1`; pinned Go metadata, go.mod/go.sum, source and binary hashes accompany the build. Do not restore the trzsz CLI's nested legacy system-ConPTY path: it lost alternate-screen transitions on the reproduced Windows Server 2022 route and contaminated ordinary history. The filter handles file transfers, not VT rendering; Microsoft's control remains the only parser/layout engine.

Windows font scaling uses Ctrl+plus, Ctrl+minus and Ctrl+0. Wheels, including precision Ctrl-held wheel events, scroll. The previous mouse-zoom setting is preserved but disabled with an explanation. Native focus reports and terminal capability replies must never trigger ScrollOnInput; reserve that policy for actual user typing/paste. UIA's bottom-right alternate-buffer character must remain accessible through exclusive range endpoints.

Run the serial local and production-filter tmux matrix on the final extracted package. Compare **every visible physical row** through an external COM UIA client against independently captured tmux viewport rows, before and after selection. tmux `capture-pane -M` accesses the backing grid, not the scrolled copy viewport: combine actual `scroll_position`, pane height and explicit start/end offsets. On tmux 3.2a, which lacks `-M`, use its frozen, unchanged base grid with those same offsets; no pane output or resize is allowed during that copy-mode comparison. First require a legitimate tmux status clock to render; then disable its status overlay before navigation. Use the fixture binding `bind-key [ copy-mode -H` hiding its copy-position header; never discard unexpected text from the comparison. Check independent mixed-width logical records in the clipboard and confirm scroll/cursor positions remain unchanged by selection. Exercise consecutive and rapid PageUp/PageDown, arrows, mouse on/off, ±120 and ±30 wheel events with Ctrl held, focus loss/return, real Ctrl+B d, exact predeclared normal shell history, selection without snapping to bottom, reattach and split-pane selection. Do not emit timestamps, readiness probes or refresh commands while navigating history. A constant screen or successful clipboard subset cannot pass.

Loopback SSH and three-hop gates must use Windows' built-in sshd. Cygwin is only a local tmux fixture. For Linux tmux, use an isolated Linux fixture or a dedicated node explicitly authorized for that run; use a private external fixture specification, ephemeral public key and isolated tmux socket/home. Never publish its endpoint, credentials or raw diagnostics. The one-time provisioning runner accepts password input only in a visible authentication window; passwords never enter scripts/arguments/environment/evidence. Remove the tagged temporary authorized key after acceptance. Physical touchpad hardware, remote OS/tmux versions and DPI/GPU combinations outside the actual run remain untested and must be reported separately.

Respect tmux escape-time when canceling copy mode: send one real Escape, wait, read actual pane_in_mode, and only send another if still needed. Consecutive Escape events may form a Meta key on older tmux; do not blindly emit two before Ctrl+B. Require Ctrl+B d to detach directly from copy mode.

Transfer cancellation must also use actual Ctrl+C after a synthetic upload has written a nonempty partial destination. Require shell recovery and an incomplete preserved file over direct and three-hop Windows sshd routes. The filter sees Win32 input records before ConPTY decodes them; do not add a VT/key parser or another console to translate those records. Send an explicit cancel message on the current-user-only metadata pipe and invoke upstream StopTransferringFiles(false). Keep ordinary native key encoding and configured copy shortcuts intact. Retain trzsz-interrupt-before-v1.2.8.txt. Remove the exact tagged temporary Linux authorized key with build/cleanup-linux-fixture.ps1 after this run; its specification and key stay outside source/evidence.

Viewport oracle queries use one separate, bounded, non-PTY SSH connection with explicitly redirected input, through the same authorized direct/jump route. Frame markers stay exclusively on that oracle pipe and must never reach the displayed terminal. Do not spawn a fresh multi-hop login for every row/state query or inherit a GUI process's null standard input. User input, transfer cancellation and viewport assertions still exercise the actual native terminal; no query retry can substitute for a failed operation.

## Bundled OpenSSH client

Run `build/prepare-openssh-client.ps1` before direct dotnet builds. `build/openssh-client.json` pins the official archive and individual SHA256 values; client-only output is under tools and copied to `OpenSSH` in build/publish/package/install. Keep libcrypto, PKCS#11/security-key helpers and upstream LICENSE/NOTICE. The official Windows ZIP is labeled 10.4.0.0p1-Preview; preserve that designation in provenance rather than calling the dependency stable. Microsoft-signed executables are redistributed unchanged. Do not run its service installers or ship sshd/agent services. `build/verify-openssh-client.ps1` gates accepted/extracted/installed packages.

All production client consumers resolve absolute paths through SshTools, including jump helpers, SFTP, forwarding and Codex SSH association. No system/PATH fallback is maintained. TerminalEnvironment prepends bundled OpenSSH/Transfer directories only in terminal child environments; core acceptance launches a real cmd shell with no system OpenSSH in PATH and requires command-by-name SSH/SFTP/SCP output, preserving the parent PATH. SFTP's UI uses its existing bounded protocol implementation over bundled ssh; sftp/scp CLIs are also included. Default configuration stays in the user .ssh directory, per-profile -F overrides and private temporary jump configuration remain; no user data is copied into OpenSSH. Do not modify global PATH, .ssh/config, known_hosts or the Windows ssh service during installation. A system ssh-agent is optional for agent-based identities; direct key/password login needs no agent service.

Core checks hash every component and launch SSH/SFTP/SCP with an isolated PATH. Final acceptance additionally exercises bundled clients through real isolated Windows sshd direct/multihop terminals, forwarding, SFTP operations/resume, trzsz and drag/drop, plus serial local/production-filter tmux regressions. The test machine still has the OS SSH component for its daemon: report that clean-machine behavior is checked by absolute-path resolution, dependency closure and child PATH isolation, not by claiming an uninstalled-OS VM test. Never remove/rename OS files for this check. Dedicated Linux acceptance is optional and requires fresh explicit authorization; no prior real host may be reused.

## Codex 2 acceptance

Run focused `--ssh-integration --ssh-codex2-test <WindowsUser>` and `--ssh-integration --ssh-codex2-ui-test <WindowsUser>` before the full final-package matrix. Both use isolated Windows built-in sshd routes; no saved profiles or real Codex account. The metadata/login CLI fixture must never request model turns. Require exact real SSH output pages, rejected skipped offsets, retained-page gating and independent recovery after timeout/truncation, shared-target queue with independent grants, renewal cancellation, remaining-expiry bounds, explicit file approvals, recursive Unicode/binary hashes and retry behavior. The visible UI runner must complete Dark/Chinese, Dark/English, Light/Chinese and Light/English via actual menu, login terminal, conversation creation/rename/resume, inline Once/Always/Reject, mode switch, details, cancellation, settings and transfer approval. Include codex2-ui-result.txt in final evidence. No direct handler/property-only GUI acceptance.

Publish new source/assets without deleting previous GitHub releases or tags. Only a new explicit user deletion request authorizes cleanup.

## Closing tabs without exposing the welcome surface

Use `--smoke-test --interactive-ui --uia-input --tab-close-ui-test` before the final matrix. Closing a selected tab must show/layout the surviving native HWND before destroying the old HWND. Show target panes before hiding others; background closes must not rebuild or hide the active viewport. Expand surviving split panes before disposing the removed child. The old close order was reproduced through actual UI input (old HWND destruction preceded survivor SHOW); retain build/tab-close-before-v2.0.0.txt. The four-state runner observes real Windows SHOW/HIDE/DESTROY ordering, actual header/keyboard closes, preserved native HWND, independently produced visible terminal corpus and subsequent keyboard input. No screenshots or Background-only assertions. Keep tab-close-result.txt in final evidence.

Physical button tests wait for acknowledgement of the same mouse-down within a bounded interval before releasing; do not issue retry clicks or claim success from SendInput alone. Keep foreground/physical-position guards and assert the actual refreshed ItemsSource, not an unchanged nonempty list.

Runtime localization must be synchronous for loaded captions and labels. Observe relevant dependency properties, preserve bindings/user exclusions and detach descriptors on Unloaded. Do not restore a periodic full-window translation pass: a reveal/hide caption changed from Chinese to longer English during a real press and shifted Refresh outside the pointer. Retain build/runtime-localization-before-v2.0.0.txt and the original physical manager refresh with actual ItemsSource change. Input provenance records coordinates/source only; key traces omit actual key names. Codex configuration health/registration/login controls must also run in all four theme/language states and await a new health timestamp, not a stale success.

## Documentation maintenance and deferred work

The [status/backlog](BACKLOG.en.md) separates implemented behavior, deferred improvements and untested environments. Deferred features have no schedule under the user's current instruction; reassess them on a concrete problem or explicit request. This does not remove regression gates or permit a known defect in supported behavior to be called complete.

For documentation-only corrections, update both languages in place, run build/check-docs.ps1 and check synchronized file hashes. Update installed and portable documentation, and distribute a separately identified documentation update when preserving an already accepted release archive. Keep historical program/validation archives byte-for-byte unchanged, without claiming a new GUI run or silently changing published checksums. No application version bump or functional work is implied by a prose correction.

Default release retention is unchanged. A user's fresh request to delete old releases authorizes that cleanup only; tags require their own explicit scope. Future publishing must not automatically delete releases/tags.

Automatic terminal focus: new local/SSH/Codex panes, split creation, reconnect, tab switching/close and menu/settings/SFTP returns must accept actual keyboard input without a preparatory terminal click or UIA SetFocus on the terminal. Retain build/focus-before-v2.0.2.txt and focus-result.txt. Exercise all four themes/languages, same-input-batch Ctrl+T followed by text, rapid create/previous-tab/text, and background-tab close. Require independent shell output in the intended pane, not input echo. Initialize a real native terminal while a visible WPF editor is being typed into and verify continued exact editor input without focus theft. Selected-pane/readiness/owner/editor guards are rechecked on the queued request; explicit/ready requests use Loaded priority after layout, passive activation restoration waits for WPF focus restoration. No periodic forced-focus timer. Cancel queued work and detach owner events on disposal.

## Local terminal profiles and ended sessions

LocalTerminalOptions/LocalTerminalProfiles keep the executable, exact custom argument text and working directory separately for all five local shell types. Legacy LocalDirectory is a compatibility fallback only until structured profiles are saved. WSL's LinuxDirectory is independent of the Windows process cwd; custom arguments fully replace generated options. Preserve RawArguments when duplicating, splitting and reopening a pane. SSH/Codex do not acquire this local-shell override. Test launch uses an unsaved snapshot in an owned native terminal dialog and writes no settings or application history.

Run `--smoke-test --interactive-ui --uia-input --local-terminal-ui-test` for the actual per-profile editor, native test window, Save/reopen/Cancel and local EOF/R/split behavior. `--session-exit-ui-test` is a focused variant. The real default-shell/profile workflow is exercised in all four theme/language states. The test process temporarily selects an English keyboard layout for repeatable command entry and restores its original layout; this is not IME candidate-window acceptance. Cygwin EOF fixtures use an isolated HOME and bypass user startup/logout scripts, because a shell's logout script can independently clear its screen. Keep failure logs in private development output; do not package arbitrary screen/input captures.

An ended session retains output by default. A new Ctrl+D closes only that ended pane (the last pane closes the tab); a held first key must not close it via repeat events. Running Ctrl+D remains native shell input. R/r reconnects/reopens only the active eligible ended pane, including ordinary button focus; editors, menus, SFTP, modal windows and inactive panes are protected. Prevent concurrent reconnect attempts before awaiting authentication and recheck pane identity after it completes. The tab context menu and status bar provide explicit actions. Existing explicit automatic-close preferences are preserved.

The loopback SSH suite additionally runs real Ctrl+D and rapid R input against Windows built-in sshd with isolated Cygwin Bash, directly and through three jump gates; use `--ssh-integration --ssh-exit-ui-test <WindowsUser>` for the focused case. This is not a Cygwin SSH daemon and never uses saved user profiles. A mouse-originated launch must retain its pending focus intent until the real left-button release, without polling or stealing focus from editors; unsubscribe that one-shot message handler on disposal.

Developer `dotnet build` output can require the repository-local .NET 10 runtime. Use the self-contained publish/extracted package for acceptance instead of silently waiting on an unavailable framework-runtime dialog.

## Preferred drag selection acceptance

The setting defaults to false for missing/legacy settings and persists independently of selection and copying. Keep Microsoft selection and VT encoding. Native API 3 is required; disable the option with a bilingual explanation while retaining the saved value when unavailable.

Use actual mouse input and an independent raw receiver for protocols 1000/1002/1003 in normal/alternate buffers and both themes/languages. Require exact forward/reverse selection and clipboard, no remote press/drag/release during local selection, one paired click after small jitter, unchanged wheel reports, Shift and copy-off behavior. Cancel pending and active gestures on buffer changes or focus/capture loss; never copy a stale range. Focused flags --mouse-ui-test --preferred-drag-ui-test require the usual isolated interactive smoke/UIA flags. Final mouse acceptance must include all four PASS preferred drag walkthrough complete state markers.

Real tmux acceptance must drag without Shift after actual PageUp/PageDown navigation, compare every visible physical row against the independent viewport and preserve scroll position/copy cursor. Keep default-off, Shift, clipboard, ordinary-history and detach/reattach coverage. No screenshots or direct event-handler calls establish acceptance.

### Synthetic text and fixture readiness

A regression captured complete native input for an SSH fixture path, while the Windows shell received one fewer repeated character. Synthetic VK_PACKET text with no scan code produced key-down records without a corresponding release. The native console queue can coalesce equal key-down records. Complete these synthetic character events through Microsoft's native key encoder in Win32 input mode; preserve ordinary physical-key handling and VT mode. Do not replace this with a delay, command retry or a custom VT encoder.

Run --ssh-integration --ssh-keyboard-test with the isolated Windows user, repeatedly covering direct/three-hop launch, exact repeated-letter/digit/Unicode echo, Tab, raw receiver bytes and reconnect output. The test-only failure snapshot records native input, rendered text and focus, and must stay out of public evidence when it contains private machine diagnostics. Record only a synthetic summary publicly.

File-drag fixtures must publish the HWND/result/error file by writing and closing a unique temporary file before an atomic rename. File existence during WriteAllText is not a completed readiness/result signal. Continue asserting real cross-process OLE drag effects and transferred file hashes.

## SSH password and Codex recovery acceptance (2.0.6)

Use isolated Windows built-in sshd and generated in-memory credentials. Cross-account password tests use an owned demand-only SYSTEM Task Scheduler task, bounded to fifteen minutes; verify daemon exit, task deletion and disposable account/profile cleanup. No password may enter arguments, environment variables, scripts or evidence. Real visible UI must cover both languages/themes: rejected key with one same-tab password fallback over direct/three-hop routes, cancelled password correction retaining its record, successful remembered rotation updating one entry and subsequent automatic reuse. Only OpenSSH’s private client diagnostic stream may trigger fallback; remote output is never evidence for it.

Codex acceptance covers legacy 1/60/3600-second settings, offline default editing, per-launch overrides and local-launch isolation, soft reminder with real nonzero exit, per-command shorter limits, retained pagination before independent recovery, explicit user-stop/resume, independent transfer deadlines and grant expiry. Incomplete results must remain incomplete; do not claim remote process termination. Run visible GUI cases serially.

## Codex 2.1 background acceptance

Use synthetic CLI fixtures plus real isolated Windows sshd for production command/transfer tests. Run --ssh-integration --ssh-codex2-test <WindowsUser> for private background delivery, lost acknowledgement recovery, renewal, questions, independent jobs, receipt recovery after the last allowance, exact discard metadata and exit-code classification. POSIX log wrappers are executed by local Cygwin Bash against an independent stdout/stderr corpus; Cygwin does not replace Windows sshd.

Run the actual installed compatible Codex CLI with --self-test --codex-background-real-check, an empty isolated CODEX_HOME and synthetic conversation. The check requests only metadata and mcpServer/tool/call(list_sessions), never turn/start or a model request. It must prove real MCP association continuity across renewal. Waiting for metadata writers to exit is mandatory before a different App Server resumes the thread. This check does not establish real model completion/notification behavior.

Visible --codex-agent-ui-test and --codex-jobs-uia-test focused checks cover new controls through actual UI Automation. They do not replace the retained physical footer, drag/drop, mouse and tmux matrix. Final package/install gates require all four Agent/job state markers plus real background metadata and live protocol results. Keep GUI cases serial and preserve failed input provenance privately, outside release evidence.

Delay completion acknowledgements while independent real SSH jobs finish. The last delivered result must allow independent continuation after preceding output receipts are acknowledged. Completion delivery is serialized per association through acknowledgement and cursor commit; command execution remains concurrent. A socket write alone cannot advance delivery state. Keep the reproduced failing race and the focused --ssh-background-test case.
