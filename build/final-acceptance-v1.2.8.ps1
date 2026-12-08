param([Parameter(Mandatory=$true)][string]$LinuxFixtureProfile)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$output=Join-Path $root 'dist\Verified MyTerm 1.2.8\MyTermWindows'
try{
    & (Join-Path $PSScriptRoot 'validate-v1.2.8.ps1') -OutputDirectory $output
    & (Join-Path $PSScriptRoot 'validate-v1.2.8.ps1') -OutputDirectory $output -Ssh -LinuxFixtureProfile $LinuxFixtureProfile
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'final-acceptance-v1.2.8.exit'),'0')
}catch{
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'final-acceptance-v1.2.8.exit'),'1')
    throw
}
