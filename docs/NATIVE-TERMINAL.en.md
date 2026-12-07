# Windows 1.1.0: native terminal

[简体中文](NATIVE-TERMINAL.zh-CN.md)

MyTerm retains its WPF workspace, SSH/SFTP and Codex business logic while replacing browser rendering with Microsoft's native terminal control. The production application no longer references WebView2, ships no web terminal and has no browser fallback. User data formats and encrypted credentials are preserved.

## Ownership

- `TerminalPane.Native.cs`: bounded output, logging, search, menus, preferences and view/session adaptation; no custom text layout or terminal screen parser.
- `NativeTerminalConnection.cs`: a small `ITerminalConnection` adapter to the existing MyTerm ConPTY process owner.
- `NativeTerminalInput.cs`: application shortcuts, context menus and clipboard integration before native dispatch. Ordinary keyboard, IME and terminal mouse handling remain in the native control.
- `NativeTerminalAutomation.cs`: actual rendered screen and selection through UI Automation on one bounded MTA worker. Stripped raw logs are never substituted for a screen.
- `MainWindow`: keep terminal views attached and switch visibility across tabs. SSH, SFTP, forwarding and Codex authorization remain separate.

Search occupies a separate row above the HWND terminal instead of overlaying it. It locates/selects bounded real screen text. Searching an entire phrase across physical wraps is still limited. Native select-all/copy preserves logical wrapped lines; long Chinese/emoji copy and resize are covered.

## Dependencies

Pinned packages: `CI.Microsoft.Terminal.Wpf 1.25.260303002` and `Microsoft.Windows.Console.ConPTY 1.25.261109001`; hashes are in `src/packages.lock.json`. The WPF package is a community repackaging, not a claim of a fully productized stable embedding SDK. The current native DLL's Microsoft Authenticode signature was checked. Licenses/notices ship with the application.

WPF archive SHA-256: `3e639a019607432552f8bb3385b51d065ff8cb19608d4c7e17528c9481a10545`. Dependency upgrades must recheck signatures, native APIs, IME, screen access, lifecycle and SSH routes. Reproducible source builds/upgrades remain an engineering responsibility; a successful prototype does not eliminate that dependency risk.

## Measurements and acceptance

Small native/browser harnesses ran on the same Windows Server 2022 x64/RDP desktop, window dimensions, Consolas 14 and CMD/ConPTY launch path, with three repetitions per group. Measurements sum private committed bytes across the complete application process tree, including WebView2/OpenConsole children.

| Sessions | Native harness | Browser harness |
| --- | --- | --- |
| 1 | Mean 76.5 MiB | Mean 182.8 MiB |
| 10 | Mean 191.7 MiB | Mean 522.9 MiB |

These are harness measurements, not final full-application memory or universal GPU/workload results. Startup timing means process launch to shell-response readiness, not input latency or first paint. GPU, power and every IME were not benchmarked. Raw results ship as `benchmark-results.json` in validation evidence.

The full app runs `--self-test`, `--smoke-test`, and `--ssh-integration <current-user>`. Repeat all three on the final portable archive extracted to a path containing spaces. Desktop coverage includes settings, menu actions/managers, dark/light and initial palettes, live settings in two tabs, 120 pasted lines, 4000 Unicode lines, search/selection, wrapped copy/resize, final output drain and installed Cygwin. SSH fixtures use only loopback and synthetic keys: production authentication/trzsz/ConPTY/helper, one/two/three alias/detailed hops, first-hop proxies, reconnect/cancel, SFTP round trip/resume, forwarding and Codex MCP rejection/approval/live quotas.

The prototype additionally rendered installed Codex CLI help and the interactive sign-in UI with an empty isolated `CODEX_HOME`. No real account or task was used; that check does not replace the application's proxy, SSH association and command-approval acceptance.

## Differences and remaining coverage

The current native control does not expose browser keyword decorations, custom/shared scrollback budgets, selection foreground/cursor text color, bold-bright or advanced selection/alternate-scroll configuration. Old values are retained and those controls are disabled with notes. ANSI colors, native drag/double-click selection and session-log capacity limits remain available. Remote output is not rewritten to emulate these rendering features.

Unicode, emoji and native character input have automated coverage. IME candidate windows, all DPI/GPU combinations, a real WSL Linux distribution and all remote server implementations need further field coverage. OS file pickers and the user's real clipboard are not automated. Terminal captures use the actual HWND and reject uniform blank output; a WPF bitmap omitting the native child is not accepted as renderer evidence.
