# UI regression and acceptance requirements

[简体中文](UI-REGRESSION.zh-CN.md)

## Real interaction is mandatory

Validate UI changes using the final release package on a logged-in, unlocked Windows desktop. Operate visible windows with mouse, keyboard or Windows UI Automation, following user entry points through to actual results. Calling internal event handlers, setting control properties or merely constructing windows does not replace an interactive walkthrough.

**Screenshots cannot establish UI acceptance.** A capture may look correct while the real window still has rendering, focus, popup or interaction defects. Offscreen rendering, pixel counts and Background property assertions are diagnostic aids only; they must not establish completion. Captures produced by older scripts are not acceptance evidence either.

## Required workflow for each UI change

1. Launch an isolated instance from the final portable package. Record version, executable path, build provenance and desktop availability. Reject stale binaries. A locked or noninteractive desktop is a blocker, never a pass.
2. Reproduce the reported steps and retain the steps and failing result. Repeat the same interaction after fixing it. Include cancel, close, focus loss, disabled commands and reopening.
3. Actually navigate Configuration, Session, Edit, View and Help, open their feature windows and complete applicable actions. Visit settings categories, modify, save, reopen and verify; also test cancel and immediate-effect preferences.
4. Exercise Chinese/English and light/dark themes. For tab defects, include selecting a tab, right-clicking, moving highlight, losing focus, dismissing with Esc/click, switching tabs and reopening. Check gutters, separators, disabled text, restored focus and terminal input.
5. Assert actual effects: selected session, dialog outcomes, persisted preferences, real shell input/output, search matches and surviving sessions. Before external input, verify that the foreground window belongs to the test process.
6. Run GUI cases serially to avoid competing for focus. Use isolated settings, synthetic credentials and loopback SSH services. Never use customer hosts or the user's clipboard as fixtures.
7. Retain per-step actions, assertions, pass/fail/not-run outcomes and failure reasons. Rerun failures and affected workflows after corrections. Test the final extracted archive before local installation and publication.

## Required coverage inventory

| Area | Interactions to exercise |
| --- | --- |
| Workspace | Launch, local shells, tab switching/rename/close, sidebar/toolbar/status bar, fullscreen and focus restoration |
| Menus/dialogs | All five menus; settings, keys, credentials, jumps, permission repair, Codex configuration/grants, About and diagnostics; OK/Done/Cancel/Esc/caption close |
| Theme/language | Chinese/English × light/dark; menus, context gutters, separators, highlighted/disabled items, dropdowns, lists, scrollbars and confirmations; existing windows after changes |
| Settings | Categories, immediate effects, save/reopen, cancel and ordinary saves preserving Codex configuration |
| Terminal | Actual local shell input/output, copy/paste, find, zoom and input after tab switches; report actual Cygwin/WSL availability |
| SSH/SFTP/Codex | Open through real entry points; verify connections, multi-hop routes, transfers/resume, forwarding and grant updates/revocation using isolated services |

This table defines required coverage; it does not claim that every item already passes. Existing `--smoke-test`, `--self-test` and `--ssh-integration <WindowsUser>` remain component/integration checks. They alone do not establish an interactive UI pass. Explicitly list actions requiring manual verification rather than omitting them or counting them as passed.

## Reporting boundaries

List what actually ran and what did not. Never turn “window opens” or “capture looks fine” into “complete UI regression passed.” Native file pickers, IME candidate windows and different DPI/GPU/remote-desktop states may only be called verified after they are exercised.

The macOS test organization informed this workflow: serial GUI checks, actual build verification, real window actions with state assertions, and retained failure reports. Only testing methods are borrowed; Windows implementation and releases remain independent.

## Repeatable desktop runner

Run `MyTerm.Windows.exe --smoke-test --interactive-ui --uia-input` from a disposable extracted release directory. The application shows real windows, uses Windows UI Automation user-action patterns and sends actual keyboard input. It uses isolated settings/profiles, checks the foreground process, and does not enable offscreen-rendering switches. `interactive-ui-result.txt` records build identity, input mode, actual steps, failures and not-run scope. A successful exit without the final completion marker is not a pass.

The optional mode without `--uia-input` uses physical SendInput mouse/keyboard injection. Pointer cases use atomic move/button batches and process ownership guards in this RDP environment; do not count failed pointer runs as UIA success or infer physical coverage from an unrelated UIA action. Record the selected input method and remaining manual checks explicitly. These are real-window acceptance runs; component template checks are reported separately.

## Transfer and manager regression

Every release affecting terminal input or SSH must run actual `trz` upload and `tsz` download via visible native terminals over direct and three-hop loopback routes. Operate real Windows file/destination pickers, verify full binary SHA256, cancel a picker, then execute a new shell command. A ConPTY-only transfer or configured default destination does not replace picker acceptance. Use a synthetic HOME and wait for the transfer to return to the prompt before typing again.

The four theme/language combinations must also select populated credentials/key rows, reveal/hide a synthetic credential, open the selected public key, move focus and refresh. Create/move/rename/dissolve groups through the sidebar and check persisted connection identity and credentials. Exercise all Codex footer actions at minimum size; synthetic launch callbacks cover button routing, while SSH/MCP integration separately covers actual execution. Real account login/model calls remain outside these fixtures.

## Native HWND and WPF input boundary

The WPF host can consume navigation before the child HWND receives it. NativeTerminalInput filters keyboard messages only for the focused terminal HWND. It retains Windows TranslateMessage and Microsoft's native key translation; do not construct replacement VT sequences. WPF mouse capture takes precedence for menus, dropdowns and drags. Root SC_KEYMENU handling prevents F10/bare Alt from entering an invisible Win32 menu loop while preserving Alt+Space and Alt+F4. Preserve WM_SYSCHAR: converting it into WM_CHAR duplicates Alt text.

Retain the failing real SSH Tab-completion regression. The raw receiver checks Tab/Shift+Tab, arrows, Home/End, Insert/Delete, PageUp/PageDown, Backspace/Escape/Enter, F1–F12, control/editing chords and Alt input for exact bytes and native focus, including absence of Win32 menu mode. Run local, direct SSH and three-hop routes. Also exercise WPF Tab navigation, popup Escape, explicit app shortcuts, tab changes, resize, minimize/restore, background output with WPF Unicode typing, and cancelling Alt+F4. Final existing split/broadcast, Cygwin, native search/color, transfer and child-cleanup suites remain mandatory. Actual IME candidate windows and a complete cross-monitor DPI/GPU matrix require their own environment; Unicode injection is not IME acceptance.

Microsoft's [message-loop interoperability documentation](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/sharing-message-loops-between-win32-and-wpf) describes the filter/preprocess boundary. Keep the public filter registration and root hooks scoped to the pane lifetime and remove both on disposal. Test foreground/background panes and WPF dialogs, rather than forcing terminal focus globally.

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
