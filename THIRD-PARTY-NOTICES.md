# Components and artwork

Windows Codex proxy and launch behavior is adapted from junli-nv/MyTerm,
Sources/MyTermCore/CodexConnection.swift and CodexSOCKSProxy.swift (Apache-2.0).
The Windows implementation uses .NET sockets, Windows DPAPI and native ConPTY process environments.

Codex Agent, background-completion and remote-log behavior also adapts the Apache-2.0 MyTerm 4.0.1 design at commit 3c1987fcd4ddc0a4a91e5e190403ebd45435d851, including CodexAgent.swift, CodexAppServer.swift, CodexCompletionMessage.swift, CodexCommandPolicy.swift and CodexOutputMode.swift. Windows uses its own C#/WPF implementation, Windows ACLs and shared target scheduler; the bottom authorization bar remains independent.

Codex Agent、后台结果和远端日志行为也参考了 Apache-2.0 的 MyTerm 4.0.1 上述提交与文件；Windows 使用独立 C#/WPF 实现、Windows ACL 和共享目标调度，保留底部授权栏。

- CI.Microsoft.Terminal.Wpf 1.25.260303002: community packaging of Microsoft native terminal components; Microsoft code MIT. LICENSE.Microsoft.Terminal and NOTICE.Microsoft.Terminal.md are included. The managed WPF wrapper is retained. The shipped native HWND DLL is built by MyTermWindows from Microsoft Terminal commit 9ae724aa5b080aafbeea2bbf88db630b182cc802 with the MIT-licensed native/ extensions; it is not Microsoft-signed. native-engine-info.json records its SHA256 and source provenance. WinUI/UIHelpers and browser dependencies are excluded from this native build. WPF NuGet archive SHA256: 3e639a019607432552f8bb3385b51d065ff8cb19608d4c7e17528c9481a10545.

Original MyTerm icon artwork is reused from junli-nv/MyTerm macOS release v3.5.1,
MyTerm.app/Contents/Resources/MyTerm.icns. The Windows ICO contains the original PNG payloads.
Release archive SHA-256: 790d03026b0ece6b35cf77d222dc20640769aeb4afa68706fb6a783811b9257e.
256-pixel PNG SHA-256: 483bde64ca0b15c3441e141d93f0660ae5357b14095d30bd0624727f8e4a3f09.

- Microsoft.Windows.Console.ConPTY 1.25.261109001: MIT; private conpty.dll and OpenConsole hosts from the official Microsoft NuGet package.

## trzsz-go

MyTerm.Trzsz.exe is a project-built MIT-licensed stream bridge using upstream trzsz-go 1.2.1 public filter APIs, built with pinned Go 1.27.4. Its source is transfer-bridge/; Transfer/transfer-engine-info.json records source/module-lock/binary hashes. It starts no PTY. Official trzsz-go 1.2.1 Windows x86_64 release binaries (trz.exe, tsz.exe) remain bundled for protocol fixtures and remote use. The nested-ConPTY trzsz CLI is retired. Copyright (c) 2022–2026 The Trzsz Authors. MIT license: see Transfer/LICENSE.trzsz. Upstream source and dependency manifest: https://github.com/trzsz/trzsz-go/tree/v1.2.1 . The release archive SHA256 is 3c88645d69b5a75b7258beceed361df33923ac0deab50e7e51837f2b0f0022f9, checked against the official release checksum file.

License texts for the Go modules identified in the distributed binaries, and the Go runtime license, are retained under Transfer/Licenses. The dependency version/license index is Transfer/Licenses/dependencies.json.


- Bundled Microsoft Win32-OpenSSH client 10.4.0.0p1-Preview: https://github.com/PowerShell/Win32-OpenSSH/releases/tag/10.4.0.0p1-Preview . Unmodified Microsoft-signed client binaries, LibreSSL and auxiliary dependencies; upstream OpenSSH/LICENSE.txt and OpenSSH/NOTICE.txt accompany every portable package. Fixed archive/file hashes: build/openssh-client.json and OpenSSH/openssh-client-info.json. Client tools only; no server/service installer.
