param([string]$OutputDirectory,[switch]$Ssh)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
if(-not $OutputDirectory){$OutputDirectory=Join-Path $projectRoot 'dist\MyTermWindows-v1.1.1'}
$binary=Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) 'MyTerm.Windows.exe'
$assembly=Get-Item -LiteralPath (Join-Path $OutputDirectory 'MyTerm.Windows.dll')
if((Get-Item -LiteralPath $binary).VersionInfo.FileVersion -ne '1.1.1.0'){throw 'Unexpected executable version'}
$newer=@(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Recurse -File | Where-Object {$_.FullName -notmatch '[\\/](bin|obj)[\\/]' -and $_.Extension -in @('.cs','.xaml','.csproj') -and $_.LastWriteTimeUtc -gt $assembly.LastWriteTimeUtc})
if($newer.Count){throw 'Application source is newer than the binary; rebuild before validation'}
$report=Join-Path $OutputDirectory 'validation-launch.txt'
$suites=if($Ssh){[pscustomobject]@{Arguments=@('--ssh-integration',[Environment]::UserName)}}else{[pscustomobject]@{Arguments=@('--self-test')};[pscustomobject]@{Arguments=@('--smoke-test')};[pscustomobject]@{Arguments=@('--smoke-test','--interactive-ui','--uia-input')}}
foreach($suite in $suites){
    $arguments=@($suite.Arguments)
    $windowStyle=if($arguments[0] -eq '--self-test'){'Hidden'}else{'Normal'}
    $process=Start-Process -FilePath $binary -ArgumentList $arguments -WorkingDirectory $OutputDirectory -WindowStyle $windowStyle -PassThru
    if(-not $process.WaitForExit(180000)){$process.Kill();throw ('Validation exceeded 180 seconds: '+$arguments[0])}
    $line=($arguments -join ' ')+' exit='+$process.ExitCode
    Add-Content -LiteralPath $report -Value $line
    Write-Output $line
    if($arguments -contains '--interactive-ui'){if(-not(Select-String -LiteralPath (Join-Path $OutputDirectory 'interactive-ui-result.txt') -SimpleMatch 'PASS interactive walkthrough complete' -Quiet)){throw 'Interactive suite exited without its completion marker'}}
    if($process.ExitCode -ne 0){throw ('Validation failed: '+$arguments[0])}
}
