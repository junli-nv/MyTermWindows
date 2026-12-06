# Development rules

- Use isolated loopback SSH servers and synthetic credentials for regression tests.
- Do not connect to saved user/customer SSH profiles or infrastructure as part of development or automated tests. Real-host authorization applies only to the specifically requested test; do not reuse it for later runs.
- Never put passwords, private keys, real connection inventories or private diagnostic output into source, scripts, command arguments, environment variables or release evidence.
- Preserve Chinese and English documentation and localization together.
- After application changes, validate the portable build, update the local installation and retain the stable desktop shortcut. Publish only to the separate MyTermWindows repository when authorized; the macOS reference repository is read-only.

## 中文

- 回归只使用隔离的本机 SSH 服务和合成凭据。
- 开发及自动测试不得连接已保存的真实用户/客户主机。真实主机授权只对明确要求的那一次测试有效，不得沿用。
- 不将密码、私钥、真实连接清单或私人诊断写入源码、脚本、命令参数、环境变量或发行验证材料。
- 中英文文档与界面资源同步维护。
- 应用修改验证后更新本机安装和固定快捷方式；只向已授权的独立 Windows 仓库发布，macOS 仓库只读。
