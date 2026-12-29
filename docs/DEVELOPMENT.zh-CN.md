# Windows 开发指南

[English](DEVELOPMENT.en.md) · [使用说明](../README.zh-CN.md) · [后续开发](BACKLOG.zh-CN.md)

## 构建与替换

使用 Windows x64、.NET SDK 10；通过 `build/prepare-openssh-client.ps1` 准备固定版本的随包客户端。Windows 自带 sshd 仅为本机回环回归的前置条件。依赖固定在 `src/packages.lock.json`。

```powershell
./native/build.ps1
./build/prepare-openssh-client.ps1
./build/build-transfer-bridge.ps1
dotnet restore src/MyTerm.Windows.csproj --locked-mode -r win-x64
dotnet publish src/MyTerm.Windows.csproj -c Release -r win-x64 --self-contained true --no-restore -o dist/MyTermWindows-v2.1.0
./build/package-v2.1.0.ps1 -Phase App
Expand-Archive dist/MyTermWindows-v2.1.0-win-x64.zip "dist/Verified MyTerm 2.1.0"
./build/validate-v2.1.0.ps1 -OutputDirectory "dist/Verified MyTerm 2.1.0/MyTermWindows"
./build/validate-v2.1.0.ps1 -OutputDirectory "dist/Verified MyTerm 2.1.0/MyTermWindows" -Ssh
./build/package-v2.1.0.ps1 -Phase Evidence -EvidenceDirectory "dist/Verified MyTerm 2.1.0/MyTermWindows"
./build/install-local.ps1 -SourceDirectory "dist/Verified MyTerm 2.1.0/MyTermWindows"
./run.ps1
```

`build.ps1 -Publish` 构建候选包，优先使用 `tools/dotnet/dotnet.exe`。最终解压包完成验收后，再执行 `build/install-local.ps1 -SourceDirectory <解压目录>` 更新本机；安装暂存文件并保留上一版，固定快捷方式指向 `dist/MyTermWindows/MyTerm.Windows.exe`。正在运行的 SSH 会话不会被自动结束；AppData 配置独立于程序更新。

## 代码结构

WSL 启动命令必须让普通选项标记保持不带引号。Windows 10、WSL 3.0.1 下，`wsl.exe "--cd" "~"` 会被解释为 Linux 命令并以 127 退出，而 `wsl.exe --cd ~` 正常。`WslIntegration.CommandLine` 只为包含空白、引号或空值的参数转义；ConPtySession 仅在 WSL 分支使用它，SSH 及其他程序保留原有路径。参数数组解析正确不能证明 WSL 实际可用。

在已安装发行版、桌面未锁定的机器上，对最终解压程序执行 `--smoke-test --interactive-ui --uia-input --wsl-ui-test`。该专项使用隔离应用设置及真实菜单/键盘输入，核对默认主目录、指定发行版及含空格目录、WSL 作为 Ctrl+T 默认终端三种场景的实际终端输出，并覆盖中英文和深浅主题。`wsl-ui-result.txt` 必须包含四种状态及最终完成标记。机器没有 WSL 时应记录未验证，不能记为通过；真实外部机器须获得本次专项授权，不得将其凭据、连接清单或私人诊断放入发行验证材料。

| 模块 | 文件与约定 |
| --- | --- |
| 应用 | Program.cs、MainWindow.cs/XAML；辅助模式先于 WPF/控制台初始化 |
| 终端 | ConPtySession.cs、TerminalPane.Native.cs、NativeTerminalConnection.cs、NativeTerminalAutomation.cs；ConPTY + 微软原生控件 |
| 设置 | AppSettings.cs、SettingsWindow.cs、TerminalPreferences.cs；验证后原子保存 |
| 国际化 | L10n.cs、Locales/en*.json；中文原始字符串、英文覆盖资源、实时切换 |
| 连接 | Profiles.cs、ProfileDialog.cs、ConnectionLibraries.cs、SshNetworkOptions.cs；原生 OpenSSH 解析 |
| 认证 | SshCredentialStore.cs、SshAuthentication.cs；DPAPI 记录、认证的每会话本地管道 |
| SFTP | SftpClient.cs、SftpWindow.cs；独立 OpenSSH subsystem 上有界的 SFTP v3 |
| Codex | CodexConnectionWindow.cs、CodexIntegration.cs、CodexProxy.cs、CodexSocksProxy.cs；原生 CLI、仅子进程代理环境 |
| SSH MCP | CodexSshAssociation.cs、CodexExecutionPreferences.cs；单标签绑定、授权、分页、命令队列 |
| 日志 | SessionHistory.cs；有界后台写入、gzip、保留上限 |

保留 win-x64 发布和随包 ConPTY，不能只复制 EXE。创建 ConPTY 子进程前重置继承的重定向标准句柄。Build/Publish 均从 apphost 生成必需的 MyTerm.Askpass.exe。

ProxyCommand 要使用真实且正确引用的辅助路径；OpenSSH 不在这里展开 Windows 环境变量。LocalCommand 经 shell 展开，规则不同。详细跳板链使用私有临时配置别名，释放时清理。

## 安全与生命周期

密码、PAT、私钥内容、Codex 登录资料不能进入源码和发行包，也不能放入参数或诊断。密码按连接/账户/路由区分，采用 DPAPI CurrentUser 和受限 ACL。验证码与私钥口令不复用；保留原生主机指纹验证。

SSH MCP 使用每次接入独立的随机凭据及同用户管道。支持逐条审批或本次接入始终允许，均受额度和到期限制；文件传输始终单独审批。首次历史回看可选，后续可按明确任务请求历史。详见 [Codex 工作流](CODEX.zh-CN.md)。Windows OpenSSH 使用独立连接，不复用原终端连接或目录；同一 SSH 目标通常统一排队，仅同一有效后台接入内明确独立的任务可并用最多三个名额。

保留 SFTP 暂存、原子替换能力检查、协议边界、路径检查和递归不跟随链接。日志仍可能包含敏感终端输出，密码加密不代表日志也加密。

## 验证与发行

发布 EXE 的 --self-test 验证核心/原生行为，--smoke-test 需要交互桌面验证原生终端/界面组件。报告在 EXE 旁，使用独立测试目录。可选管理级 --ssh-integration <WindowsUser> 使用临时回环 sshd 和临时密钥，不改变系统 SSH 服务。范围见[验证记录](VALIDATION.zh-CN.md)。

新增中文 UI 字符串须补英文资源。用户数据、路径和终端原文保持不变。`build/check-locales.ps1` 只检查本仓库中的独立翻译资源，不依赖其他平台源码。

只发布到独立 MyTermWindows 仓库。发行包带齐 Locales、Transfer、Docs、辅助 EXE、原生 DLL、许可证；验证另打包并记录 SHA256。如实记录[验证范围](VALIDATION.zh-CN.md)。凭据和发布状态不进源码；所有者专用上传脚本也不上传。

Windows 跳板由 SshJumpProxy.cs 经认证辅助程序转接：正确引用原生参数，直接继承复制的二进制标准句柄，避免 OpenSSH 隐式 ProxyJump 拆分带空格的 -F 路径。子进程先挂起、绑定退出即终止的 Job，再恢复；保留原密码身份和首跳代理。

## SSH 跳板强制验收标准

SSH 必须支持多级跳转。不能仅凭配置解析、跳板机登录成功或连接探测通过就宣称修复/完成。必须复现报告的故障、保留失败回归，并用最终发布的便携程序验证正式启动路径：SshAuthentication → trzsz 流过滤器 → 单个 ConPTY → ProxyCommand 辅助程序 → 有序跳板链 → 目标终端。

覆盖单级、二级、三级跳转，包含原生别名路径和已保存的详细跳板机库、每跳独立身份、含空格的配置/安装路径。验证实际目标认证、终端输出与输入响应、重新连接、取消及子进程清理；保留主机密钥校验和首跳代理。测试失败必须调查、作出具体修正后重跑，不能降级检查或在报告的故障未解决时宣布完成。

优先使用隔离回环 SSH 服务器和合成凭据。客户主机只允许用于明确授权的那次测试，不能成为自动回归夹具。交付须准确记录实际测试内容、结果和未验证行为；发布匹配的源码/便携包/证据，安全替换本机程序，并同步维护中英文文档。
## Windows 独立开发与版本规范

MyTermWindows 是独立 Windows 项目。路线、配置/数据格式、发布与版本号各自发展；未经明确要求，不检查、同步或对齐其他平台仓库。构建所需翻译均保存在 src/Locales；build/check-locales.ps1 只读取本仓库，不导入其他项目。

正式版从 1.0.0 开始，采用“主版本.小版本.补丁版本”，小版本号与补丁号均为 0..12。1.0.12 后为 1.1.0，1.12.12 后为 2.0.0。构建会拒绝超出范围的版本；版本号不跟随任何其他平台。

默认本地 Shell、Cygwin 安装目录和可选 WSL 发行版保存在 AppSettings。复制会话须保留仅对子进程生效的 Cygwin 环境。存在 Cygwin 时用真实内嵌 Shell 回归。WSL 参数/配置测试不代表 Linux 会话已验证；须记录实际可用性，不自动安装发行版或修改系统默认设置。
主题回归须覆盖真实深浅色弹窗、跳板编辑、下拉/列表/滚动条/复选框及菜单操作。离屏渲染开关仅限非交互组件检查，真实界面与 SSH 桌面验收禁用此开关。交互终端标识在 TerminalEnvironment 统一处理，不改重定向探测；授权界面仅提供续期并清零，审批返回后必须重新检查授权。旧版完整 15 分钟/20 条默认组合一次迁移为 60 分钟/300 条；自定义设置和迁移后明确保存的旧值保留。

## 当前原生架构

参见[原生终端架构与验收](NATIVE-TERMINAL.zh-CN.md)。旧浏览器实现及其专用构建/基准路径已经移除。SSH/Codex 逻辑必须独立于渲染 API。

界面验收清单：[UI-REGRESSION.zh-CN.md](UI-REGRESSION.zh-CN.md)。界面缺陷修复须保留对应状态的失败回归，再验证修复。

## 真实界面回归是发布前必需项

界面修改必须在真实、未锁定的 Windows 桌面上，从用户入口用鼠标、键盘或 UI Automation 走到实际结果。截图正常不代表实际显示和交互正常，不能用截图、离屏渲染、像素计数或直接调用内部函数来宣布界面验收通过。现有 smoke/component 检查不能替代这一步。

严格执行[界面回归与验收要求](UI-REGRESSION.zh-CN.md)：中英文、深浅主题、全部菜单入口和受影响流程均须记录实际操作及断言。GUI 串行运行；确认操作的是测试进程；保留失败、未执行项及原因。只有最终解压包通过后才能替换安装和发布，未验证项目不得表述为已通过。

[Backlog / 后续开发事项](BACKLOG.zh-CN.md)

## 发行顺序

1. 执行 `build/check-native-boundary.ps1`、`build/check-docs.ps1` 与 `build/check-locales.ps1`，按锁文件恢复依赖，发布到干净的一次性目录。
2. 执行 `build/validate-v2.1.0.ps1 -OutputDirectory <目录>`，完成核心、原生组件和 UI Automation/键盘界面回归；另加 `-Ssh` 运行本机隔离 SSH 集成；仅获得当次明确授权后，才可另外指定 `-LinuxFixtureProfile <私有测试配置.json>` 增加 Linux tmux 验收。脚本拒绝过期/版本不符的程序；GUI 用例在未锁定的可见桌面上串行运行。
3. 使用 `build/package-v2.1.0.ps1 -PublishedDirectory <目录>` 打包，解压到含空格的路径，核对文件清单，再验收解压后的程序。保留每套检查的结果、实际输入方式、失败和未覆盖项。
4. 用 `build/install-local.ps1 -SourceDirectory <解压程序目录>` 安装已验证的包，检查固定目录与快捷方式，再向 Windows 仓库发布匹配的源码、便携包、验证材料和 SHA256。

`build.ps1 -Publish` 构建候选包，优先使用 `tools/dotnet/dotnet.exe`。最终解压包完成验收后，再执行 `build/install-local.ps1 -SourceDirectory <解压目录>` 更新本机；安装暂存文件并保留上一版，固定快捷方式指向 `dist/MyTermWindows/MyTerm.Windows.exe`。正在运行的 SSH 会话不会被自动结束；AppData 配置独立于程序更新。

原生编译步骤与边界见[原生架构文档](NATIVE-TERMINAL.zh-CN.md)。性能入口 `--smoke-test --interactive-ui --uia-input --performance-test` 测量完整进程树、真实 Shell 回应（含输入驱动的 280 毫秒等待）、后台输出时的响应和子进程清理，不等于首帧或按键到光子的延迟。

## 传输与管理界面回归

修改终端输入或 SSH 的每次发布，必须用可见原生终端，在直连与三级跳转回环链路实际执行 `trz` 上传、`tsz` 下载。操作真实 Windows 文件/保存目录选择器，核对完整二进制 SHA256，取消选择后再执行 Shell 命令。仅 ConPTY 传输或预设下载目录不能代替选择器验收。使用合成 HOME；等待传输结束返回提示符后再输入。

四种主题/语言组合须选择有数据的密码/密钥行，查看和隐藏合成密码、打开所选公钥、切换焦点并刷新。通过侧栏创建/移动/重命名/解散分组，核对持久化的连接身份和密码。最小窗口下操作 Codex 底栏各按钮；合成启动回调用于按钮路由，实际执行由 SSH/MCP 集成另验。真实账号登录/模型调用不在这些夹具范围内。

## 原生 HWND 与 WPF 输入边界

WPF 宿主可能在子 HWND 收到消息前处理导航键。NativeTerminalInput 只过滤实际获得焦点的终端 HWND，沿用 Windows TranslateMessage 与微软原生按键翻译，不手写替代 VT 序列。菜单、下拉框和拖动中的 WPF 鼠标捕获优先。父窗口 SC_KEYMENU 处理防止 F10/单独 Alt 进入隐藏 Win32 菜单循环，同时保留 Alt+Space 和 Alt+F4。保持 WM_SYSCHAR 原类型，改为 WM_CHAR 会重复发送 Alt 文本。

保留真实 SSH Tab 补全失败回归。原始接收器核对 Tab/Shift+Tab、方向、Home/End、Insert/Delete、PageUp/PageDown、Backspace/Esc/Enter、F1–F12、控制/编辑组合及 Alt 的准确字节、原生焦点和未进入 Win32 菜单模式，覆盖本地、SSH 直连与三级跳转。还须操作 WPF Tab 导航、弹层 Esc、应用快捷键、切标签、缩放、最小化恢复、后台输出同时向 WPF 输入 Unicode、取消 Alt+F4；已有分屏/广播、Cygwin、原生搜索着色、传输与子进程清理仍为必验。实际输入法候选窗口及完整跨屏 DPI/GPU 组合须另有环境，Unicode 注入不能代替输入法验收。

微软[消息循环互操作文档](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/sharing-message-loops-between-win32-and-wpf)说明了 filter/preprocess 边界。过滤器注册和父窗口钩子随窗格销毁解除；测试前后台窗格与 WPF 弹窗，不能通过全局强抢终端焦点掩盖问题。

GUI 驱动中止后须在 finally 中释放本次已注入的 Ctrl/Shift/Alt；新的按下/文字输入始终检查前台所有权。独立 MyTerm.UiaProbe 通过公开 CUIAutomation COM 接口读取真实可见文本；本机旧托管 GetVisibleRanges/GetText 路径会使客户端崩溃，这是测试客户端边界，不用截图替代验收。原生 SAFEARRAY 文本范围所有权同步采用上游平衡 COM 指针的方式。

原生 UIA SetFocus 必须实际执行；固定版本原提供程序仅返回 S_OK。限定扩展把请求交给 HWND 所属线程，验证提供程序身份、可见/启用/前台窗口并返回真实结果；驱动每次原生 UIA 聚焦后核对 GetFocus 是否为目标 HWND。转发必须用 SendMessageW，ANSI 转换会损坏中文/emoji。按键接收器保留进程句柄，核对准确结束标记字节、实际退出码和随后执行的 Shell 回应，不能仅凭可能被刷新覆盖的进程结束提示行判断。

## 内嵌 SFTP、分组拖放与诊断

SFTP 使用独立右侧 Grid 列中的 UserControl，不嵌套或重设 Window 父级，也不覆盖原生 HWND 空域。按活动 SessionTab.Id 缓存面板，保留独立不可变 SSH 链路快照，由活动分屏/标签控制可见性。始终显示标题和端点，本地/Codex 标签显示提示。切换标签保留各自连接；SFTP × 断开/释放所有缓存面板，忙碌时先确认取消，SSH 继续运行；关闭某个关联 SSH 会话只取消/释放其面板。对话框及选择器以 Window.GetWindow(panel) 为 Owner。三级回环 SSH 验收同配置不同 OSC 7 目录、实际列表、切换、确认关闭后重连及分别关闭。

分组移动通过真实 OLE 拖放，从连接行拖至组标题/组内成员或明确的移出区域；只接受本窗口私有格式和现有连接 ID。保留 ID、链路字段和凭据，使用已有存储保存。四种主题/语言组合均通过真实鼠标按下、移动、释放后核对保存结果，覆盖移入与移出。异常 finally 只释放自己注入的按下；不得向外部前台进程注入文字或新按下。保留键盘可达的分组管理。

帮助只包含诊断、关于；文档随包提供，移除启动菜单。退出 MyTerm 放在配置中，不在会话里提供含糊的退出。工具栏独立提供 Codex 执行授权。

诊断默认关闭，开始后最多 15 分钟、内存环形队列最新 5000 条，可标记问题时间、停止并通过真实保存对话框导出。关闭诊断窗口继续记录，退出程序清空。只允许强类型元数据：应用/系统/运行时/原生能力、匿名会话 ID/类型、尺寸/焦点/滚动、字节数及 MCP 请求/响应/错误事件。不采集命令、终端正文、令牌、主机名、路径、异常正文、用户文件或配置。仅导出 diagnostic.json 和中英文摘要，不自动上传或推定原因。验收停止/过期/淘汰/清除和真实 GUI 导出；执行合成私密标记并确认标记与用户路径未进入包。空记录或单次正常不能证明间歇故障已解决。

## 原生文件拖放验收

在每个实际 SSH 终端 HWND 上通过 OleInitialize/RegisterDragDrop 注册 OLE IDropTarget，销毁窗格前注销并平衡 OLE 初始化。WPF 路由 Drop 不能跨原生 HWND 空域。仅接受 CF_HDROP/HGLOBAL，限制项目数/路径长度，释放 STGMEDIUM，只返回 Copy 以保留源文件。OLE 回调后再调度上传，与右键上传共享验证/确认逻辑；本地/Codex 不走此路径。辅助程序识别拖入路径期间暂停键盘写入，上传路径不得广播到其他会话。

使用独立受控 WPF 进程作为文件来源，读取其明确公开的 HWND 并核对进程归属。真实鼠标按下/移动/释放到可见原生终端，不得直接调用 Drop/上传处理函数。合成来源窗口放在测试工作区范围内，避开无关前台应用。OLE 返回可能晚于确认框，应先操作可见确认框再等待来源 Copy 结果。两种语言/主题均验证取消及之后真实 Shell 输入输出；直连和三级跳转传送文件及嵌套 Unicode 目录，核对完整二进制 SHA256 并确认源文件保留。最终包证据/安装门禁要求三级拖放哈希完成标记。不支持非文件虚拟附件和网络路径。

接口约定：[RegisterDragDrop](https://learn.microsoft.com/en-us/windows/win32/api/ole2/nf-ole2-registerdragdrop)、[IDropTarget](https://learn.microsoft.com/en-us/windows/win32/api/oleidl/nn-oleidl-idroptarget)。

## SFTP 目录切换状态回归

在隔离三级 SSH 上，四种主题/语言组合实际操作进入子目录、上级/Backspace、路径栏前往/Enter、空目录、错误路径和 F5。SftpClient.RequestDelayForCheck 只在明确的隔离 SSH 集成进程中给真实请求加入有界延迟，不替换服务器响应、不影响正常会话。新列表完整到达前保留旧行，等待时仍通过实际操作选择行。断言须规范末尾斜线，Windows SFTP 可返回等价路径写法。目录提交后应等目标行容器可见且完成布局再点击，ItemsSource 到达早于 WPF 行容器生成。UIA 点前往前须等完整按键文本进入 WPF 编辑框，Invoke 可能赶在队列字符处理前执行。

保留 sftp-navigation-before-v1.2.5.txt 的失败复现：导航禁用列表，实际 ListBoxChrome 的 BackgroundOverlay 为 #FFF4F4F4；系统 Chrome 会在主题 Background 之外绘制禁用层。SFTP 因此使用独立 Border/ScrollViewer 模板，也不因一次请求禁用整张列表。保留 GridView 表头、横向滚动、主题资源和断开语义。模板/属性检查仅辅助定位，验收仍须可见窗口中的实际 UIA/鼠标/键盘导航及真实服务器/列表结果，不能仅凭截图、像素计数或背景属性通过。最终报告须包含四种组合完成标记，发布证据保留失败复现。


## 会话入口、逐级跳板与 SFTP 操作

保持紧凑原生工作台：左会话树、中央终端、右 SFTP 栏，统一小控件、选中/失焦行和弹出菜单主题资源。界面配色与终端预设独立，保留工具栏显示偏好。

标签右键提供保留输出和会话配置。历史必须读取被点击标签的活动窗格，只显示对应日志 ID（含轮换/重连前的日志），不得自动开启记录。SSH 编辑保存用于新建/重连，现有连接及 SFTP 在重连前仍保持原路由；重连读取最新保存配置并释放旧 SFTP。

连接编辑器直接逐级建立详细链路，可选跳板库。复制的跳板元数据为当前路由依据，不能被后续库修改悄悄替换。各级密码暂存内存，未保存检查连接可使用；只有外层连接保存后才加密持久化，取消不写凭据。高级别名路径与详细列表二选一。

SFTP 文件操作集中在右键菜单，保留“更多操作”入口。删除须明确确认永久递归删除，可取消并报告部分失败；预扫描 LSTAT 与规范目录校验拒绝根目录和已检测变化，限制层级/数量，不遍历符号链接。Windows 目录链接在 REMOVE 失败后可能需要 RMDIR，仅在重新 LSTAT 仍为链接时使用此兼容处理。SFTP v3 不提供对恶意并发路径替换的原子不跟随操作，不得宣称已有此保障。取消无法恢复已删除内容。× 断开所有缓存 SFTP 子系统，忙碌时先确认；单纯切换标签仍保留连接。

强制用例：中英文、深浅色下通过可见编辑器逐级输入三级链路，编辑/排序/移除并取消外层，再以所得链路走真实终端。右键其他标签打开历史/配置，核对输出范围和运行中会话不变。右键真实 SFTP 行，先拒绝后确认删除含 Unicode 的嵌套目录；一次删除已确认后停止，再重试。协议测试须覆盖拒绝根目录、预取消、树外符号链接及目标内容保留。操作中关闭分别选否/是，重新打开须未连接，显式重连并保留其他 SSH。使用真实 UIA 滚动/选择或鼠标，不直接调用处理函数；打包/安装前 session-access-result.txt、sftp-delete-result.txt 须包含四种组合完成标记。


## 多标签资源回归

终端输出仅在队列有数据时唤醒有界的 16 ms 批处理，空闲窗格停止输出定时器；字节/字符转换复用共享池缓冲区，归还时清理，磁盘日志独立持有副本。一个 120 ms 维护定时器只检查可见的关键词视口，不逐个轮询隐藏标签；窗格加入/移除时重分配原生回看预算。无关设置不重复应用相同终端主题。匿名管道阻塞读取和进程退出等待使用独立长任务，不占用输入/UI 延续需要的共享线程池。关闭窗格在 UI 线程释放输入钩子、扩展与进程后，显式释放原生 HwndHost；不得通过裁剪工作集或强制 GC 制造较低数字。

同机可见窗口工作负载比较 1/5/10/20 标签的主进程与完整进程树私有内存/工作集、3 秒空闲 CPU（单核百分比）、托管分配、实际命令回显、后台输出时前台响应；关闭 19 个标签，须只剩一个原有终端 HWND，退出应用后所属子进程为零。CPU 短采样存在量化误差，托管分配不等于常驻内存，共享回看估算也不是进程总内存上限。保留 performance-before-v1.2.6.json 和最终 performance-result.json。便携包面向 Windows x64，不再打包未使用的 ARM64 控制台宿主，不宣称 ARM64 模拟运行已验收；仍包含完整 .NET/WPF 运行时以保证独立运行。


跨进程拖放验收须先由来源进程确认收到真实鼠标选择，再执行拖动；绝对位置移动与按下放在同一 SendInput 批次，避免 RDP 桌面上独立定位被覆盖。来源窗口必须实际覆盖命中点，保留进程所有权防护，随后仍须核对真实 OLE Copy、确认和目标哈希。来源未收到按下只能记为驱动失败，不得算上传通过，也不能改为直接调用 Drop。


原生查找栏展开后须先完成布局，再将焦点交给查询框；回归等待实际 HWND 焦点离开终端，并核对完整 Unicode 查询进入编辑框后才按 Enter，再验证原生跨行查找/复制和返回真实 Shell 命令。查询误发到 Shell 不得算通过。

### 鼠标与 tmux 验收

原生 API 2 接管完整右键动作，禁止原生按下和应用松开各粘贴一次；读取剪贴板内容时保留原生选区。鼠标/选择/滚动/响铃选项通过真实界面立即应用。执行 `build/prepare-tmux-fixture.ps1` 准备固定版本的测试专用 tmux 3.7b（Cygwin 标为测试包）、libevent 和 ncurses，不随应用发行；需有 Cygwin script/zstd 和 Python。用例通过原始 PTY 字节桥运行，隔离 HOME/socket/配置，并针对 Cygwin 的 UTF-16 emoji 转换使用测试专用 U+D83D=2 宽度设置；不改用户 tmux 配置，也不能证明全部 Cygwin Unicode 组合通过。

最终解压包加完整交互 smoke 参数，分别串行运行 `--mouse-ui-test` 和 `--tmux-ui-test`。鼠标覆盖四种主题/语言、真实拖选、重复右键、准确的括号 Unicode 字节、两种选择方式、关闭自动复制/中键/缩放、菜单/回车、标准/快速/按页及应用鼠标/Shift 选择。tmux 须核对真实模式/滚动/光标变化，连续两次上翻页、下翻页和逐行导航后按独立已知记录核对复制内容，再输入真实 Shell 命令。画面未变、截图或属性正确不能算通过；保留重复粘贴复现。

选择使用微软已有单元格缓冲区和选择接口。全屏恢复只拼接占满整屏、非空白连续且属性相同的文字，出现可见窗格竖边框则限制为该窗格物理行，不另造渲染器或 VT 解析器。同样式无边框窗格、占满整屏的硬换行仍有歧义。特殊 Unicode 空白、实际音频设备响铃、触控板及完整输入法/DPI/GPU/多屏仍须另验。

### tmux 历史完整性与单层 ConPTY

远程终端的唯一维护路径为：微软原生控件 → 上游 trzsz 流过滤器 → 单个私有微软 ConPTY → Windows OpenSSH。项目编译的 `Transfer/MyTerm.Trzsz.exe` 通过仅当前用户可访问的管道使用 trzsz-go 1.2.1 公开过滤 API，自身不创建 PTY。用 `build/build-transfer-bridge.ps1` 构建，保留固定 Go 元数据、go.mod/go.sum 及源码/二进制散列。不得恢复 trzsz CLI 嵌套旧系统 ConPTY 的启动方式：本次在 Windows Server 2022 路径复现了备用屏切换丢失、污染普通历史。过滤器只处理传输，VT 解析和文字排版始终由微软控件负责。

Windows 用 Ctrl+加号、Ctrl+减号和 Ctrl+0 调整字号。滚轮及按住 Ctrl 的高精度滚轮事件只滚动。旧鼠标缩放值保留、控件禁用并解释原因。焦点反馈与终端能力应答不得触发“输入时滚到底部”；该策略只适用于真实键入/粘贴。UIA 采用排他终点时仍须能读取备用屏最右下角的字符。

最终解压包须串行执行本地及正式过滤路径的 tmux 矩阵。通过独立进程 COM UIA 读取**全部可见物理行**，在选择前后与独立捕获的 tmux 视口逐行核对。`capture-pane -M` 读取的是后备网格，不是已上翻的 copy 视口；必须结合真实 `scroll_position`、窗格高度和明确的起止偏移。tmux 3.2a 不支持 `-M`，以相同偏移读取该测试中保持不变的基础网格；该比较期间不允许窗格输出或改变尺寸。先确认真实 tmux 状态栏时钟已渲染，再在导航前关闭状态栏，通过测试绑定 `bind-key [ copy-mode -H` 隐藏复制位置浮层，不得在比较时过滤意外文字。剪贴板须与预设的中英文/emoji 长逻辑行核对，选择前后滚动与光标位置须不变。覆盖连续/快速上下翻页、方向键、鼠标模式开关、按 Ctrl 的 ±120 与 ±30 滚轮、焦点切出/切回、真实 Ctrl+B d、预设普通 shell 历史全文、点击历史不跳底、重连及分屏选择。历史导航中不输出时间戳、就绪标记或刷新命令；画面不变或仅匹配剪贴板片段不能通过。

本机 SSH 服务和三级跳板须用 Windows 自带 sshd。Cygwin 只提供本地 tmux。Linux tmux 使用隔离 Linux 环境或本次明确授权的专用节点；主机说明放在私有外部测试配置中，使用临时公钥和独立 tmux socket/home，不公开节点地址、凭据或原始诊断。一次性初始化只在可见认证窗口输入密码，不将密码写入脚本、参数、环境或验收材料；验收后移除带测试标记的临时授权公钥。真实触控板硬件、未执行的远程系统/tmux 版本及 DPI/GPU 组合仍须明确标为未验证。

取消复制模式时尊重 tmux escape-time：发送一次真实 Escape、等待并读取实际 pane_in_mode，仍有需要才再发送。旧 tmux 可能把连续 Escape 合成 Meta 键，不应在 Ctrl+B 前盲发两次。须验证从复制模式直接 Ctrl+B d 分离。

传输取消还须在合成上传已写出非空目标分片后，实际按 Ctrl+C，核对 shell 恢复、文件仍未完整且保留已写部分，并覆盖 Windows sshd 直连/三级跳转。过滤器位于 ConPTY 解码之前，收到的是 Win32 按键记录；不得为此自写 VT/按键解析器或新增控制台。通过仅当前用户可访问的元数据管道发出明确取消命令，调用上游 StopTransferringFiles(false)，保留普通原生按键编码和用户配置的复制快捷键。保留 trzsz-interrupt-before-v1.2.8.txt。本次验收后用 build/cleanup-linux-fixture.ps1 只撤销完整匹配的临时 Linux 授权公钥；测试说明和密钥不进入源码或验收材料。

视口核对使用独立、带超时、明确重定向输入的单条非 PTY SSH 查询连接，走同一本次授权的直连/跳板路线。帧标记只能留在独立查询管道，不能进入显示终端；不要每次查询状态都重新登录整条跳板链，也不要继承 GUI 进程的空标准输入。用户按键、传输取消和视口断言仍通过真实原生终端；不能用查询重试替代失败的实际操作。

## 随包 OpenSSH 客户端

直接调用 dotnet 构建前运行 `build/prepare-openssh-client.ps1`。`build/openssh-client.json` 固定官方 ZIP 及各文件 SHA256；工具目录的客户端输出复制到构建、发行、便携包和安装的 `OpenSSH` 子目录。保留 libcrypto、PKCS#11/安全密钥辅助程序和上游 LICENSE/NOTICE。官方 Windows ZIP 标为 10.4.0.0p1-Preview，来源信息如实保留，不将依赖伪称为稳定版。微软签名程序保持原样再分发；不运行服务安装器，不附带 sshd 或 agent 服务。`build/verify-openssh-client.ps1` 对验收、解压和安装的文件逐一校验。

正式客户端统一通过 SshTools 解析绝对路径，包括跳板辅助程序、SFTP、端口转发和 Codex SSH 关联，不保留系统/PATH 后备。TerminalEnvironment 只为终端子进程添加随包 OpenSSH/Transfer 路径；核心验收在不含系统 OpenSSH 的 PATH 下启动真实 cmd，核对按名称执行 SSH/SFTP/SCP 的输出，父进程 PATH 不变。SFTP 界面继续在随包 ssh 上使用现有有界协议实现，同时附带 sftp/scp 命令行工具。默认配置继续使用用户 .ssh 目录，保留每连接 -F 覆盖及私有临时跳板配置；不向 OpenSSH 目录复制用户数据，不修改系统 PATH、用户配置/known_hosts 或 Windows SSH 服务。agent 身份可选用系统已有的 ssh-agent；直接密钥/密码登录不依赖 agent 服务。

核心检查核对全部文件哈希，并在隔离 PATH 中启动 SSH/SFTP/SCP。最终验收还须通过真实隔离 Windows sshd 验证随包客户端直连/多跳终端、端口转发、SFTP 操作/续传、trzsz 与拖放，并串行验证本地及正式过滤路径 tmux。测试机为运行回环服务仍保留系统 SSH 组件；通过绝对路径、依赖闭包及子进程 PATH 隔离核查独立性，不冒称已在卸载系统组件的干净虚拟机验收。不得为此删除/改名系统文件。专用 Linux 额外验收须重新获得当次明确授权，不复用此前真实主机。

## Codex 2 验收

完整最终包验收前，先跑 `--ssh-integration --ssh-codex2-test <WindowsUser>` 和 `--ssh-integration --ssh-codex2-ui-test <WindowsUser>`。均使用 Windows 自带 sshd 隔离链路，不连接已保存主机或真实 Codex 账号；元数据/登录 CLI 夹具不得发起模型轮次。核对真实 SSH 全部输出、拒绝跳页、未读保留分页阻止继续、超时/截断后独立查询恢复、同目标排队与独立授权、续期取消及剩余有效期、文件单独审批、递归 Unicode/二进制内容与重试。可见界面须在深浅色及中英文四组实际操作菜单、登录终端、对话创建/改名/恢复、单次/始终/拒绝、模式切换、详情、取消、设置及传输确认。最终证据包括 codex2-ui-result.txt，不得直接调用处理函数或只核对属性。

发布源码和新资产时保留此前 GitHub Release 和标签；只有用户再次明确要求删除时才清理。

## 关闭标签不得露出欢迎界面

完整矩阵前先跑 `--smoke-test --interactive-ui --uia-input --tab-close-ui-test`。关闭当前标签须先显示并布局接替原生 HWND，再销毁旧 HWND；先显示目标窗格再隐藏其他窗格，关闭后台标签不重建或隐藏当前视口。关闭分屏须先扩展保留窗格再释放旧窗口。已用真实输入复现旧顺序中旧 HWND 先销毁、接替窗口后 SHOW，保留 build/tab-close-before-v2.0.0.txt。四组主题语言回归核对真实 Windows SHOW/HIDE/DESTROY 顺序、标题按钮和快捷键关闭、保留 HWND、独立生成的实际可见终端文本及继续输入。不得使用截图或只核对背景属性；最终材料包括 tab-close-result.txt。

物理按钮测试在有界时间内等待同一次鼠标按下的回执再释放，不重复点击碰运气，不以 SendInput 成功当通过。保留前台及物理位置保护，并检查刷新实际替换了 ItemsSource，而非只检查未变化的非空列表。

已加载文字须在相关依赖属性变化时同步翻译，保留绑定及用户文字排除，Unloaded 注销观察。不得恢复定时遍历翻译：显示/隐藏密码的中文标题延迟变成较长英文，使真实按下时刷新按钮移到光标外。保留 build/runtime-localization-before-v2.0.0.txt、原物理点击和 ItemsSource 实际变化断言。输入来源观察只记坐标及来源，按键日志不记具体键名。Codex 配置页接口/注册/登录按钮也须覆盖四种主题语言，并等到新的健康检查时间，不可用旧成功状态冒充本次通过。

## 文档维护与暂缓事项

[当前状态与暂缓事项](BACKLOG.zh-CN.md)分别记录已实现行为、暂缓改进和未验证环境。按用户当前安排，后续功能没有排期，遇到具体问题或明确需求后再评估；必要回归和已支持功能的故障修复仍须执行。

纯文档更正应在原位置同步中英文，执行 build/check-docs.ps1 并核对同步文件哈希。更新本机及便携文档；需要保留既有验收包时，另外分发有明确标识的文档更新包。历史程序/验证包保持原始字节，不冒充新一轮 GUI 验收，也不悄悄更改已发布校验值。文字更正不要求应用升版本，也不代表开始开发后续功能。

默认保留 Release 和标签。用户当次明确要求清理旧 Release，只授权该次清理；标签须有对应明确范围，后续发布不得自动删除。

终端自动焦点：新建本地/SSH/Codex、创建分屏、重连、标签切换/关闭及菜单/设置/SFTP 返回后，必须不预先点击终端或对终端调用 UIA SetFocus，直接用真实键盘输入并核对执行结果。保留 build/focus-before-v2.0.2.txt 和 focus-result.txt。四种主题语言覆盖同一输入批次 Ctrl+T 后立即文字、快速新建/切回前标签/输入及后台标签关闭；核对目标窗格独立执行输出，不把输入回显当成功。可见 WPF 编辑框正在输入时初始化另一个真实原生终端，核对后续文字和焦点未被抢走。执行排队请求时重查选中窗格、就绪、窗口和编辑控件；主动/就绪请求在布局后的 Loaded 优先级处理，被动激活返回等待 WPF 焦点恢复。不使用周期性强制聚焦；销毁时取消排队操作并注销窗口事件。

## 独立本地终端配置与会话结束

LocalTerminalOptions/LocalTerminalProfiles 为五类本地 Shell 分别保存程序、原始自定义参数和工作目录。旧 LocalDirectory 只在尚未保存结构化配置时作兼容回退。WSL 的 LinuxDirectory 与 Windows 进程工作目录独立；自定义参数完整替代自动参数。复制、分屏、重新打开必须保留 RawArguments，SSH/Codex 不使用这一本地覆盖。测试启动以未保存快照打开有归属的原生终端对话框，不保存设置或应用历史日志。

执行 `--smoke-test --interactive-ui --uia-input --local-terminal-ui-test`，实际操作各配置页、原生测试窗口、保存/重开/取消以及本地 EOF、R 和分屏行为；`--session-exit-ui-test` 可单独检查退出交互。四种主题语言状态均须验证。测试进程临时选择英文键盘布局以稳定输入命令，结束后恢复原布局，这不构成输入法候选窗验收。Cygwin EOF 夹具使用隔离 HOME，不加载用户启动/退出脚本，因为 Shell 的退出脚本可以独立清屏。失败日志留在私人开发输出，不把任意屏幕文本或按键捕获打入发行材料。

默认保留结束会话的输出。重新按下 Ctrl+D 只关闭已结束窗格，最后一个窗格关闭时关闭标签；第一次按住按键的重复事件不得误关。运行中的 Ctrl+D 仍交给原生 Shell。R/r 只重连或重开当前可操作的结束窗格，普通按钮焦点下也有效；编辑框、菜单、SFTP、模态窗口和非活动窗格不得拦截。等待认证前即阻止并发重连，完成后重查窗格身份。标签右键和状态栏提供明确入口，已有明确的自动关闭偏好保留。

本机 SSH 套件还须用 Windows 内置 sshd 与隔离 Cygwin Bash，在直连和三级跳板下真实发送 Ctrl+D 与连续 R；可用 `--ssh-integration --ssh-exit-ui-test <Windows用户>` 专项执行。不得使用 Cygwin sshd 或已保存的用户主机。鼠标触发启动时须保留待执行的焦点意图，等真实左键释放后一次处理；不轮询、不抢编辑框焦点，销毁时注销一次性消息监听。

开发者直接执行 `dotnet build` 输出可能需要仓库内 .NET 10 运行时。验收使用自带运行时的 publish/最终解压包，不能在缺失框架的启动对话框上无期限等待。

## 拖选优先验收

旧配置缺失时默认关闭，独立保存，不改变文本选择方式和自动复制。使用微软原生选择和 VT 编码；需要原生 API 3，不可用时禁用、保留已保存值，并给出中英文说明。

用真实鼠标和独立原始接收端覆盖 1000/1002/1003 协议、普通/备用屏幕、中英文和深浅色。核对正向/反向精确选区和剪贴板；本地选择不能向远端发送按下/拖动/松开；小幅抖动只发送一对点击，滚轮不变；覆盖 Shift 和关闭自动复制。切换缓冲区、失焦或丢失捕获时取消待定/进行中的手势，不能复制旧选区。专项 --mouse-ui-test --preferred-drag-ui-test 仍须带隔离交互 smoke/UIA 参数，最终鼠标报告须有四个状态的 PASS preferred drag walkthrough complete 标记。

真实 tmux 中实际上下翻页后，不按 Shift 拖选；逐行核对全部可见物理行与独立视口，滚动位置和复制光标不得改变。保留默认关闭、Shift、剪贴板、普通历史及分离重连矩阵。截图和直接调用事件处理函数不能代替验收。

### 合成文本与测试工具就绪信号

回归现场确认：原生输入记录中的 SSH 测试路径完整，Windows Shell 却少收到一个重复字符。没有扫描码的合成 VK_PACKET 文本只生成了按下，没有对应松开；原生控制台队列可合并相同的按下记录。Win32 输入模式下须通过微软原生编码器补齐这类合成字符的配对，保留普通物理键和 VT 模式，不得用延时、重发命令或自写 VT 编码掩盖。

使用隔离 Windows 用户重复运行 --ssh-integration --ssh-keyboard-test，覆盖直连/三级跳板启动、重复字母/数字/Unicode 的精确回显、Tab、原始接收字节和重连后输出。测试专用失败快照保存实际输入、终端文本和焦点；含私人机器诊断的原始文件不能放入公开证据，只记录合成场景摘要。

文件拖放测试工具须先写完并关闭唯一临时文件，再原子改名发布 HWND、结果和错误信号；WriteAllText 尚未结束时的文件存在不等于就绪。继续核对真实跨进程 OLE 拖放结果和传输文件哈希。

## SSH 密码与 Codex 恢复验收（2.0.6）

使用隔离 Windows 自带 sshd 与内存随机凭据。跨账号密码测试通过本次创建的按需 SYSTEM 计划任务运行 sshd，限时十五分钟；验收须核对进程退出、任务删除及临时账号/配置文件清理。密码不得进入参数、环境变量、脚本或发行材料。真实可见界面覆盖中英文、深浅色：直连/三级跳板下拒绝密钥后只在同一标签回退密码一次，取消密码更正保留原记录，成功记住新密码原位更新单一记录，随后自动复用。仅 OpenSSH 私有客户端诊断流可触发回退，远端输出不得作为依据。

Codex 验收覆盖旧 1/60/3600 秒配置迁移、离线默认值、仅本次启动覆盖与本地启动隔离、软提醒后真实非零退出、单条更短上限、读完保留分页后独立恢复、用户停止/恢复、独立传输时限及授权到期。不完整结果保持不完整，不得宣称远端进程已被终止。可见 GUI 用例串行运行。

## Codex 2.1 后台接入验收

使用模拟 CLI 与隔离的 Windows sshd 验证正式命令/传输路径。--ssh-integration --ssh-codex2-test <WindowsUser> 覆盖私有后台回传、回执未确认恢复、续期、问题、独立任务、最后一次额度后的传输回执找回、准确跳过元数据与退出码分类。POSIX 日志包装通过本机 Cygwin Bash 对独立标准输出/错误语料执行；Cygwin 不替代 Windows sshd。

使用实际兼容的 Codex CLI 运行 --self-test --codex-background-real-check，使用空的独立 CODEX_HOME 和合成对话。只请求元数据及 mcpServer/tool/call(list_sessions)，绝不调用 turn/start 或模型；须证明续期后真实 MCP 仍绑定原接入。换 App Server 恢复线程前须等待元数据写进程退出。该检查不代表真实模型完成通知已通过。

--codex-agent-ui-test 和 --codex-jobs-uia-test 通过可见窗口的实际 UI Automation 单独覆盖新控件，不替代保留的物理鼠标页脚、拖放、鼠标与 tmux 矩阵。最终打包/安装要求四种状态的 Agent/任务标记、真实后台元数据和实连协议结果。GUI 串行执行，失败输入来源记录仅私下保留，不放进发行证据。

在真实独立 SSH 任务结束时人为延迟完成回执确认，验证最后一条结果在前序分页已确认后允许继续独立工作。同一接入的完成通知须串行到确认并提交游标为止，命令执行仍可并行；仅 Socket 写入成功不能推进已送达状态。保留已复现的失败竞态及 --ssh-background-test 专项用例。
