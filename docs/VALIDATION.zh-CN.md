# Windows 原生版本验证

[English](VALIDATION.en.md) · [真实界面回归要求](UI-REGRESSION.zh-CN.md)

当前架构使用微软原生终端控件和 ConPTY。运行环境为 Windows x64；便携包包含 .NET 运行时、原生依赖及 OpenSSH 客户端，无需另装 SSH 客户端。Codex CLI、Cygwin 和 WSL 发行版按需另行安装。

| 检查 | 用途与限制 |
| --- | --- |
| `--self-test` | 核心配置、原生依赖、认证、代理及协议组件检查 |
| `--smoke-test` | 隔离设置/会话的原生终端和 WPF 组件检查；不能代替真实界面操作 |
| `--smoke-test --interactive-ui --uia-input` | 在未锁定桌面上使用 Windows UI Automation 操作和真实键盘输入，操作菜单、设置分类、主题语言、标签右键/重命名、功能窗口、终端输入、查找和工具栏；逐步记录 `interactive-ui-result.txt`，失败返回非零；不使用截图验收 |
| `--ssh-integration <WindowsUser>` | 隔离回环 SSH 服务；正式认证/trzsz/ConPTY/跳板辅助程序、多级跳转、首跳代理、取消重连、SFTP/续传、转发及 Codex MCP 授权/额度 |

必须测试最终 ZIP 解压后的程序，路径包含空格。GUI 检查串行执行；真实界面操作要求桌面可交互，不能通过启用离屏渲染绕过。测试数据独立于真实配置，不得连接客户主机。

真实终端输出断言须匹配命令实际执行后的独立输出行，不能把输入回显当作执行成功。SSH 多跳必须覆盖一、二、三级跳板、别名及详细跳板库、不同身份和含空格路径。完整要求见[开发手册](DEVELOPMENT.zh-CN.md)。

验证 ZIP 保存各套件的文本结果与实际执行范围。只有结果明确通过的项目才可声明通过；系统文件选择器、输入法候选窗、所有 DPI/显卡组合、真实用户 Codex 登录以及本机未安装的 WSL 发行版必须如实列出覆盖边界。旧截图或旧版本结果不得替代本版回归。

真实界面套件还覆盖标签溢出/排序、分屏和指定目标广播、原生关键词/ANSI 优先级、中文 emoji 跨物理折行查找复制、回看淘汰、备用屏着色选择及延迟回看调整，并在合成 HOME 下通过实际键盘验证本机 Cygwin。截图/像素捕获代码已经删除。加上 `--performance-test`（保留所有交互 smoke 参数）可生成完整进程树内存、实际 Shell 回应及子进程清理报告。本机 Ctrl+逗号未送达测试窗口，已验证的设置快捷键为 Ctrl+Shift+P；独立鼠标套件覆盖真实选择/右键/滚轮；输入法、实际触控板及完整 DPI/GPU 仍未覆盖。

强制七套回归另含 `--mouse-ui-test` 和 `--tmux-ui-test`（保留完整交互 smoke 参数）。用 `build/prepare-tmux-fixture.ps1` 准备隔离工具，各自报告保留准确剪贴板/接收字节、鼠标四种主题/语言、真实 tmux 滚动/光标变化及有边框窗格的 Shift 选择。所有套件串行，同一程序目录下不可并发运行核心/测试工具用例。

tmux 套件须串行跑本地及正式流过滤路径，并取得 `PASS local and production-filter tmux matrix complete`。本次明确授权专用 Linux 节点时，传入 `--linux-tmux-profile <私有测试配置.json>` 并使用临时公钥；三级本机跳板仍用 Windows 自带 sshd。不得复用此前真实主机授权或提交外部配置/原始诊断。声明 Linux 专项验收通过须同时有直连及三级跳转逐行报告；未获本次授权时须列为未验证环境。

## 已记录的基线

2.0.3 的 WSL 启动问题已在 Windows 10 19045、WSL 3.0.1、WSL2 模式的 Ubuntu 24.04 上复现并验证。最终便携包解压程序通过 `--smoke-test --interactive-ui --uia-input --wsl-ui-test`：在中英文、深浅主题下实际操作菜单、默认主目录、指定发行版及含空格目录、WSL 作为 Ctrl+T 默认 Shell，核对真实键盘输入的执行输出并关闭自身终端客户端。用户也手动确认更新后的安装可用。这是 WSL 专项验收，不代表所有发行版或其他套件均已在该机器验证；发行验证材料不包含凭据或私人主机诊断。

2.0.4 最终解压包七项验收均通过。[发行验证包](https://github.com/junli-nv/MyTermWindows/releases/download/windows-v2.0.4/MyTermWindows-v2.0.4-validation.zip)记录了四组紧凑 Codex 底栏真实流程、原生/WPF 输入、标签关闭接替、进程树性能、鼠标、本地/正式过滤 tmux 及隔离 Windows SSH 单/多跳传输。Codex 元数据/登录采用合成 CLI，真实账号/模型请求不在该证据范围；环境缺口仍按上文记录。

后续纯文档更正不等于重新完成应用/界面验收。历史程序/验证 ZIP 及校验值保留原样；更正文档单独检查，并同步源码、本机/便携文档及有明确标识的文档更新包。
