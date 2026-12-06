# macOS / Windows 功能对齐审查（2026-12-06）

[English](PARITY-AUDIT-2026-12-06.en.md) · [原配置对照](PARITY.zh-CN.md)

**结论：Windows 0.5 并未完整对齐此前的 macOS 版；差距包含旧欠项与 3.5.4–3.5.5 的新增变化。七类设置存在，不等于每项功能、默认值与交互一致。**

## 核查基线与方法

- Windows：本机源码 `src/MyTerm.Windows.csproj` 为 0.5.0，安装版为 0.5.0.0；上一发布提交为 `459a93ec01ac52197dc1a5509cb588e7bf0ecb1c`。
- 上次下载的 macOS 参考源码实际是 **3.5.3（215）**，不是所有功能都已经移植。
- 当前 macOS 正式发布为 [3.5.5（217）](https://github.com/junli-nv/MyTerm/releases/tag/v3.5.5)，标签提交 `2efa5c8a319158d5d601c6ce92e0816a4d105a36`。
- 本次取得 main 提交 `3019c6d4dc9747f0bb56c92ce5bdae4643ccfcad`；相对发布标签仅两份开发上下文文档变化，应用代码相同。相对旧参考目录共有 59 个新增、修改或删除文件。
- 核查方式：读取 GitHub 发布信息、固定提交源码和 Windows 实现，比较旧/新参考目录的文件哈希，并参考现有 Windows 验证记录。本次是源码审查，没有运行 macOS 应用，也没有重新执行两端完整测试；“已有”不表示所有环境均已实测。

## 本次 macOS 更新带来的新差距

| 项目 | macOS 3.5.4–3.5.5 | Windows 0.5 | 优先级 |
| --- | --- | --- | --- |
| SSH 优先的对话启动 | 先选 SSH，再新建/选择对话；默认此 SSH 的对话，可切换全部并搜索 | 选择 SSH 后直接新建 Codex；仅本地工作提供原生 resume，未建立 SSH 对话索引 | 高 |
| 独立对话管理 | 搜索、SSH 筛选、新建、原生改名、刷新、只移除 MyTerm 记录 | 缺少管理界面、持久索引和原生标题同步 | 高 |
| 对话与服务器的稳定关联 | 按保存服务器 ID 记录使用关系；重连可找到旧对话；成功启动后才记关联；同一对话不重复并发打开 | 只有当前标签 UUID 的临时 MCP 关联，没有对话级持久关系 | 高 |
| 跨目标继续与当前目标提示 | 继续时提示原/新 SSH；终端上方固定显示当前 SSH、主机和断开状态 | 无对应对话复用流程和固定目标条 | 高 |
| 缺失历史与其他错误区分 | 明确历史不存在时提供重试/独立新建；超时、权限、代理等不误判为删除；不自动替换原历史 | 没有 thread/read 预检和此错误模型 | 高 |
| 对话工作目录与迁移 | 独立 cwd，可设置未来对话根目录；改名不迁移旧文件；v1/v2 备份及 32 MiB 读写边界 | 单一本地 Codex 目录；无兼容对话索引与迁移 | 中 |
| 重新挂载后的焦点 | 修复活动终端重新挂回窗口失焦，保留编辑器/非活动面板焦点 | 仅有标签选择后聚焦处理；未验证同等重挂场景，不认定 Windows 存在同一缺陷 | 中，先复现 |
| PTY 退出补偿 | 针对丢失退出事件、准确退出码、尾部排空、单次回调、取消重启隔离增加修复和回归 | ConPTY 使用 Windows 进程句柄等待，架构不同；仍需补同等压力/竞态测试，不能直接照搬 SwiftTerm 补丁 | 高，验证项 |

**不应再把“新增手工 Codex 集群/文件夹管理”作为当前对齐目标。** 最新版移除了这些入口，旧组织数据只作兼容保留；应对齐 SSH 对话管理。这与用户要求移除的独立聊天侧栏不是同一功能，后者继续保持移除。

## 旧版已有、Windows 仍未完整对齐的功能

| 项目 | Windows 当前状态与差距 | 优先级 |
| --- | --- | --- |
| Codex 标签内执行控制 | 有 MCP 执行、分页、取消、期限和额度；但仍用弹窗逐条确认、在总配置页续期。缺固定高度执行栏、详情面板、标签内取消/设置/续期 | 高 |
| 执行结果完整性约束 | 返回 truncated/all_output_delivered，但没有与 macOS 等价的 incomplete_reason、未读完/不完整结果阻止后续命令、续期取消旧任务的规则；当前 Renew 只重置配置/期限/计数 | 高 |
| 执行默认值和轮询 | Windows 默认 15 分钟/20 条；macOS 默认 60 分钟/300 条。Windows 状态查询立即返回，缺 macOS 最多 20 秒的有界等待；偏移使用 UTF-16 字符，macOS 以字节计 | 中 |
| 审批模式 | macOS 有本会话 Always Allow；Windows 保留逐条确认。这是明确行为差异，不能称为已对齐；本次审查不改变权限边界 | 单独设计 |
| SSH 连接复用与队列 | Windows SFTP 和命令每次建立独立 SSH；macOS 复用已认证 ControlMaster、同一传输串行排队。Windows 多个 Codex 关联的队列彼此独立 | 高，需 Windows 方案 |
| Codex 文件传输 | 缺 upload_items/download_items/transfer_status/cancel_transfer；人工 SFTP 窗口不等于 MCP 传输，后者还需逐次文件操作确认与传输范围限制 | 高 |
| 外部 MCP 接入 | 缺外部 Codex/IDE 注册和授权会话发现流程；现有私有 helper 仅服务 MyTerm 启动的内部关联 | 中 |
| 历史范围配置与语义 | Windows 有分页但 UI 无初始行数/字节选项；未勾选时硬性禁止旧历史。macOS 提供范围选项，并将该勾选视为启动阅读意图，允许后续明确请求旧历史。需明确设计，不能静默放宽 Windows 访问范围 | 中 |
| 终端内历史搜索 | 缺搜索栏、上/下匹配、大小写/整词/正则和仅搜索内存缓冲的完整流程；服务器列表搜索不能代替终端搜索 | 高 |
| 分屏、移动面板、广播 | 缺水平/垂直递归分屏、比例保留、面板移动/独立标签、分屏快捷键，以及明确选定目标的单行广播 | 中 |
| 标签与工作区 | 有重命名、复制、切换和关闭；缺拖动排序、环境标签/标识色、保存/恢复标签集合与退出快照。终端配色覆盖不等于标签环境标识 | 中 |
| 会话分组 | 有配置分组和列表筛选；缺 macOS 两级可折叠树、拖放分组和完整分组管理交互 | 中 |
| SFTP 面板形态 | 只有独立窗口；缺内嵌面板、拖动分隔、浮出/停靠并保持连接与选择、系统文件拖放 | 中 |
| SFTP 传输可靠性 | 有递归/批量、进度、停止和暂存提交；缺带元数据断点续传、Overwrite/Skip All、速率、无 posix-rename 时备份回滚。Windows 深度上限 64，macOS 128；两者都保留边界与不跟随链接 | 高 |
| 终端传输协议 | 缺 trzsz、ZMODEM、终端拖放启动和相关续传/取消流程 | 中 |
| 运行中端口转发管理 | 可编辑 -L/-R/-D，但缺认证后逐条启动、状态/错误、单独禁用/重试以及失败保留主 SSH 的控制面板 | 高 |
| 密码管理细节 | 加密保存/更新/复制/删除已有；缺独立自定义名称、关联会话列表、按需显示并失焦自动隐藏、清空全部；连接编辑器也缺密码显隐切换 | 中 |
| 跳板共享编辑 | 有复用库和链路快照；缺共享修改前列出受影响会话，以及“另存独立跳板”的完整保护流程 | 中 |
| 配色与默认交互 | 基础主题/ANSI/高亮已有；缺背景透明度；字号是整数 8–40，macOS 5–36、步进 0.5；Windows 默认拖选/右键菜单，macOS 默认单击选词/右键粘贴 | 中 |
| 备份和配置交换 | 仅连接 JSON 导入导出和 SSH 别名导入；缺完整加密偏好备份/恢复、OpenSSH 配置导出、会话快照与 macOS 数据迁移 | 中 |
| 应用内更新 | 当前靠手动下载或开发脚本替换；缺稳定版检测、下载校验、失败回滚、重启的产品流程 | 中 |

## 已有的基础能力

七个设置分类及中英文切换、基础主题字体/ANSI/高亮、历史日志与容量限制、SSH 密码加密保存、密钥导入/公钥复制、多级跳板、SSH 代理、端口转发参数、基础 SFTP、原生 Codex 本地启动及自有 HTTP/SOCKS5 代理、选定 SSH 标签的 MCP 输出/命令通道已实现。它们应标记为“基础可用/部分对齐”，不能据此把上表细节标记完成。

X11 参数虽存在，Windows 实际图形转发尚未验证；真实密码登录成功、Windows 10/11、实体输入法/触摸板、大量 tmux/长 Codex 重绘的验收也不能用现有自动测试替代。平台差异如 DPAPI、ConPTY、Windows 快捷键应对齐用户行为，而非照搬 macOS 底层。

## 建议实施顺序

1. 修正“已对齐”的状态记录；先补 Codex 命令完整性/取消/续期规则、固定执行控制和真实异常回归。
2. 按 3.5.5 做 SSH 对话选择/管理、恢复与错误区分、当前 SSH 提示；保持独立聊天侧栏移除。
3. 补 SFTP 续传/冲突处理/连接复用方案、运行中转发，以及终端内搜索。
4. 完成分屏/标签工作区、备份更新、凭据与外观细节、终端传输协议和外部接入。

## 主要代码证据

- macOS：固定发布提交下的 [Codex 集成说明](https://github.com/junli-nv/MyTerm/blob/2efa5c8a319158d5d601c6ce92e0816a4d105a36/docs/CODEX-INTEGRATION.en.md)、[使用说明](https://github.com/junli-nv/MyTerm/blob/2efa5c8a319158d5d601c6ce92e0816a4d105a36/README.en.md)、`CodexConversationPicker.swift`、`CodexClusterCatalog.swift`、`CodexThreadClient.swift`、`CodexBridge.swift`、`CredentialSettingsView.swift`、`ThemePreferences.swift`、`vendor/SwiftTerm/Sources/SwiftTerm/LocalProcess.swift`。
- Windows：`src/CodexConnectionWindow.cs`、`CodexIntegration.cs`、`CodexSshAssociation.cs`、`CodexExecutionPreferences.cs`、`MainWindow.cs`、`SftpClient.cs`、`SftpWindow.cs`、`CredentialWindow.cs`、`ConnectionLibraries.cs`、`ProfileDialog.cs`、`AppSettings.cs`、`Terminal/terminal.js`、`TerminalPane.cs`、`ConPtySession.cs`。

本次仅更新审查文档，不修改应用、不构建、不替换安装，也不发布新的 Release。
