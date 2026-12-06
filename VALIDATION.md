# MyTerm Windows 0.4 validation

Validated on 2026-12-06, Windows Server 2022 x64, .NET SDK 10.0.404.
The self-contained Windows x64 0.4 application is the tested binary.

- Locked dependency restore and Release publish passed with zero warnings/errors.
- Complete `--self-test` passed, including profile data preservation, duplicate/null/oversize rejection,
  Windows DPAPI password round-trip, proxy URI credential encoding, proxy environment isolation,
  authenticated loopback CONNECT, SOCKS5 with and without UTF-8 username/password,
  remote destination DNS handling and 64 KiB tunnel round-trips.
- Native ConPTY child receives private environment variables without changing the app environment.
- Complete desktop smoke passed in logged-in session 3. Covers existing terminal regression suite,
  120 pasted commands, 4,000 Unicode output lines, Unicode wrap/copy/resize, final output drain,
  live settings/save/cancel, preservation of Codex settings, reverse tab navigation,
  tab rename dialog, Codex configuration window and conversation sidebar.
- Real installed Codex CLI 0.174.0 returned the expected answer through JSON events. A second
  `exec resume` request retained the previous turn and returned the previous marker.
  This live request used inherited network configuration. No claim is made that every real HTTP/SOCKS
  deployment or browser login flow was tested; proxy protocol coverage uses isolated loopback fixtures.
- Codex/settings screenshots were visually reviewed. WPF window captures do not include the WebView2
  child surface; the separately captured terminal screenshot and buffer assertions cover the renderer.

Corrections verified during this iteration: explicit win-x64 layout keeps conpty.dll beside its
private OpenConsole host; reset redirected standard handles immediately before native console
process creation, including after WebView2 initialization; ignore expected pipe-close errors during
input stream disposal; supply a complete disabled MyTerm MCP object for standalone local Codex.

Remaining acceptance: Windows 10/11, real IME, cross-application clipboard, extended Vim/tmux,
real proxy endpoint/authentication variants and interactive Codex login. macOS SSH MCP association,
remote execution, transfers and cluster management are not implemented in this Windows milestone.

Release evidence includes core/desktop reports, screenshots and a sanitized live-Codex result.
No user settings, browser profile, authentication files or proxy passwords are included.

## Historical 0.3 validation

Environment: WindowsVM, Windows Server 2022 build 20348 x64; .NET SDK 10.0.404.
Published self-contained win-x64. Target desktops: Windows 10 22H2 and Windows 11.
All reported passing results below are from the final self-contained executable.

## Core

- Native command-line argument quoting, profile persistence and SSH option validation.
- OpenSSH config Host/Include/equals syntax; native ssh -G alias and override precedence.
- Mintty-style interaction defaults; complete application settings round-trip.
- Invalid values do not replace saved settings; malformed settings are detected and retained.
- 160,004 UTF-16 code units including Chinese, emoji and ordered trailing input were received
  through the native Windows Unicode console API; the UTF-8 SHA-256 matched.
- Native PowerShell/ssh output, ConPTY input/output, resize, exit, repeated cancellation,
  owned Job Object teardown and bounded handle growth.
- ALL CHECKS PASSED.

## Desktop integration

Run in logged-in desktop session 3 using a temporary SYSTEM launcher. Application ran as the
existing desktop user; the launcher is only a test aid and is removed after verification.
Passed:
- Start page, original macOS MyTerm icon resources and isolated terminal tabs.
- Seven settings categories; save through real controls, reload, live theme/font/cursor/buffer changes.
- Restore Defaults changes the draft only; Cancel keeps existing preferences.
- Mintty key mappings and optional Windows-style clipboard key mappings.
- 120 CRLF-separated pasted commands: every numbered Chinese output line present.
- 4,000 numbered Chinese output lines: complete sequence, no missing numbers.
- Long Chinese/emoji output: selected text preserves the original logical line.
- Window resize: selected wrapped Unicode text remains complete.
- Process exit: reader drains, renderer acknowledges queued bytes, then exit status appears.
  The final output line remains visible.
- GUI process exits normally, code 0. A 40-second watchdog prevents stuck smoke jobs.

## Corrections supported by reproduction

The original UI input path rejected a paste over 65,536 characters and could reject a full input queue.
UI input now waits asynchronously for bounded queue capacity, writes ordered chunks and avoids splitting surrogate pairs.
The old Windows console host plus missing renderer PTY metadata caused soft-wrap/copy discrepancies.
The app now bundles Microsoft.Windows.Console.ConPTY 1.25.261109001 with its private OpenConsole hosts,
uses codepoint width mode and @xterm/addon-unicode11 0.8.0, and advertises native wrapping capability.
The previously failing wrapped Unicode copy/resize tests pass with this combination.
No system conhost.exe is replaced.

## SSH regression

The isolated fixture uses three private sshd processes on 127.0.0.1 ephemeral ports, temporary keys,
its own known_hosts and private config. Existing SSH service/config/keys/passwords are not modified.
Checks cover key direct connection, config alias, single/two-hop ProxyJump, reconnect, ConPTY SSH,
real password prompt and cancellation. Successful real-password login is not claimed.

## Evidence and limits

dist/validation-v0.3 contains core, desktop and SSH reports plus terminal/settings PNGs.
GUI tests use isolated smoke-settings; user preferences and clipboard content are not overwritten.
The selection test checks the terminal's selected-text result, not a cross-application clipboard round-trip.
Screenshots were generated but not manually visually reviewed.
Windows 10/11 desktop acceptance, IME, mouse/application interactions, cross-app clipboard,
newer Unicode grapheme sequences and long-running tmux/Vim remain interactive acceptance items.
This is mintty-style behavior, not a complete mintty replacement.
