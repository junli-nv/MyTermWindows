$ErrorActionPreference='Stop'
$exe=Join-Path $PSScriptRoot 'dist\MyTermWindows-v0.4\MyTerm.Windows.exe'
if(-not(Test-Path $exe)){throw 'Run build.ps1 -Publish first.'}
Start-Process $exe -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden
