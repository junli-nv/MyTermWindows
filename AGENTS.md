# Development rules

- Use isolated loopback SSH servers and synthetic credentials for regression tests.
- Do not connect to saved user/customer SSH profiles or infrastructure as part of development or automated tests. Real-host authorization applies only to the specifically requested test; do not reuse it for later runs.
- Never put passwords, private keys, real connection inventories or private diagnostic output into source, scripts, command arguments, environment variables or release evidence.
- Preserve Chinese and English documentation and localization together.
- After application changes, validate the portable build, update the local installation and retain the stable desktop shortcut. Publish only to MyTermWindows when authorized. This Windows project evolves independently; do not inspect or synchronize other platform repositories without an explicit request.
- Keep existing GitHub releases and tags when publishing new versions. Delete them only after a new, explicit user request to delete; publication alone never authorizes cleanup.

## 中文

- 回归只使用隔离的本机 SSH 服务和合成凭据。
- 开发及自动测试不得连接已保存的真实用户/客户主机。真实主机授权只对明确要求的那一次测试有效，不得沿用。
- 不将密码、私钥、真实连接清单或私人诊断写入源码、脚本、命令参数、环境变量或发行验证材料。
- 中英文文档与界面资源同步维护。
- 应用修改验证后更新本机安装和固定快捷方式；只向已授权的 Windows 仓库发布。Windows 独立发展，未明确要求不得检查或同步其他平台仓库。
- 发布新版本须保留已有 GitHub Release 和标签；只有用户再次明确要求删除时才可删除，发布本身不构成清理授权。

- SSH multi-level jumping is mandatory. A passed config/probe is insufficient: reproduce the failure and validate published trzsz + ConPTY + helper terminal input/output over single/multi-hop routes. Follow the mandatory acceptance sections in docs/DEVELOPMENT.en.md and docs/DEVELOPMENT.zh-CN.md; do not declare unresolved failures complete.
- SSH 多级跳转为必需功能；配置/探测通过不能作为完成依据。须复现问题，并按中英文开发手册的强制验收章节验证正式终端路径、输入输出与多级链路；故障未解决不得宣布完成。

- Version policy: major.minor.patch; minor and patch are both 0..12. 1.0.12 → 1.1.0; 1.12.12 → 2.0.0. Stable releases start at 1.0.0; Windows versioning is independent.
- 版本规范：主版本.小版本.补丁版本，小版本和补丁号均最多 12；正式版从 1.0.0 开始，Windows 单独演进。

- Windows uses the Microsoft native terminal control. Do not reintroduce a browser renderer or build our own VT/text layout engine. Keep SSH/Codex independent; run final extracted native acceptance before installing. Preserve settings for unsupported native options, disable them with bilingual explanations, and never claim they work.
- Windows 使用微软原生终端控件，不再引入浏览器渲染器，也不自行实现 VT/文字排版引擎。SSH/Codex 保持独立；安装前验收最终解压包。原生控件未支持的设置保留旧值、禁用并提供中英文说明，不得宣称已支持。

- UI regressions must cover actual rendered state combinations, including selected/unfocused tabs and context popups, in both languages and both themes. Follow docs/UI-REGRESSION.en.md and docs/UI-REGRESSION.zh-CN.md. A correct Background property or an opening window alone is insufficient.
- 界面回归须覆盖真实渲染的状态组合，包括选中/失焦标签和右键弹出层、中英文及深浅色，按中英文 UI-REGRESSION 清单执行。背景属性正确或窗口能打开不足以证明界面正确。

- UI acceptance MUST use real mouse/keyboard or Windows UI Automation interactions with visible windows on an unlocked desktop. Screenshots, pixel counts, offscreen rendering, property assertions and direct handler calls cannot establish acceptance. Run GUI cases serially; assert actual effects and report untested items explicitly. Follow both UI-REGRESSION documents.
- 界面验收必须在未锁定桌面上通过真实鼠标/键盘或 Windows UI Automation 操作可见窗口。截图、像素计数、离屏渲染、属性断言和直接调用处理函数均不能作为验收通过的依据。GUI 用例串行执行，核对实际结果，明确记录未验证项目；遵守中英文 UI-REGRESSION 文档。

- The native terminal route is the sole maintained implementation. Remove retired browser code, browser-only dependencies, installers and build paths instead of retaining fallback branches. Keep TERM=xterm-256color: it is a terminal capability identifier, not an xterm.js dependency. Keep both language BACKLOG files current for deferred UX work.
- 原生终端是唯一维护路线。清理已退役的浏览器代码、专用依赖、安装器和构建路径，不保留后备分支。TERM=xterm-256color 是终端能力标识，须保留，并非 xterm.js 依赖。延期体验改进同步记录在中英文 BACKLOG 中。

- Keep current documentation aligned with supported behavior. Remove retired instructions instead of appending contradictory corrections. Run build/check-docs.ps1 and synchronize documentation in source, portable packages and the local installation.
- 当前文档必须符合实际支持范围。删除过期指引，不以追加相反说明代替清理。执行 build/check-docs.ps1，源码、便携包和本机安装的文档同步更新。

- tmux acceptance must compare every visible physical row against an independent tmux viewport/corpus before and after real scrolling/selection. Cover rapid PageUp/PageDown, arrows, normal/high-resolution Ctrl-held wheel without zoom, mouse on/off, focus roundtrips, detach/reattach, exact ordinary history and clipboard contents. Never inject timestamps or probe output during history navigation or accept unchanged scroll state. Use Windows' built-in sshd for loopback SSH/jump regressions; Cygwin may supply local tmux, not a substitute SSH daemon. A dedicated Linux node requires explicit authorization for that run. Run all GUI cases serially.
- tmux 验收须在真实滚动与选择前后，将全部可见物理行与独立的 tmux 视口/预设文本逐行核对，覆盖快速上下翻页、方向键、普通及高精度 Ctrl+滚轮不缩放、鼠标模式开关、焦点往返、分离/重连、普通历史全文和剪贴板。不得在历史导航时插入时间戳或探测输出，也不得把未发生滚动当成通过。本机 SSH/跳板回归使用 Windows 自带 sshd；Cygwin 只可提供本地 tmux，不得替代 SSH 服务。专用 Linux 节点须获得本次明确授权；GUI 用例串行执行。
