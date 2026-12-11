# Windows native release validation

[简体中文](VALIDATION.zh-CN.md) · [Interactive UI requirements](UI-REGRESSION.en.md)

The maintained architecture uses Microsoft's native terminal control and ConPTY. Windows x64 is required; the portable package contains .NET, native dependencies and the OpenSSH client. No separate SSH client installation is needed. Codex CLI, Cygwin and WSL distributions are optional separate installations.

| Suite | Purpose and limits |
| --- | --- |
| `--self-test` | Core configuration, native dependencies, authentication, proxy and protocol components |
| `--smoke-test` | Isolated native terminal/WPF component checks; cannot replace real UI interactions |
| `--smoke-test --interactive-ui --uia-input` | Uses Windows UI Automation actions and actual keyboard input on an unlocked desktop through menus, settings categories, themes/languages, tab context/rename, feature windows, terminal input, search and toolbar; writes per-step `interactive-ui-result.txt`, returns nonzero on failure; screenshots are not acceptance criteria |
| `--ssh-integration <WindowsUser>` | Isolated loopback services; production authentication/trzsz/ConPTY/jump helper, multi-hop routes, first-hop proxies, cancel/reconnect, SFTP/resume, forwarding and Codex MCP grants/quotas |

Test the final ZIP extracted to a path containing spaces. Run GUI suites serially. Interactive acceptance requires a usable desktop; do not substitute offscreen rendering. Keep test data separate and never connect to customer hosts.

Terminal assertions must match independent output lines produced by actual commands, not input echo. SSH acceptance requires one/two/three hops, aliases and the detailed jump library, per-hop identities and space-containing paths. See the [developer guide](DEVELOPMENT.en.md).

Validation archives retain text results and actual executed scope. Only explicit successful results establish a pass. Report boundaries for OS file pickers, IME candidate windows, DPI/GPU combinations, real-user Codex sign-in and WSL distributions absent from the test machine. Historical captures or previous-version results do not replace current regression.

The interactive suite also exercises tab overflow/reorder, splits and selective broadcast, native keyword/ANSI precedence, Unicode cross-wrap Find/Copy, history eviction, alternate-screen opt-in and deferred history changes, and installed Cygwin using a synthetic HOME. Screenshots and pixel-count capture code have been removed. The separate `--performance-test` option (with all interactive smoke flags) writes full-process-tree memory, confirmed shell response and child-cleanup results. Ctrl+comma did not reach this test desktop; Ctrl+Shift+P is the verified Settings shortcut. Physical mouse selection/right-click/wheel cases are covered by the separate mouse suite; IME, physical touchpad and full DPI/GPU coverage remain gaps.

The mandatory seven-suite runner additionally uses `--mouse-ui-test` and `--tmux-ui-test` with all interactive smoke flags. Prepare the isolated test tools with `build/prepare-tmux-fixture.ps1`. Their own reports retain exact clipboard/receiver assertions, all four mouse theme/language states and real tmux scroll/cursor changes plus bordered-pane Shift selection. These suites run serially; do not run core/fixture suites concurrently in the same application directory.

The tmux suite now runs both local and production stream-filter paths serially and requires `PASS local and production-filter tmux matrix complete`. When a dedicated Linux node is explicitly authorized for this run, use `--linux-tmux-profile <private-fixture.json>` and its temporary key; the three loopback jump gates still use Windows built-in sshd. Never reuse old real-host authorization or commit the external specification/raw diagnostics. Linux-specific acceptance claims require both direct and three-hop full-row reports; without fresh authorization, report that environment as untested.

## Recorded baseline

The 2.0.3 WSL startup fix was reproduced and validated on Windows 10 19045 with WSL 3.0.1 and Ubuntu 24.04 under WSL2. The extracted portable executable passed `--smoke-test --interactive-ui --uia-input --wsl-ui-test`: actual menu launch, default home, explicit distribution with a space-containing directory, Ctrl+T using WSL as the default shell, real typed command output and closing its own terminal clients, in Chinese/English and dark/light themes. The user also confirmed the updated installation works manually. This is specific WSL acceptance, not a claim that every WSL distribution or every other suite ran on that machine. Credentials and private host diagnostics are excluded from validation evidence.

The 2.0.4 final extracted package passed all seven suites. Its [release validation archive](https://github.com/junli-nv/MyTermWindows/releases/download/windows-v2.0.4/MyTermWindows-v2.0.4-validation.zip) records the real four-state compact Codex footer workflow, native/WPF input, tab-close handoff, process-tree performance, mouse, local/production-filter tmux and isolated Windows SSH single/multi-hop transfers. Codex metadata/login uses a synthetic CLI; real-account/model requests are outside that evidence. Environment gaps remain listed above.

Subsequent documentation-only corrections do not establish another application/UI acceptance run. Preserve historical program/validation ZIPs and their checksums. Check corrected documentation separately and synchronize it to source, installed/portable documentation and an identifiable documentation update package.
