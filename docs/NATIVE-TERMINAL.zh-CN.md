# 原生终端架构

[English](NATIVE-TERMINAL.en.md) · [开发手册](DEVELOPMENT.zh-CN.md)

MyTerm 在微软原生终端控件外维护 WPF 工作台和独立的 SSH/SFTP/Codex 模块，这是唯一维护的渲染路线。用户数据格式及加密凭据与显示层独立。

## 模块职责

| 模块 | 职责 |
| --- | --- |
| `TerminalPane.Native.cs` | 视图/会话适配、有界输出队列、日志、查找、菜单和已接入的设置 |
| `NativeTerminalConnection.cs` | 将 `ITerminalConnection` 适配到 MyTerm ConPTY 进程管理 |
| `NativeTerminalInput.cs` | 应用快捷键、菜单和剪贴板；普通输入/输入法交给原生控件 |
| `NativeTerminalAutomation.cs` | 单一有界 MTA 工作线程，通过 UI Automation 读取真实屏幕/选择；不以去除 ANSI 的原始日志冒充屏幕 |
| `ConPtySession.cs` | 子进程、ConPTY 流、尺寸与生命周期 |
| `MainWindow` | 标签切换只改变可见性，保持视图挂载；SSH/SFTP/转发/Codex 独立 |

查找栏位于原生 HWND 上方独立的一行，避免覆盖窗口的显示层问题。查找使用微软原生缓冲搜索，支持跨屏幕物理折行的中文和 emoji 匹配；原生选择/复制保留逻辑折行。

## 依赖与升级

固定 `CI.Microsoft.Terminal.Wpf 1.25.260303002` 和 `Microsoft.Windows.Console.ConPTY 1.25.261109001`，哈希锁定于 `src/packages.lock.json`。WPF 包是社区重打包，并非完整产品化的微软嵌入 SDK。保留托管包装层；随包原生 DLL 由 MyTermWindows 使用固定的微软源码和 `native/` 扩展编译，并非微软签名。`native-engine-info.json` 记录源码提交及二进制 SHA256，许可证及声明随程序发布。

WPF 包 SHA256：`3e639a019607432552f8bb3385b51d065ff8cb19608d4c7e17528c9481a10545`。升级须重查来源/签名、API、输入/输入法、屏幕读取、退出和 SSH 链路。`build/check-native-boundary.ps1` 检查正式源码中的浏览器资源、实现引用及包依赖。

## 支持范围与边界

ANSI 色板、前景/背景、光标色/形状、选择背景、字体/字号、原生拖动/双击选择、关键词着色、自定义/共享回看估算和粗体亮色已经接入。选择/光标文字色仍禁用并解释，保留旧值。原生回看上限 32,700 行；更大的已保存值保持兼容，运行时取上限。非零共享预算以每格 16 字节加每行 256 字节估算，按所有原生窗格均分，不是应用进程内存硬上限；调小预算会丢弃最早内容。会话日志另外限制行数、文件及磁盘容量。

不另造 VT/文字排版引擎，不修改远端输出来伪造未支持的装饰效果。启用新设置前检查上游能力，待办统一记录于[后续开发清单](BACKLOG.zh-CN.md)。

## 验收

按[验证说明](VALIDATION.zh-CN.md)执行核心、原生组件、真实桌面 UI Automation/键盘及隔离真实 SSH 回归；最终解压包须验收。物理鼠标用例通过受保护的 SendInput 操作可见自有窗口，驱动失败须记录为失败，不能冒充应用验收通过。

截图不能作为界面验收依据，遵守[真实界面回归要求](UI-REGRESSION.zh-CN.md)。系统文件选择器、输入法候选窗、全部 DPI/显卡组合和真实 WSL Linux 会话须有明确实测记录。性能基准应使用可重复工作负载测量完整应用的整个进程树。

## 原生扩展构建

发布前执行 `./native/build.ps1`。固定 Microsoft Terminal 提交 `9ae724aa5b080aafbeea2bbf88db630b182cc802`，源码归档 SHA256 为 `bcb4be0484c76a34ee543a39a9aa3efc926c53c0c45b3f4f32e3a4018fa26706`；需要 VS 2022 C++、UWP 基础及 C++ 工具、ATL/Spectre、SDK 10.0.26100.0 和 Python。WinHTTP 不可用时可加 `-PythonDownloads`，仍使用 vcpkg 原始 HTTPS 地址及强制 SHA512 校验；上游下载不使用 GitHub token。

`native/MyTerm.Native.vcxproj` 只链接上游 HWND 控件、TerminalCore、渲染器和必要原生库，不构建 WinUI/UIHelpers，也不还原浏览器依赖。`native/apply.py` 先校验上游输入，再应用有限扩展。MyTerm 提供关键词属性和配置；解析、字形、排版、重排、选择及搜索仍由微软实现。写入/调整尺寸前恢复原始属性，不改变终端字节及解析器当前颜色状态。

Build/Publish 从 `tools/native-build/output` 复制扩展及来源文件。开发时若使用未扩展控件，不支持的配置会禁用；正式包必须通过自编译 DLL 哈希/API 及真实扩展交互验收，不能静默退回原组件。适配层读取固定托管包装的私有 `TerminalContainer.terminal` 字段，升级包装层必须重新检查此 ABI。

### 鼠标与 tmux 验收

原生 API 2 接管完整右键动作，禁止原生按下和应用松开各粘贴一次；读取剪贴板内容时保留原生选区。鼠标/选择/滚动/响铃选项通过真实界面立即应用。执行 `build/prepare-tmux-fixture.ps1` 准备固定版本的测试专用 tmux 3.7b（Cygwin 标为测试包）、libevent 和 ncurses，不随应用发行；需有 Cygwin script/zstd 和 Python。用例通过原始 PTY 字节桥运行，隔离 HOME/socket/配置，并针对 Cygwin 的 UTF-16 emoji 转换使用测试专用 U+D83D=2 宽度设置；不改用户 tmux 配置，也不能证明全部 Cygwin Unicode 组合通过。

最终解压包加完整交互 smoke 参数，分别串行运行 `--mouse-ui-test` 和 `--tmux-ui-test`。鼠标覆盖四种主题/语言、真实拖选、重复右键、准确的括号 Unicode 字节、两种选择方式、关闭自动复制/中键/缩放、菜单/回车、标准/快速/按页及应用鼠标/Shift 选择。tmux 须核对真实模式/滚动/光标变化，连续两次上翻页、下翻页和逐行导航后按独立已知记录核对复制内容，再输入真实 Shell 命令。画面未变、截图或属性正确不能算通过；保留重复粘贴复现。

选择使用微软已有单元格缓冲区和选择接口。全屏恢复只拼接占满整屏、非空白连续且属性相同的文字，出现可见窗格竖边框则限制为该窗格物理行，不另造渲染器或 VT 解析器。同样式无边框窗格、占满整屏的硬换行仍有歧义。特殊 Unicode 空白、实际音频设备响铃、触控板及完整输入法/DPI/GPU/多屏仍须另验。
