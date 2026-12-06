# MyTerm Windows 0.5 使用说明

[English](README.en.md) · [开发指南](docs/DEVELOPMENT.zh-CN.md) · [逐项配置对照](docs/PARITY.zh-CN.md)

## 安装和升级

从独立仓库 [MyTermWindows Releases](https://github.com/junli-nv/MyTermWindows/releases) 下载 Windows x64 便携 ZIP，完整解压后运行 `MyTerm.Windows.exe`。
包内包含 .NET 运行时，需要 Microsoft Edge WebView2 Runtime；SSH/SFTP 使用 Windows OpenSSH Client。Codex CLI 需要另行安装并完成登录。
目标系统为 Windows 10 22H2 / Windows 11 x64，当前自动验证主机为 Windows Server 2022。

本地开发发布会更新固定目录 `dist/MyTermWindows`，桌面 **MyTerm Windows** 快捷方式始终指向该目录。
正在运行时不会强行结束 SSH 会话来替换程序；先关闭应用再发布。设置、密码与密钥存放在用户数据目录，不随程序替换。

## 语言与配置

窗口顶部 **设置** → **语言 / Language**，选择跟随系统、简体中文或 English，保存后立即切换已打开的应用界面。
用户输入、服务器名称、文件名和终端输出不翻译。

设置以 macOS 的语言、主题与字体、输出着色、终端行为、跳板机管理、SSH 密码、SSH 密钥为主要分区，同时保留 Windows 按键、鼠标、窗口及缓冲选项。
主题包含 macOS 的九组预设、六种自定义颜色、16 色 ANSI 色板、粗体亮色；输出着色支持规则顺序、完整词、大小写及保留 ANSI 颜色。
关键词着色只影响显示，复制与传输仍保留原文。

## SSH 与密码

新建或编辑连接时填写名称、主机、用户名和端口。用户名/端口留空时继承 OpenSSH 配置。
支持自动、密码/交互、密钥/agent 认证，原生 Host 别名和 Include、多级 ProxyJump、详细跳板机库、压缩、超时、调试及端口转发。

密码可在连接编辑器中保存，或在认证窗口中勾选“记住此密码”。MyTerm 自己管理加密密码记录；Windows 使用 DPAPI 当前用户加密。
空白密码沿用旧记录；勾选清除后保存会移除记录。**设置 → SSH 密码** 或 **工具 → 密码管理** 可以更新、复制或删除密码。
普通密码按账户和连接身份隔离；验证码、私钥口令和主机指纹确认不自动保存。重试失败会停止复用被拒绝的密码。
原生主机密钥校验保持启用。

跳板机库保存独立主机及认证方式，在目标连接里从库添加并排列。库记录更新会用于下次连接；导出的目标连接保留不含密码的配置快照。
无法区分目标与跳板的同名密码提示时不会猜测或自动发送目标密码。

SSH 可配置无认证 HTTP / SOCKS5 代理，多级跳板时代理用于第一台跳板。该配置与 Codex 代理独立。
端口转发支持本地 `-L`、远端 `-R` 和动态 SOCKS `-D`，仅在新连接时应用。X11 选项传给原生 OpenSSH，还需要兼容的 Windows X 服务器和 xauth。

## SFTP

顶部 **文件 · SFTP**、**文件 → SFTP 文件传输** 或服务器右键菜单进入。
先选择服务器或切换到 SSH 标签，再点击 **连接 SFTP**。Windows 版建立独立 SSH 子系统连接，复用配置与已保存凭据；可能再次确认指纹或交互认证。

- 浏览目录、上级、路径跳转及刷新。
- 批量文件和文件夹上传下载，进度、停止和覆盖确认。
- 新建目录、重命名、删除文件与空目录。
- 上传先写临时文件，在支持的服务器上使用 OpenSSH 原子替换；不支持原子替换时不自动破坏旧文件。
- 下载先写 `.part`，完成后替换目标。取消时远端可能保留临时文件。
- 不自动跟随符号链接/目录联接；目录层级和项目数量有界。Windows 非法名称不会被悄悄改写。

## Codex 接入

顶部 **Codex 接入** 为固定入口，没有独立对话侧栏。

**Codex 配置**：CLI 路径、账号登录/检查、继承环境或专用 HTTP/SOCKS5 代理、认证信息及 HTTPS 测试。
SOCKS5 使用带随机认证的本机 HTTP CONNECT 转接，由上游解析目标域名；专用代理仅用于 MyTerm 启动的 Codex，不修改 Windows 全局或 SSH 代理。

**SSH 会话接入**：选择已打开的 SSH 标签，明确是否允许历史回溯和命令执行，再启动关联的 Codex 标签。
MCP 只暴露本次授权的 SSH 会话，提供输出/历史分页、受审批的独立 SSH 命令通道及停止功能，不提供密码或私钥 API。
每条命令需要确认；时长、额度、命令字节数、超时和输出容量可以配置。可在原 Codex 标签续期；关闭任一关联标签或停止接入即撤销。
独立执行通道不共享终端当前目录、环境变量或 tmux 状态，取消本地 SSH 客户端不保证杀死已经脱离的远端后台进程。

**本地工作**：选择项目目录，启动本地 Codex 或恢复原生对话；沿用 Codex 自身的 workspace-write 沙盒和 on-request 审批。

## 历史、文件与快捷键

日志默认关闭。全局配置、每个连接的跟随/始终/不保存、gzip、行数/内存/文件/总容量限制均独立保存。
日志按未压缩量轮转，总容量按磁盘实际大小清理；内存预算是回看内容估算，不是进程总内存上限。
日志可能包含终端里显示的敏感内容，不会自动上传；可在设置里查看、导出、删除。终端右键也可手动导出当前输出。

Ctrl+Tab / Ctrl+Shift+Tab 切换标签，Ctrl+Shift+W 关闭；Ctrl+W 保留 Shell 删词。
Ctrl+Insert / Shift+Insert 复制粘贴，Ctrl+C 默认发送中断；可选 Ctrl+Shift 或 Windows 剪贴板模式。
Ctrl+, 设置；Ctrl+加减号/0 或 Ctrl+滚轮缩放；Alt+Enter 全屏。

用户目录：`%LOCALAPPDATA%/MyTermWindows`。
`settings.json` 为应用配置，`servers.json` 为连接，`jumps.json` 为跳板机库，`Credentials/` 为加密密码，`Keys/` 为应用内密钥副本，`History/` 为日志。
连接导出不包含密码或私钥正文。保护这些用户数据；DPAPI 密码不能作为可直接跨 Windows 账户迁移的备份。

## 验证与差异

当前是 Windows 预览版。完整验证范围与已知差异见[验证记录](docs/VALIDATION.zh-CN.md)和[配置对照表](docs/PARITY.zh-CN.md)。
分屏、trzsz/ZMODEM、Mac 备份迁移、Codex 集群/外部 IDE 注册及 SFTP 断点续传尚未完成；不将其显示成可用选项。
