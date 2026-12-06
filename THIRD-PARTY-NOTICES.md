# Components and artwork

Windows Codex proxy and launch behavior is adapted from junli-nv/MyTerm,
Sources/MyTermCore/CodexConnection.swift and CodexSOCKSProxy.swift (Apache-2.0).
The Windows implementation uses .NET sockets, Windows DPAPI and native ConPTY process environments.

- Microsoft.Web.WebView2 1.0.4370.26: Microsoft license terms included in the NuGet package.
- @xterm/xterm 5.5.0: MIT; src/Terminal/LICENSE.xterm.
- @xterm/addon-fit 0.10.0: MIT; distributed component license.
Static assets are pinned and packaged locally; the terminal makes no runtime CDN request.

Original MyTerm icon artwork is reused from junli-nv/MyTerm macOS release v3.5.1,
MyTerm.app/Contents/Resources/MyTerm.icns. The Windows ICO contains the original PNG payloads.
Release archive SHA-256: 790d03026b0ece6b35cf77d222dc20640769aeb4afa68706fb6a783811b9257e.
256-pixel PNG SHA-256: 483bde64ca0b15c3441e141d93f0660ae5357b14095d30bd0624727f8e4a3f09.

- @xterm/addon-unicode11 0.8.0: MIT; src/Terminal/LICENSE.unicode11.
- Microsoft.Windows.Console.ConPTY 1.25.261109001: MIT; private conpty.dll and OpenConsole hosts from the official Microsoft NuGet package.
