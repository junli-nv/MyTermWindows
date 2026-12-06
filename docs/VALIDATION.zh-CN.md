# Windows 0.6 验证记录

[English](VALIDATION.en.md) · [开发](DEVELOPMENT.zh-CN.md)

环境：Windows Server 2022 x64、.NET SDK 10.0.404、Windows OpenSSH、WebView2、交互桌面。报告/截图放入独立验证 ZIP。

| 测试 | 覆盖 |
| --- | --- |
| --self-test | 参数、连接/设置/无效输入保护、配色、语言、DPAPI 身份隔离/真实辅助程序 IPC、SFTP 协议/路径边界、历史过滤/gzip、MCP 范围/历史/撤销、认证 SOCKS/DNS/数据、ConPTY Unicode/粘贴/退出/取消 |
| --smoke-test | 真实 WebView2、设置应用/取消、独立标签、按键、120 行粘贴、4000 行中文、折行/复制/缩放/尾部排空、高亮、选择、历史内存、SFTP/Codex 入口、三个 Codex 分区、中英工具栏、截图 |
| --ssh-integration | 临时回环 sshd：密钥登录、别名、一/二级跳板、详细身份、HTTP/SOCKS 直连/首跳、私有认证环境/登录回调、SFTP 中文和二进制哈希往返/原子覆盖/重命名/删除、MCP 拒绝/确认后实际执行、ConPTY SSH、密码提示取消 |

已验证密码加密、真实辅助程序读取保存密码、错误管道凭据拒绝。真实 SSH 夹具仅验证密码提示和取消：**尚未验证真实密码认证成功登录**。

可选 --codex-mcp-live-test 需要安装登录 Codex 且网络/代理可用。测试 MCP 仅共享人工标记并写脱敏 JSON，不共享真实 SSH 历史和凭据。结果与确定性测试分开。

未验证：实际 X11、用户服务器密码登录成功、所有 SFTP 服务/输入法、Windows 10/11 桌面和 macOS 备份兼容性。已测转发参数不代表所有端到端转发场景通过。缺项见[对照表](PARITY.zh-CN.md)。

发行检查：允许列表打包、SHA256、解压到含空格路径重跑核心、同一批文件本机安装。报告/截图不进程序 ZIP，用户配置/密码/密钥/测试浏览器缓存不能打包。

此前 0.5 版本的真实 Codex 探测已通过：list_sessions → capture_history → read_history_page 成功读回人工测试标记。Codex 服务配置必须通过 env_vars 显式转发 MCP 凭据变量名；秘密值不进入命令参数。

## 0.6 新增验证

隔离 SSH 套件覆盖上传中断/重连/续传、下载中断/重连/续传及完整内容、正常取消后只获取缺失字节、损坏临时文件拒绝。-L/-R/-D 均实际转发字节，禁用关闭监听；覆盖端口冲突、释放后重试及后续 SSH 可用性。内置 trzsz-go 包装原生 SSH，通过 ConPTY 双向传输真实二进制和中文文件名。上传夹具显式使用 cmd，并检查命令执行产生的标记文件，避免依赖终端光标转义序列。主菜单结构、无 SSH 时命令状态、中英菜单标题和工具栏/窗口截图纳入桌面 smoke。

当前使用隔离 Windows OpenSSH。Linux/tmux、复杂目录 trzsz、协议取消时序、X11、所有 SFTP 服务仍需现场验收。通过在真实 SFTP 客户端中关闭可选能力，已验证无 posix-rename 的替换及成功后的备份清理；尚未注入回滚自身失败。0.5 的真实 Codex 网络探测保留为历史结果；未改动的 Codex 确定性测试仍运行。

SSH 夹具配置文件名包含空格，真实单/双跳、继承跳板和首跳代理通过应用的认证/启动通道验证；保留原生隐式 ProxyJump 拆分路径的失败复现。
