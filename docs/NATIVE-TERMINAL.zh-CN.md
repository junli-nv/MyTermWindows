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

查找栏位于原生 HWND 上方独立的一行，避免覆盖窗口的显示层问题。查找定位实际屏幕文字，跨物理折行的整段查询仍有限制；原生选择/复制保留逻辑折行。

## 依赖与升级

固定 `CI.Microsoft.Terminal.Wpf 1.25.260303002` 和 `Microsoft.Windows.Console.ConPTY 1.25.261109001`，哈希锁定于 `src/packages.lock.json`。WPF 包是社区重打包，并非完整产品化的微软嵌入 SDK。随包原生 DLL 已核对 Authenticode 签名者为 Microsoft Corporation，许可证及声明随程序发布。

WPF 包 SHA256：`3e639a019607432552f8bb3385b51d065ff8cb19608d4c7e17528c9481a10545`。升级须重查来源/签名、API、输入/输入法、屏幕读取、退出和 SSH 链路。`build/check-native-boundary.ps1` 检查正式源码中的浏览器资源、实现引用及包依赖。

## 支持范围与边界

ANSI 色板、前景/背景、光标色/形状、选择背景、字体/字号及原生拖动/双击选择已经接入。关键词着色、自定义/共享滚动预算、选择/光标文字色、粗体亮色及高级选择/备用屏滚动配置仍禁用并解释。保留旧配置值，但不得宣称生效。日志的行数/文件/保留容量与终端滚动预算是不同机制。

不另造 VT/文字排版引擎，不修改远端输出来伪造未支持的装饰效果。启用新设置前检查上游能力，待办统一记录于[后续开发清单](BACKLOG.zh-CN.md)。

## 验收

按[验证说明](VALIDATION.zh-CN.md)执行核心、原生组件、真实桌面 UI Automation/键盘及隔离真实 SSH 回归；最终解压包须验收。当前远程桌面下物理鼠标驱动不可靠，须报告真实输入方式，不能把 UIA 结果写成鼠标覆盖。

截图不能作为界面验收依据，遵守[真实界面回归要求](UI-REGRESSION.zh-CN.md)。系统文件选择器、输入法候选窗、全部 DPI/显卡组合和真实 WSL Linux 会话须有明确实测记录。性能基准应使用可重复工作负载测量完整应用的整个进程树。
