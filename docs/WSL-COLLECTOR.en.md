# WSL diagnostic collector

[简体中文](WSL-COLLECTOR.zh-CN.md)

Copy the [PowerShell script](../build/collect-wsl-diagnostics.ps1) and [double-click launcher](../build/Collect-MyTerm-WSL.cmd) to the same folder on the Windows PC that actually has WSL. Double-click the launcher. Windows PowerShell 5.1 is sufficient; no administrator rights, Python or .NET SDK are required.

Return the displayed `MyTermWindows-WSL-External-*.zip`. If comparison is needed, run the same launcher inside MyTerm's cmd terminal to obtain another ZIP labelled MyTerm.

Collection includes Windows/PowerShell bitness, elevation, actual wsl/bash resolution, WSL version/status/distributions/help, the legacy eight-second probe versus a thirty-second probe, and fixed Linux commands with/without --cd and MyTerm terminal environment values. It records exit codes and stdout/stderr. Linux probes print fixed markers and directory/input categories without reading user files or shell startup configurations; they start the selected/default distribution.

It does not install/update/reset/shutdown/unregister WSL, read SSH/Codex credentials, terminal history, application settings or the full environment, or upload anything. At the user's request output is not anonymized and includes paths and distribution names. Redirected probes do not establish MyTerm ConPTY rendering acceptance.

Optional PowerShell command:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\collect-wsl-diagnostics.ps1 -Distribution Ubuntu -StartDirectory 'C:\Work'
```

Use `-SkipLinuxProbes` for Windows-side information only. Developer `-SelfTest` covers stdout/stderr, exit status, timeout, missing executable and Unicode decoding without invoking WSL; it is not WSL acceptance. The launcher's execution policy applies only to that PowerShell process and does not change system policy.
