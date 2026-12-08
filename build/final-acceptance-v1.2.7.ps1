$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$output=Join-Path $root 'dist\Verified MyTerm 1.2.7\MyTermWindows'
try{
    & (Join-Path $PSScriptRoot 'validate-v1.2.7.ps1') -OutputDirectory $output
    & (Join-Path $PSScriptRoot 'validate-v1.2.7.ps1') -OutputDirectory $output -Ssh
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'final-acceptance-v1.2.7.exit'),'0')
}catch{
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'final-acceptance-v1.2.7.exit'),'1')
    throw
}
