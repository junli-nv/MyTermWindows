# Windows 开发指南

[English](DEVELOPMENT.en.md) · [使用说明](../README.zh-CN.md) · [配置对照](PARITY.zh-CN.md)

## 构建与替换

使用 Windows x64、.NET SDK 10、Windows OpenSSH Client 和 WebView2 Runtime。依赖固定在 `src/packages.lock.json`。

```powershell
dotnet restore src/MyTerm.Windows.csproj --locked-mode -r win-x64
dotnet publish src/MyTerm.Windows.csproj -c Release -r win-x64 --self-contained true --no-restore -o dist/MyTermWindows-v0.6.1
./build/install-local.ps1
./run.ps1
```

`build.ps1 -Publish` 也会构建并替换本机安装，优先使用存在的 tools/dotnet/dotnet.exe。脚本先暂存、保留上版，再将桌面快捷方式指向固定的 dist/MyTermWindows/MyTerm.Windows.exe。请先关闭已安装程序；脚本拒绝终止活动 SSH 会话。AppData 不随程序替换。

## 代码结构

| 模块 | 文件与约定 |
| --- | --- |
| 应用 | Program.cs、MainWindow.cs/XAML；辅助模式先于 WPF/控制台初始化 |
| 终端 | ConPtySession.cs、TerminalPane.cs、Terminal/terminal.js；ConPTY + WebView2/xterm，Unicode 11 元数据 |
| 设置 | AppSettings.cs、SettingsWindow.cs、TerminalPreferences.cs；验证后原子保存 |
| 国际化 | L10n.cs、Locales/en*.json；中文原始字符串、英文覆盖资源、实时切换 |
| 连接 | Profiles.cs、ProfileDialog.cs、ConnectionLibraries.cs、SshNetworkOptions.cs；原生 OpenSSH 解析 |
| 认证 | SshCredentialStore.cs、SshAuthentication.cs；DPAPI 记录、认证的每会话本地管道 |
| SFTP | SftpClient.cs、SftpWindow.cs；独立 OpenSSH subsystem 上有界的 SFTP v3 |
| Codex | CodexConnectionWindow.cs、CodexIntegration.cs、CodexProxy.cs、CodexSocksProxy.cs；原生 CLI、仅子进程代理环境 |
| SSH MCP | CodexSshAssociation.cs、CodexExecutionPreferences.cs；单标签绑定、授权、分页、命令队列 |
| 日志 | SessionHistory.cs；有界后台写入、gzip、保留上限 |

保留 win-x64 发布和随包 ConPTY，不能只复制 EXE。WebView2 会改变标准句柄；应保留创建 ConPTY 子进程前重置句柄的处理。Build/Publish 均从 apphost 生成必需的 MyTerm.Askpass.exe。

ProxyCommand 要使用真实且正确引用的辅助路径；OpenSSH 不在这里展开 Windows 环境变量。LocalCommand 经 shell 展开，规则不同。详细跳板链使用私有临时配置别名，释放时清理。

## 安全与生命周期

密码、PAT、私钥内容、Codex 登录资料不能进入源码和发行包，也不能放入参数或诊断。密码按连接/账户/路由区分，采用 DPAPI CurrentUser 和受限 ACL。验证码与私钥口令不复用；保留原生主机指纹验证。

MCP 使用随机凭据和 CurrentUserOnly 管道，每次仅暴露一个所选 SSH 标签。历史与执行分别授权，关闭任一关联标签撤销。命令逐条确认，没有永久自动允许。命令使用独立 SSH 进程，不共享交互终端状态。默认 15 分钟、20 条命令、4096 字节命令、60 秒超时、1 MiB 输出。队列串行；已读完的完成任务可能在下次执行时回收。取消无法保证停止远端已脱离的进程。

保留 SFTP 暂存、原子替换能力检查、协议边界、路径检查和递归不跟随链接。日志仍可能包含敏感终端输出，密码加密不代表日志也加密。

## 验证与发行

发布 EXE 的 --self-test 验证核心/原生行为，--smoke-test 需要交互桌面验证 WebView2/界面。报告在 EXE 旁，使用独立测试目录。可选管理级 --ssh-integration <WindowsUser> 使用临时回环 sshd 和临时密钥，不改变系统 SSH 服务。范围见[验证记录](VALIDATION.zh-CN.md)。

新增中文 UI 字符串须补英文资源。用户数据、路径和终端原文保持不变。build/import-locales.ps1 需要 macOS 参考源码，正常构建不需要。

只发布到独立 MyTermWindows 仓库，macOS 仓库只读。发行包带齐 Locales、Terminal、Docs、辅助 EXE、原生 DLL、许可证；验证另打包并记录 SHA256。宣称兼容前检查[对照表](PARITY.zh-CN.md)。凭据和发布状态不进源码；所有者专用上传脚本也不上传。

Windows 跳板由 SshJumpProxy.cs 经认证辅助程序转接：正确引用原生参数，直接继承复制的二进制标准句柄，避免 OpenSSH 隐式 ProxyJump 拆分带空格的 -F 路径。子进程先挂起、绑定退出即终止的 Job，再恢复；保留原密码身份和首跳代理。
