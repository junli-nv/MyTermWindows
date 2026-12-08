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

The find bar occupies its own row above the native HWND to avoid overlay/airspace problems. Search uses Microsoft’s native buffer search and supports matches spanning physical wraps, including Chinese and emoji. Native selection/copy preserves logical wrapped lines.

## Dependencies and upgrades

Pinned packages are `CI.Microsoft.Terminal.Wpf 1.25.260303002` and `Microsoft.Windows.Console.ConPTY 1.25.261109001`; dependency hashes are locked in `src/packages.lock.json`. The WPF package is community repackaging, not a fully productized Microsoft embedding SDK. The managed wrapper is retained; the native DLL is a MyTermWindows build from pinned Microsoft Terminal source plus the `native/` extensions and is not Microsoft-signed. `native-engine-info.json` identifies the source commit and binary SHA256. Licenses/notices ship with the application.

WPF package SHA256: `3e639a019607432552f8bb3385b51d065ff8cb19608d4c7e17528c9481a10545`. Recheck provenance/signatures, APIs, input/IME, screen access, shutdown and SSH routes on upgrades. `build/check-native-boundary.ps1` rejects browser assets, implementation references and package dependencies in production source.

## Supported options and boundaries

ANSI palettes, foreground/background, cursor color/style, selection background, font/size, native drag/double-click selection, keyword decorations, custom/shared scrollback estimates and bold-bright are connected. Selection foreground/cursor text colors remain disabled with explanations. Preserve their old values. The native maximum is 32,700 scrollback lines; larger saved values remain compatible but are clamped at runtime. A nonzero shared budget divides an estimate of 16 bytes/cell plus 256 bytes/row across all native panes. This is not a process-memory cap; reducing it discards oldest content. Session logs have separate line/file/disk limits.

Do not build another VT/text-layout engine or rewrite remote output to imitate unsupported decorations. Evaluate upstream capabilities before enabling options; track pending work in the [backlog](BACKLOG.en.md).

## Acceptance

Use the core, native component, real desktop UI Automation/keyboard and isolated live SSH suites described in [validation](VALIDATION.en.md). Repeat acceptance on the final extracted archive. Physical pointer cases use guarded SendInput on owned visible windows; report driver failures instead of treating them as application acceptance.

Screenshots do not establish UI acceptance. Follow [UI regression requirements](UI-REGRESSION.en.md). File pickers, IME candidate windows, the full DPI/GPU matrix and actual WSL Linux sessions require explicitly recorded field coverage. Performance benchmarks must measure the complete application process tree with repeatable workloads.

## Native extension build

Run `./native/build.ps1` before publishing. It uses Microsoft Terminal commit `9ae724aa5b080aafbeea2bbf88db630b182cc802`, verified source archive SHA256 `bcb4be0484c76a34ee543a39a9aa3efc926c53c0c45b3f4f32e3a4018fa26706`, VS 2022 C++/UWP base and C++ tools, ATL/Spectre, SDK 10.0.26100.0 and Python. `-PythonDownloads` uses vcpkg’s original HTTPS asset URLs and mandatory SHA512 checks where WinHTTP is unavailable. No GitHub token is used for upstream downloads.

`native/MyTerm.Native.vcxproj` links only the upstream HWND control, TerminalCore, renderer and required native libraries. It does not build WinUI/UIHelpers or restore browser dependencies. `native/apply.py` checks exact upstream inputs before applying bounded hooks. MyTerm supplies keyword attributes and configuration; Microsoft retains parsing, glyphs, layout, reflow, selection and search. Original attributes are restored before writes/resizes; terminal bytes and parser rendition state remain unchanged.

Build/publish copy the native extension and provenance file from `tools/native-build/output`. A stock-control development build disables unavailable settings. Release validation requires the custom DLL, matching hash/API and real native-extension acceptance; it must not silently ship a stock component. Review the private managed `TerminalContainer.terminal` field used by the pinned adapter on every wrapper upgrade.

### Mouse and tmux acceptance

Native API 2 owns the complete right-click gesture; upstream DOWN and application UP must never both paste. Clipboard reads preserve native selection. Mouse/selection/scroll/bell choices apply immediately through real UI changes. Run `build/prepare-tmux-fixture.ps1` for pinned test-only tmux 3.7b (Cygwin labels it a test package), libevent and ncurses; these are not shipped with MyTerm. Cygwin script/zstd and Python are prerequisites. The fixture uses a raw PTY byte bridge, isolated HOME/socket/config and a test-only U+D83D=2 width override for Cygwin’s UTF-16 emoji conversion; it never modifies user tmux settings or proves all Cygwin Unicode combinations.

Run separate serial `--mouse-ui-test` and `--tmux-ui-test` suites with the interactive smoke flags on the final extracted package. Mouse acceptance covers four theme/language states, physical selection, repeated right-click, exact bracketed Unicode bytes, both selection modes, disabled auto-copy/middle, disabled legacy mouse zoom, keyboard scaling, menus/Enter, Standard/Fast/Pages and application mouse/Shift selection. tmux acceptance must assert actual mode/scroll/cursor changes and independently known copied records after consecutive page up twice, page down and line navigation, then real shell input. An unchanged screen, screenshot or property alone cannot pass. Preserve the duplicate-paste baseline.

Selection operates on Microsoft’s existing cell buffer and selection APIs. Full-screen recovery only joins a full-width unbroken non-whitespace continuation with matching attributes, limiting selection to the pane’s physical row at visible borders; it is not a separate renderer or VT parser. Same-style borderless panes and full-width hard line breaks remain ambiguous. Special Unicode whitespace, sound-device bell output, touchpad hardware and full IME/DPI/GPU/multi-monitor coverage require separate acceptance.
