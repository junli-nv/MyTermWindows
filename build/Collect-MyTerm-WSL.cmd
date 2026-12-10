@echo off
setlocal
set "WSL_DIAG_PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if exist "%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe" set "WSL_DIAG_PS=%SystemRoot%\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
echo Run this on the Windows PC where WSL is installed. Administrator rights are not required.
"%WSL_DIAG_PS%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0collect-wsl-diagnostics.ps1" -OutputDirectory "%~dp0."
echo.
pause
endlocal
