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

## trzsz-go

Official trzsz-go 1.2.1 Windows x86_64 release binaries (trzsz.exe, trz.exe, tsz.exe). Copyright (c) 2022–2026 The Trzsz Authors. MIT license: see Transfer/LICENSE.trzsz. Upstream source and dependency manifest: https://github.com/trzsz/trzsz-go/tree/v1.2.1 . The release archive SHA256 is 3c88645d69b5a75b7258beceed361df33923ac0deab50e7e51837f2b0f0022f9, checked against the official release checksum file.

License texts for the 27 Go modules identified in the distributed binaries, and the Go runtime license, are retained under Transfer/Licenses. The dependency version/license index is Transfer/Licenses/dependencies.json.
