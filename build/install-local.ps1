param([string]$SourceDirectory)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
if(-not $SourceDirectory){$SourceDirectory=Join-Path $projectRoot 'dist\MyTermWindows-v2.1.0'}
$SourceDirectory=[IO.Path]::GetFullPath($SourceDirectory)
$distRoot=[IO.Path]::GetFullPath((Join-Path $projectRoot 'dist'))
$target=Join-Path $distRoot 'MyTermWindows'
$staging=Join-Path $distRoot ('MyTermWindows-next-'+[Guid]::NewGuid().ToString('N'))
$backup=Join-Path $distRoot ('MyTermWindows-previous-'+(Get-Date -Format 'yyyyMMdd-HHmmss'))
foreach($path in @($target,$staging,$backup)){if(-not ([IO.Path]::GetFullPath($path).StartsWith($distRoot+'\',[StringComparison]::OrdinalIgnoreCase))){throw 'Install path escapes intended dist directory'}}
if(-not (Test-Path -LiteralPath (Join-Path $SourceDirectory 'MyTerm.Windows.exe'))){throw 'Validated source executable is missing'}
& (Join-Path $PSScriptRoot 'verify-openssh-client.ps1') -Directory (Join-Path $SourceDirectory 'OpenSSH')
$engine=Get-Content -LiteralPath (Join-Path $SourceDirectory 'native-engine-info.json') -Raw | ConvertFrom-Json
if($engine.nativeApi -ne 3 -or $engine.sha256 -ne (Get-FileHash -LiteralPath (Join-Path $SourceDirectory 'Microsoft.Terminal.Control.dll')).Hash.ToLower() -or $engine.uiaProbeSha256 -ne (Get-FileHash -LiteralPath (Join-Path $SourceDirectory 'MyTerm.UiaProbe.exe')).Hash.ToLower()){throw 'Native extension provenance/hash mismatch'}
$filter=Get-Content -LiteralPath (Join-Path $SourceDirectory 'Transfer\transfer-engine-info.json') -Raw|ConvertFrom-Json
if($filter.sha256 -ne (Get-FileHash -LiteralPath (Join-Path $SourceDirectory 'Transfer\MyTerm.Trzsz.exe')).Hash.ToLower()){throw 'Transfer filter provenance/hash mismatch'}
foreach($test in @(@('tab-close-result.txt','PASS tab close handoff complete Light/English'),@('codex2-ui-result.txt','PASS Codex 2 real workflow complete Light/English'),@('codex-grants-ui-result.txt','PASS Codex grants real footer walkthrough complete Light/English'),@('checks-result.txt','PASS real local terminal runs bundled SFTP/SCP commands without system client PATH'),@('ssh-integration-result.txt','PASS bundled SFTP CLI real upload/download SHA256 three-hop'),@('ssh-integration-result.txt','PASS bundled SCP CLI real download SHA256 three-hop'),@('interactive-ui-result.txt','PASS interactive walkthrough complete'),@('mouse-result.txt','PASS mouse walkthrough complete Light/English'),@('tmux-result.txt','PASS local and production-filter tmux matrix complete'),@('ssh-integration-result.txt','ALL LIVE SSH CHECKS PASSED'),@('native-extension-result.txt','PASS native extension interactions complete'),@('interop-result.txt','PASS native/WPF interoperation walkthrough complete'),@('keyboard-result.txt','PASS three-hop keyboard matrix complete'),@('sftp-navigation-result.txt','PASS SFTP navigation walkthrough complete Light/English'),@('ssh-integration-result.txt','PASS three-hop dragged file and recursive folder Unicode binary SHA256'),@('ssh-integration-result.txt','PASS three-hop active trzsz transfer Ctrl+C cancels and returns to shell'))){if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory $test[0]) -SimpleMatch $test[1] -Quiet)){throw ('Validate final extracted package before installation: '+$test[0])}}
if(-not (Get-Content -LiteralPath (Join-Path $SourceDirectory 'performance-result.json') -Raw|ConvertFrom-Json).passed){throw 'Performance/child-cleanup acceptance missing'}
foreach($state in @('Dark/Chinese','Dark/English','Light/Chinese','Light/English')){
 foreach($marker in @('PASS Agent configuration walkthrough complete ','PASS Codex task list walkthrough complete ')){if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'codex-jobs-ui-result.txt') -SimpleMatch ($marker+$state) -Quiet)){throw 'Missing 2.1 real Agent/jobs UI acceptance'}}
}
if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'codex-background-real-result.txt') -SimpleMatch 'PASS real CLI background metadata and renewal complete; no model turn requested' -Quiet)){throw 'Missing real CLI background/renewal metadata acceptance'}
foreach($marker in @('PASS serialized background acknowledgements keep the final independent completion actionable','PASS real MCP rejects read-only Agent command and transfer requests before creating a job','PASS renewal retains the same private SSH background authorization binding','PASS failed background acknowledgement leaves exact output recoverable through status','PASS active transfer recovers its receipt after consuming the final allowance','PASS explicit discard neither advances the model cursor nor claims complete reading')){if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'ssh-integration-result.txt') -SimpleMatch $marker -Quiet)){throw 'Missing 2.1 live background/receipt/discard regression'}}
foreach($state in @('Dark/Chinese','Dark/English','Light/Chinese','Light/English')){
 foreach($pair in @(@('ssh-authentication-result.txt','PASS SSH authentication walkthrough complete '),@('codex-launch-result.txt','PASS Codex launch isolation walkthrough complete '))){if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory $pair[0]) -SimpleMatch ($pair[1]+$state) -Quiet)){throw ('Missing 2.1.0 actual UI acceptance: '+$pair[0])}}
}
foreach($state in @('Dark/Chinese','Dark/English','Light/Chinese','Light/English')){
 if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'mouse-result.txt') -SimpleMatch ('PASS preferred drag walkthrough complete '+$state) -Quiet)){throw 'Missing final preferred drag acceptance'}
if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'focus-result.txt') -SimpleMatch ('PASS focus walkthrough complete '+$state) -Quiet)){throw ('Missing automatic focus acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'codex2-ui-result.txt') -SimpleMatch ('PASS Codex compact footer walkthrough complete '+$state) -Quiet)){throw ('Missing compact footer acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'codex2-ui-result.txt') -SimpleMatch ('PASS Codex 2 real workflow complete '+$state) -Quiet)){throw ('Missing Codex 2 UI acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'codex-grants-ui-result.txt') -SimpleMatch ('PASS Codex grants real footer walkthrough complete '+$state) -Quiet)){throw ('Missing grants footer acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'mouse-result.txt') -SimpleMatch ('PASS mouse walkthrough complete '+$state) -Quiet)){throw ('Missing mouse acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'sftp-delete-result.txt') -SimpleMatch ('PASS SFTP recursive deletion walkthrough complete '+$state) -Quiet)){throw ('Missing SFTP deletion acceptance: '+$state)};foreach($mode in @('inline hop','tab session access')){if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'session-access-result.txt') -SimpleMatch ('PASS '+$mode+' walkthrough complete '+$state) -Quiet)){throw ('Missing session acceptance: '+$mode+' '+$state)}};if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'sftp-navigation-result.txt') -SimpleMatch ('PASS SFTP navigation walkthrough complete '+$state) -Quiet)){throw ('Missing final SFTP navigation acceptance: '+$state)}}
foreach($state in @('Dark/Chinese','Dark/English','Light/Chinese','Light/English')){
 foreach($pair in @(@('local-terminal-settings-result.txt','PASS local terminal settings walkthrough complete '),@('session-exit-result.txt','PASS session exit/restart walkthrough complete '))){if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory $pair[0]) -SimpleMatch ($pair[1]+$state) -Quiet)){throw 'Missing final local terminal settings/exit acceptance'}}
 foreach($route in @('direct','three-hop')){if(-not(Select-String -LiteralPath (Join-Path $SourceDirectory 'ssh-session-exit-result.txt') -SimpleMatch ('PASS SSH Ctrl+D/R walkthrough complete '+$state+' '+$route) -Quiet)){throw 'Missing final SSH Ctrl+D/R acceptance'}}
}
$running=@(Get-CimInstance Win32_Process -Filter "Name='MyTerm.Windows.exe'" | Where-Object {$_.ExecutablePath -and $_.ExecutablePath.StartsWith($target+'\',[StringComparison]::OrdinalIgnoreCase)})
if($running.Count -gt 0){throw 'MyTerm is running from the installation directory. Close it before replacing the program; active SSH sessions will not be terminated automatically.'}
$installMutex=[Threading.Mutex]::new($false,'Local\MyTermWindows.LocalInstall')
if(-not $installMutex.WaitOne(60000)){$installMutex.Dispose();throw 'Another local installation is in progress'}
try{
$sourceVersion=[version](Get-Item -LiteralPath (Join-Path $SourceDirectory 'MyTerm.Windows.exe')).VersionInfo.FileVersion
if(Test-Path -LiteralPath (Join-Path $target 'MyTerm.Windows.exe')){if([version](Get-Item -LiteralPath (Join-Path $target 'MyTerm.Windows.exe')).VersionInfo.FileVersion -gt $sourceVersion){throw 'A newer version is already installed'}}
New-Item -ItemType Directory -Path $staging|Out-Null
foreach($file in Get-ChildItem -LiteralPath $SourceDirectory -File){
    if(($file.Extension -in @('.dll','.exe') -and $file.Name -notlike '*InputFixture*') -or $file.Name -match '\.(deps|runtimeconfig)\.json$' -or $file.Name -in @('native-engine-info.json','source-files.sha256','README.md','README.zh-CN.md','README.en.md','THIRD-PARTY-NOTICES.md','LICENSE','LICENSE.ConPTY','LICENSE.Microsoft.Terminal','NOTICE.Microsoft.Terminal.md','dotnet-LICENSE.txt','dotnet-ThirdPartyNotices.txt')){Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $staging $file.Name)}
}
foreach($name in @('Locales','Transfer','OpenSSH','Docs','x64','arm64','runtimes')){if(Test-Path -LiteralPath (Join-Path $SourceDirectory $name)){Copy-Item -LiteralPath (Join-Path $SourceDirectory $name) -Destination (Join-Path $staging $name) -Recurse}}
if((Get-FileHash -LiteralPath (Join-Path $SourceDirectory 'MyTerm.Windows.exe')).Hash -ne (Get-FileHash -LiteralPath (Join-Path $staging 'MyTerm.Windows.exe')).Hash){throw 'Staged executable hash does not match source'}
$running=@(Get-CimInstance Win32_Process -Filter "Name='MyTerm.Windows.exe'" | Where-Object {$_.ExecutablePath -and $_.ExecutablePath.StartsWith($target+'\',[StringComparison]::OrdinalIgnoreCase)})
if($running.Count){throw 'MyTerm started during staging; active sessions are preserved and installation was not replaced'}
if(Test-Path -LiteralPath $target){Move-Item -LiteralPath $target -Destination $backup}
try{Move-Item -LiteralPath $staging -Destination $target}catch{if(Test-Path -LiteralPath $backup){Move-Item -LiteralPath $backup -Destination $target};throw}
$shell=New-Object -ComObject WScript.Shell
$shortcutPath=Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'MyTerm Windows.lnk'
$shortcut=$shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath=Join-Path $target 'MyTerm.Windows.exe';$shortcut.Arguments='';$shortcut.WorkingDirectory=$target;$shortcut.IconLocation=$shortcut.TargetPath+',0';$shortcut.Save()
Write-Output ('Installed: '+$shortcut.TargetPath)
Write-Output ('Version: '+(Get-Item -LiteralPath $shortcut.TargetPath).VersionInfo.FileVersion)

}finally{$installMutex.ReleaseMutex();$installMutex.Dispose()}
