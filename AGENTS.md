# Development rules

- Use isolated loopback SSH servers and synthetic credentials for regression tests.
- Do not connect to saved user/customer SSH profiles or infrastructure as part of development or automated tests. Real-host authorization applies only to the specifically requested test; do not reuse it for later runs.
- Never put passwords, private keys, real connection inventories or private diagnostic output into source, scripts, command arguments, environment variables or release evidence.
- Preserve Chinese and English documentation and localization together.
- After application changes, validate the portable build, update the local installation and retain the stable desktop shortcut. Publish only to MyTermWindows when authorized. This Windows project evolves independently; do not inspect or synchronize other platform repositories without an explicit request.

## 中文

- 回归只使用隔离的本机 SSH 服务和合成凭据。
- 开发及自动测试不得连接已保存的真实用户/客户主机。真实主机授权只对明确要求的那一次测试有效，不得沿用。
- 不将密码、私钥、真实连接清单或私人诊断写入源码、脚本、命令参数、环境变量或发行验证材料。
- 中英文文档与界面资源同步维护。
- 应用修改验证后更新本机安装和固定快捷方式；只向已授权的 Windows 仓库发布。Windows 独立发展，未明确要求不得检查或同步其他平台仓库。

- SSH multi-level jumping is mandatory. A passed config/probe is insufficient: reproduce the failure and validate published trzsz + ConPTY + helper terminal input/output over single/multi-hop routes. Follow the mandatory acceptance sections in docs/DEVELOPMENT.en.md and docs/DEVELOPMENT.zh-CN.md; do not declare unresolved failures complete.
- SSH 多级跳转为必需功能；配置/探测通过不能作为完成依据。须复现问题，并按中英文开发手册的强制验收章节验证正式终端路径、输入输出与多级链路；故障未解决不得宣布完成。

- Version policy: major.minor.patch; minor and patch are both 0..12. 1.0.12 → 1.1.0; 1.12.12 → 2.0.0. Stable releases start at 1.0.0; Windows versioning is independent.
- 版本规范：主版本.小版本.补丁版本，小版本和补丁号均最多 12；正式版从 1.0.0 开始，Windows 单独演进。

- Windows 1.1.0 uses the Microsoft native terminal control. Do not reintroduce a browser renderer or build our own VT/text layout engine. Keep SSH/Codex independent; run final extracted native acceptance before installing. Preserve settings for unsupported native options, disable them with bilingual explanations, and never claim they work.
- Windows 1.1.0 使用微软原生终端控件，不再引入浏览器渲染器，也不自行实现 VT/文字排版引擎。SSH/Codex 保持独立；安装前验收最终解压包。原生控件未支持的设置保留旧值、禁用并提供中英文说明，不得宣称已支持。
