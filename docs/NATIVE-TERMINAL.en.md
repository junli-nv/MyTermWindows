# Native terminal architecture

[简体中文](NATIVE-TERMINAL.zh-CN.md) · [Developer guide](DEVELOPMENT.en.md)

MyTerm maintains a WPF workspace and independent SSH/SFTP/Codex modules around Microsoft's native terminal control. This is the sole maintained renderer. User data formats and encrypted credentials remain independent of rendering.

## Responsibilities

| Component | Responsibility |
| --- | --- |
| `TerminalPane.Native.cs` | View/session adaptation, bounded output queue, logging, search, menus and supported preferences |
| `NativeTerminalConnection.cs` | `ITerminalConnection` adapter to the MyTerm ConPTY process owner |
| `NativeTerminalInput.cs` | Application shortcuts, context menus and clipboard; ordinary input/IME remains with the native control |
| `NativeTerminalAutomation.cs` | Actual native screen/selection via UI Automation, one bounded MTA worker; never substitute stripped raw logs |
| `ConPtySession.cs` | Child process, ConPTY streams, resize and lifecycle |
| `MainWindow` | Keep terminal views attached, switch visibility across tabs; keep SSH/SFTP/forwarding/Codex separate |

The find bar occupies its own row above the native HWND to avoid overlay/airspace problems. Search locates/selects actual screen text; phrases spanning physical wraps remain limited. Native selection/copy preserves logical wrapped lines.

## Dependencies and upgrades

Pinned packages are `CI.Microsoft.Terminal.Wpf 1.25.260303002` and `Microsoft.Windows.Console.ConPTY 1.25.261109001`; dependency hashes are locked in `src/packages.lock.json`. The WPF package is community repackaging, not a fully productized Microsoft embedding SDK. The bundled native DLL's Authenticode signer was verified as Microsoft Corporation. Licenses/notices ship with the application.

WPF package SHA256: `3e639a019607432552f8bb3385b51d065ff8cb19608d4c7e17528c9481a10545`. Recheck provenance/signatures, APIs, input/IME, screen access, shutdown and SSH routes on upgrades. `build/check-native-boundary.ps1` rejects browser assets, implementation references and package dependencies in production source.

## Supported options and boundaries

ANSI palettes, foreground/background, cursor color/style, selection background, font/size and native drag/double-click selection are connected. Keyword decorations, custom/shared scrollback budgets, selection foreground/cursor text color, bold-bright and advanced selection/alternate-scroll settings remain disabled with explanations. Preserve old preference values without advertising unsupported behavior. Session-log line/file/retention limits are distinct from native scrollback budgets.

Do not build another VT/text-layout engine or rewrite remote output to imitate unsupported decorations. Evaluate upstream capabilities before enabling options; track pending work in the [backlog](BACKLOG.en.md).

## Acceptance

Use the core, native component, real desktop UI Automation/keyboard and isolated live SSH suites described in [validation](VALIDATION.en.md). Repeat acceptance on the final extracted archive. Physical-pointer input was unreliable in the current RDP environment; report actual input mode rather than claiming mouse coverage from UIA results.

Screenshots do not establish UI acceptance. Follow [UI regression requirements](UI-REGRESSION.en.md). File pickers, IME candidate windows, the full DPI/GPU matrix and actual WSL Linux sessions require explicitly recorded field coverage. Performance benchmarks must measure the complete application process tree with repeatable workloads.
