param([string]$LinuxFixtureProfile)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$output=Join-Path $root 'dist\Verified MyTerm 2.0.2\MyTermWindows'
try{
    & (Join-Path $PSScriptRoot 'validate-v2.0.2.ps1') -OutputDirectory $output
    & (Join-Path $PSScriptRoot 'validate-v2.0.2.ps1') -OutputDirectory $output -Ssh -LinuxFixtureProfile $LinuxFixtureProfile
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'final-acceptance-v2.0.2.exit'),'0')
}catch{
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'final-acceptance-v2.0.2.exit'),'1')
    throw
}
