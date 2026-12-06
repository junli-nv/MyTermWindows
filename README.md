# MyTerm Windows 0.4 preview

Windows 终端客户端：WPF / C# / .NET 10、原生 Windows OpenSSH、ConPTY、本地打包的 xterm.js。
沿用 macOS MyTerm 图标和工作流。本版优先移植 Codex 本地工作与代理；尚未达到 macOS 完整功能一致。

## 下载与运行

从 GitHub Windows 预发布下载 `MyTermWindows-v0.4.0-preview.1-win-x64.zip`，完整解压后运行 `MyTerm.Windows.exe`。
包含 .NET 运行时；需要 Microsoft Edge WebView2 Runtime。SSH 功能需要 Windows OpenSSH Client。
Codex 功能需要另行安装 Windows 原生 Codex CLI，并由用户完成账号登录。
目标系统为 Windows 10 22H2 / Windows 11 x64；当前验证环境为 Windows Server 2022。

## Codex

侧栏 **Codex 接入…** 提供 CLI 路径、项目目录、登录、恢复对话和代理配置。
可自动检测 PATH 中的 codex.exe，以及本机 `%LOCALAPPDATA%/Programs/OpenAI/Codex/<版本>/bin/codex.exe`。

- 本地 Codex 直接运行于应用内终端，使用 workspace-write 沙盒及 Codex 自身的 on-request 审批。
- 独立对话侧栏通过本地 Codex CLI 提问，支持连续对话、停止、新对话；Ctrl+Enter 发送。
  侧栏首版为只读分析；文件修改与交互式授权在 Codex 终端完成。
- 代理按 macOS 源码实现：继承启动环境、HTTP、SOCKS5；支持用户名与密码、HTTPS 连接测试。
- HTTP 代理通过子进程环境变量传入。SOCKS5 使用本机回环 HTTP CONNECT 转接器，带随机认证；
  上游 SOCKS5 解析目标域名，每个转接器最多 32 个连接，握手超时 15 秒。
- 自定义代理替换 HTTP / HTTPS / ALL / WS / WSS 代理及 bypass 配置，不主动回退直连。
  仅用于 MyTerm 启动的 Codex，与 SSH 及 Windows 全局代理分开。
- 代理密码使用 Windows DPAPI 当前用户加密保存；留空沿用，清除需要保存。
  登录凭据由 Codex 自行保存，MyTerm 不读取其正文。
- 配置更改对新 Codex 标签和后续侧栏请求生效；已打开标签维持原来的代理。

macOS 参考源码：`Sources/MyTermCore/CodexConnection.swift`、`CodexSOCKSProxy.swift` 和
`Sources/MyTerm/CodexSettingsView.swift`。Windows 暂未移植 SSH MCP 授权、远端命令执行、
文件传输工具及 Codex 集群管理；本版不会自动读取或分享 SSH 标签输出。

## 终端与 SSH

选中即复制；中键粘贴；右键菜单；Shift 覆盖远端程序的鼠标捕获。
Ctrl+Insert / Shift+Insert 复制粘贴；Ctrl+C 为中断，Ctrl+W 保留 Shell 删词行为。
Ctrl+Tab / Ctrl+Shift+Tab 切换标签；Ctrl+Shift+W 关闭当前标签。
标签右键支持重命名、复制会话、关闭其他标签；中键关闭标签。复制会话启动独立进程，不复制运行状态。
Ctrl+, 设置；Ctrl+加减号 / 0 和 Ctrl+滚轮缩放；Alt+Enter 全屏；Alt+F2 本地终端。
默认保留退出后的输出。可配置外观、字体、光标、滚动缓冲、按键和鼠标。

SSH 支持密码、密钥/agent/config、多级 ProxyJump、Host 别名及 Include。
空白用户和端口继承 OpenSSH 配置，保留原生主机密钥校验。
密码和私钥正文不写入配置或导出文件。
损坏、空字段及重复 ID 的连接配置会被拒绝；读取失败时暂停保存和导出，保护原文件。

## 构建与验证

Windows PowerShell 下运行 `./build.ps1 -Publish`，然后 `./run.ps1`。
需要 .NET 10 SDK；优先使用 `tools/dotnet/dotnet.exe`，否则使用系统 dotnet。
发布目录：`dist/MyTermWindows-v0.4`。固定 win-x64，确保私有 ConPTY DLL 与控制台宿主正确配套。

`MyTerm.Windows.exe --self-test` 写入 `checks-result.txt`。
`--smoke-test` 需登录后的交互式桌面，使用独立测试配置，有 40 秒看门狗。
详见 `VALIDATION.md`。真实中文输入法、跨应用剪贴板及 Windows 10/11 仍需实机验收。

配置目录：`%LOCALAPPDATA%/MyTermWindows`，设置为 `settings.json`，连接为 `servers.json`。
后续优先级：SSH MCP 与 macOS Codex 接入对齐、终端体验、分屏、SFTP。
