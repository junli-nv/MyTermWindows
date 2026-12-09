param([string]$LinuxFixtureProfile)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$output=Join-Path $root 'dist\Verified MyTerm 1.2.9\MyTermWindows'
try{
    & (Join-Path $PSScriptRoot 'validate-v1.2.9.ps1') -OutputDirectory $output -Ssh -LinuxFixtureProfile $LinuxFixtureProfile
    & (Join-Path $PSScriptRoot 'validate-v1.2.9.ps1') -OutputDirectory $output
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'final-acceptance-v1.2.9.exit'),'0')
}catch{
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'final-acceptance-v1.2.9.exit'),'1')
    throw
}
