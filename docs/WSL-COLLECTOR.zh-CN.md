# WSL 问题采集脚本

[English](WSL-COLLECTOR.en.md)

把 [采集脚本](../build/collect-wsl-diagnostics.ps1) 和 [双击启动文件](../build/Collect-MyTerm-WSL.cmd) 放在同一目录，拷到实际安装 WSL 的 Windows 机器上，双击启动文件。无需管理员权限、Python 或 .NET SDK。Windows PowerShell 5.1 即可。

结束后把提示的 `MyTermWindows-WSL-External-*.zip` 发回。若还需要对比，可在 MyTerm 的 cmd 终端中运行同一个启动文件，会生成名称含 MyTerm 的另一份 ZIP。

脚本收集 Windows/PowerShell 位数、是否提升权限、wsl/bash 的实际解析路径、WSL 版本/状态/发行版列表、支持参数、旧版 8 秒与 30 秒检测对照，以及固定 Linux 命令在有无 `--cd`、MyTerm 终端环境变量下的退出码和标准输出/错误。Linux 探测只打印标记和目录/输入类型，不读取用户文件或 Shell 启动配置；会启动所选或默认发行版。

不安装、更新、重置、关闭或注销 WSL；不读取 SSH/Codex 凭据、终端历史、应用设置或完整环境变量。本次按用户要求不脱敏，输出会包含路径及发行版名称。没有自动上传。固定命令使用重定向管道，不能等同于 MyTerm ConPTY 渲染实机验收。

可选命令（在 PowerShell 中）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\collect-wsl-diagnostics.ps1 -Distribution Ubuntu -StartDirectory 'C:\Work'
```

仅检测 Windows 侧信息可加 `-SkipLinuxProbes`。开发者用 `-SelfTest` 验证输出、错误码、超时、缺失程序和 Unicode 解码；它不会调用 WSL，也不证明 WSL 可用。执行策略仅对本次 PowerShell 进程临时指定，不修改系统策略。
