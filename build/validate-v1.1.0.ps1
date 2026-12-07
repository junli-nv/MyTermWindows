param([string]$OutputDirectory,[switch]$Ssh)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
if(-not $OutputDirectory){$OutputDirectory=Join-Path $projectRoot 'dist\MyTermWindows-v1.1.0'}
$binary=Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) 'MyTerm.Windows.exe'
$report=Join-Path $OutputDirectory 'validation-launch.txt'
$suites=if($Ssh){[pscustomobject]@{Arguments=@('--ssh-integration',[Environment]::UserName)}}else{[pscustomobject]@{Arguments=@('--self-test')};[pscustomobject]@{Arguments=@('--smoke-test')}}
foreach($suite in $suites){
    $arguments=@($suite.Arguments)
    $windowStyle=if($arguments[0] -eq '--self-test'){'Hidden'}else{'Normal'}
    $process=Start-Process -FilePath $binary -ArgumentList $arguments -WorkingDirectory $OutputDirectory -WindowStyle $windowStyle -PassThru
    if(-not $process.WaitForExit(180000)){$process.Kill();throw ('Validation exceeded 180 seconds: '+$arguments[0])}
    $line=$arguments[0]+' exit='+$process.ExitCode
    Add-Content -LiteralPath $report -Value $line
    Write-Output $line
    if($process.ExitCode -ne 0){throw ('Validation failed: '+$arguments[0])}
}
