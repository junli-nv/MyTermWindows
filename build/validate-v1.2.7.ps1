param([string]$OutputDirectory,[switch]$Ssh)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
if(-not $OutputDirectory){$OutputDirectory=Join-Path $projectRoot 'dist\MyTermWindows-v1.2.7'}
$binary=Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) 'MyTerm.Windows.exe'
$assembly=Get-Item -LiteralPath (Join-Path $OutputDirectory 'MyTerm.Windows.dll')
if((Get-Item -LiteralPath $binary).VersionInfo.FileVersion -ne '1.2.7.0'){throw 'Unexpected executable version'}
$sourceRoot=[IO.Path]::GetFullPath((Join-Path $projectRoot 'src'))
foreach($line in Get-Content -LiteralPath (Join-Path $OutputDirectory 'source-files.sha256')){
    if(-not $line){continue};$parts=$line -split '  ',2;$source=[IO.Path]::GetFullPath((Join-Path $sourceRoot $parts[1]))
    if(-not $source.StartsWith($sourceRoot+'\',[StringComparison]::OrdinalIgnoreCase) -or (Get-FileHash -LiteralPath $source).Hash -ne $parts[0]){throw ('Source differs from accepted binary build: '+$parts[1])}
}
$report=Join-Path $OutputDirectory 'validation-launch.txt'
$engine=Get-Content -LiteralPath (Join-Path $OutputDirectory 'native-engine-info.json') -Raw | ConvertFrom-Json
if($engine.nativeApi -ne 2 -or $engine.revision -ne '9ae724aa5b080aafbeea2bbf88db630b182cc802' -or $engine.sha256 -ne (Get-FileHash -LiteralPath (Join-Path $OutputDirectory 'Microsoft.Terminal.Control.dll')).Hash.ToLower() -or $engine.uiaProbeSha256 -ne (Get-FileHash -LiteralPath (Join-Path $OutputDirectory 'MyTerm.UiaProbe.exe')).Hash.ToLower()){throw 'Native engine provenance/hash mismatch'}
$suites=if($Ssh){[pscustomobject]@{Arguments=@('--ssh-integration',[Environment]::UserName)}}else{[pscustomobject]@{Arguments=@('--self-test')};[pscustomobject]@{Arguments=@('--smoke-test')};[pscustomobject]@{Arguments=@('--smoke-test','--interactive-ui','--uia-input')};[pscustomobject]@{Arguments=@('--smoke-test','--interactive-ui','--uia-input','--performance-test')};[pscustomobject]@{Arguments=@('--smoke-test','--interactive-ui','--uia-input','--mouse-ui-test')};[pscustomobject]@{Arguments=@('--smoke-test','--interactive-ui','--uia-input','--tmux-ui-test')}}
foreach($suite in $suites){
    $arguments=@($suite.Arguments)
    $windowStyle=if($arguments[0] -eq '--self-test'){'Hidden'}else{'Normal'}
    $process=Start-Process -FilePath $binary -ArgumentList $arguments -WorkingDirectory $OutputDirectory -WindowStyle $windowStyle -PassThru
    if(-not $process.WaitForExit(1260000)){$process.Kill();throw ('Validation exceeded 1260 seconds: '+$arguments[0])}
    $line=($arguments -join ' ')+' exit='+$process.ExitCode
    Add-Content -LiteralPath $report -Value $line
    Write-Output $line
    if($arguments -contains '--interactive-ui' -and $arguments -notcontains '--performance-test' -and $arguments -notcontains '--mouse-ui-test' -and $arguments -notcontains '--tmux-ui-test'){if(-not(Select-String -LiteralPath (Join-Path $OutputDirectory 'interactive-ui-result.txt') -SimpleMatch 'PASS interactive walkthrough complete' -Quiet)){throw 'Interactive suite exited without its completion marker'}}
    if($arguments -contains '--mouse-ui-test'){foreach($state in @('Dark/Chinese','Dark/English','Light/Chinese','Light/English')){if(-not(Select-String -LiteralPath (Join-Path $OutputDirectory 'mouse-result.txt') -SimpleMatch ('PASS mouse walkthrough complete '+$state) -Quiet)){throw 'Mouse walkthrough incomplete'}}}
    if($arguments -contains '--tmux-ui-test' -and -not(Select-String -LiteralPath (Join-Path $OutputDirectory 'tmux-result.txt') -SimpleMatch 'PASS real tmux walkthrough complete' -Quiet)){throw 'Real tmux walkthrough incomplete'}
    if($process.ExitCode -ne 0){throw ('Validation failed: '+$arguments[0])}
}
