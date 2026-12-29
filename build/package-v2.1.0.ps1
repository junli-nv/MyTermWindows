param([string]$PublishedDirectory,[ValidateSet('All','App','Evidence')][string]$Phase='All',[string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$projectRoot=Split-Path $PSScriptRoot -Parent
& (Join-Path $PSScriptRoot 'check-docs.ps1')
& (Join-Path $PSScriptRoot 'check-native-boundary.ps1')
$published=if($PublishedDirectory){[IO.Path]::GetFullPath($PublishedDirectory)}else{Join-Path $projectRoot 'dist\MyTermWindows-v2.1.0'}
$staging=Join-Path $projectRoot 'dist\portable-v2.1.0\MyTermWindows'
$evidence=Join-Path $projectRoot 'dist\validation-v2.1.0'
$archive=Join-Path $projectRoot 'dist\MyTermWindows-v2.1.0-win-x64.zip'
$validationArchive=Join-Path $projectRoot 'dist\MyTermWindows-v2.1.0-validation.zip'
if($Phase -ne 'Evidence'){
if((Test-Path $archive) -or (Test-Path $staging)){throw 'Release staging/archive already exists; do not overwrite prepared artifacts'}
New-Item -ItemType Directory -Path $staging,$evidence -Force|Out-Null
foreach($file in Get-ChildItem $published -File){if(($file.Extension -in @('.dll','.exe','.json') -or $file.Name -eq 'source-files.sha256') -and $file.Name -notmatch 'InputFixture|result|smoke'){Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $staging $file.Name)}}
foreach($folder in @('Locales','Transfer','OpenSSH','x64','arm64','runtimes')){if(Test-Path (Join-Path $published $folder)){Copy-Item -LiteralPath (Join-Path $published $folder) -Destination (Join-Path $staging $folder) -Recurse}}
Copy-Item -LiteralPath (Join-Path $projectRoot 'docs') -Destination (Join-Path $staging 'Docs') -Recurse
foreach($name in @('README.md','README.zh-CN.md','README.en.md','THIRD-PARTY-NOTICES.md','LICENSE','LICENSE.ConPTY','LICENSE.Microsoft.Terminal','NOTICE.Microsoft.Terminal.md')){Copy-Item -LiteralPath (Join-Path $projectRoot $name) -Destination (Join-Path $staging $name)}
foreach($name in @('LICENSE.txt','ThirdPartyNotices.txt')){$source=Join-Path $projectRoot ('tools\dotnet\'+$name);if(Test-Path $source){Copy-Item -LiteralPath $source -Destination (Join-Path $staging ('dotnet-'+$name))}}
}
& (Join-Path $PSScriptRoot 'verify-openssh-client.ps1') -Directory (Join-Path $staging 'OpenSSH')
$files=Get-ChildItem $staging -Recurse -File
$disallowed=@($files|Where-Object {$_.FullName -match '(?i)smoke-browser|smoke-settings|\\settings\.json|\\servers\.json|\\auth\.json|codex-proxy|start-codex|github-release|\\t1$|\\Credentials\\|\\Keys\\'})
if($disallowed.Count -gt 0){throw 'Unexpected private/development file in release staging'}
foreach($required in @('MyTerm.Windows.exe','MyTerm.Askpass.exe','MyTerm.UiaProbe.exe','source-files.sha256','OpenSSH\ssh.exe','OpenSSH\sftp.exe','OpenSSH\libcrypto.dll','OpenSSH\openssh-client-info.json','Locales\en.json','Docs\DEVELOPMENT.en.md','Docs\DEVELOPMENT.zh-CN.md','Microsoft.Terminal.Control.dll','native-engine-info.json','Microsoft.Terminal.Wpf.dll','Transfer\MyTerm.Trzsz.exe','Transfer\transfer-engine-info.json','Transfer\LICENSE.trzsz')){if(-not(Test-Path (Join-Path $staging $required))){throw ('Required release component missing: '+$required)}}
$manifest=$files|Sort-Object FullName|ForEach-Object {(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLower()+'  '+$_.FullName.Substring($staging.Length+1).Replace('\','/')}
[IO.File]::WriteAllLines((Join-Path $evidence 'portable-file-manifest.sha256'),$manifest,(New-Object Text.UTF8Encoding($false)))
if($Phase -ne 'Evidence'){Compress-Archive -LiteralPath $staging -DestinationPath $archive -CompressionLevel Optimal}
if($Phase -ne 'App'){
& python (Join-Path $PSScriptRoot 'check-portable-dependencies.py') $staging (Join-Path $evidence 'portable-dependencies.json')
if($LASTEXITCODE -ne 0){throw 'Portable dependency closure failed'}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'openssh-signatures-v2.1.0.json') -Destination (Join-Path $evidence 'openssh-signatures.json')
$reportSource=if($EvidenceDirectory){[IO.Path]::GetFullPath($EvidenceDirectory)}else{$published}
foreach($state in @('Dark/Chinese','Dark/English','Light/Chinese','Light/English')){
 foreach($marker in @('PASS Agent configuration walkthrough complete ','PASS Codex task list walkthrough complete ')){if(-not(Select-String -LiteralPath (Join-Path $reportSource 'codex-jobs-ui-result.txt') -SimpleMatch ($marker+$state) -Quiet)){throw 'Missing 2.1 real Agent/jobs UI acceptance'}}
}
if(-not(Select-String -LiteralPath (Join-Path $reportSource 'codex-background-real-result.txt') -SimpleMatch 'PASS real CLI background metadata and renewal complete; no model turn requested' -Quiet)){throw 'Missing real CLI background/renewal metadata acceptance'}
foreach($marker in @('PASS serialized background acknowledgements keep the final independent completion actionable','PASS real MCP rejects read-only Agent command and transfer requests before creating a job','PASS renewal retains the same private SSH background authorization binding','PASS failed background acknowledgement leaves exact output recoverable through status','PASS active transfer recovers its receipt after consuming the final allowance','PASS explicit discard neither advances the model cursor nor claims complete reading')){if(-not(Select-String -LiteralPath (Join-Path $reportSource 'ssh-integration-result.txt') -SimpleMatch $marker -Quiet)){throw 'Missing 2.1 live background/receipt/discard regression'}}
foreach($state in @('Dark/Chinese','Dark/English','Light/Chinese','Light/English')){
 foreach($pair in @(@('ssh-authentication-result.txt','PASS SSH authentication walkthrough complete '),@('codex-launch-result.txt','PASS Codex launch isolation walkthrough complete '))){if(-not(Select-String -LiteralPath (Join-Path $reportSource $pair[0]) -SimpleMatch ($pair[1]+$state) -Quiet)){throw ('Missing 2.1.0 actual UI acceptance: '+$pair[0]+' '+$state)}}
}
foreach($marker in @('PASS hard timeout allows another independent query after retained pages are read','PASS soft reminder leaves the real SSH command running','PASS explicit user stop pauses execution instead of allowing automatic continuation','PASS explicit resume retains the current grant and allows a new query')){if(-not(Select-String -LiteralPath (Join-Path $reportSource 'ssh-integration-result.txt') -SimpleMatch $marker -Quiet)){throw 'Missing actual Codex recovery acceptance'}}
foreach($name in @('ssh-authentication-result.txt','codex-launch-result.txt','codex-jobs-ui-result.txt','codex-background-real-result.txt')){Copy-Item -LiteralPath (Join-Path $reportSource $name) -Destination $evidence}
foreach($test in @(@('tab-close-result.txt','PASS tab close handoff complete Light/English'),@('codex2-ui-result.txt','PASS Codex 2 real workflow complete Light/English'),@('checks-result.txt','ALL CHECKS PASSED'),@('codex-grants-ui-result.txt','PASS Codex grants real footer walkthrough complete Light/English'),@('checks-result.txt','PASS real local terminal runs bundled SFTP/SCP commands without system client PATH'),@('ssh-integration-result.txt','PASS bundled SFTP CLI real upload/download SHA256 three-hop'),@('ssh-integration-result.txt','PASS bundled SCP CLI real download SHA256 three-hop'),@('interactive-ui-result.txt','PASS interactive walkthrough complete'),@('mouse-result.txt','PASS mouse walkthrough complete Light/English'),@('tmux-result.txt','PASS local and production-filter tmux matrix complete'),@('ssh-integration-result.txt','ALL LIVE SSH CHECKS PASSED'),@('workspace-result.txt','PASS real workspace interactions complete'),@('native-extension-result.txt','PASS native extension interactions complete'),@('interop-result.txt','PASS native/WPF interoperation walkthrough complete'),@('keyboard-result.txt','PASS three-hop keyboard matrix complete'),@('sftp-navigation-result.txt','PASS SFTP navigation walkthrough complete Light/English'),@('ssh-integration-result.txt','PASS three-hop dragged file and recursive folder Unicode binary SHA256'),@('ssh-integration-result.txt','PASS three-hop active trzsz transfer Ctrl+C cancels and returns to shell'))){if(-not(Select-String -LiteralPath (Join-Path $reportSource $test[0]) -SimpleMatch $test[1] -Quiet)){throw ('Missing successful final acceptance: '+$test[0])}}
foreach($route in @('local','filter')){if(-not(Select-String -LiteralPath (Join-Path $reportSource ('tmux-'+$route+'-result.txt')) -SimpleMatch 'PASS delayed real double-click auto-copies exact complete logical line' -Quiet)){throw 'Missing delayed double-click regression'}}
foreach($route in @('local','filter')){if(-not(Select-String -LiteralPath (Join-Path $reportSource ('tmux-'+$route+'-result.txt')) -SimpleMatch 'PASS real tmux preferred drag selects exact text without Shift' -Quiet)){throw 'Missing real tmux preferred drag acceptance'}}
if(-not (Get-Content -LiteralPath (Join-Path $reportSource 'performance-result.json') -Raw|ConvertFrom-Json).passed){throw 'Final performance/cleanup regression failed'}
foreach($line in $manifest){$parts=$line -split '  ',2;$actual=Join-Path $reportSource $parts[1];if(-not(Test-Path -LiteralPath $actual) -or (Get-FileHash -LiteralPath $actual).Hash.ToLower() -ne $parts[0]){throw ('Final accepted file does not match package: '+$parts[1])}}
foreach($state in @('Dark/Chinese','Dark/English','Light/Chinese','Light/English')){
 if(-not(Select-String -LiteralPath (Join-Path $reportSource 'mouse-result.txt') -SimpleMatch ('PASS preferred drag walkthrough complete '+$state) -Quiet)){throw 'Missing final preferred drag acceptance'}

 foreach($pair in @(@('local-terminal-settings-result.txt','PASS local terminal settings walkthrough complete '),@('session-exit-result.txt','PASS session exit/restart walkthrough complete '))){if(-not(Select-String -LiteralPath (Join-Path $reportSource $pair[0]) -SimpleMatch ($pair[1]+$state) -Quiet)){throw 'Missing final local terminal settings/exit acceptance'}}
 foreach($route in @('direct','three-hop')){if(-not(Select-String -LiteralPath (Join-Path $reportSource 'ssh-session-exit-result.txt') -SimpleMatch ('PASS SSH Ctrl+D/R walkthrough complete '+$state+' '+$route) -Quiet)){throw 'Missing final SSH Ctrl+D/R acceptance'}}
}
foreach($name in @('local-terminal-settings-result.txt','session-exit-result.txt','ssh-session-exit-result.txt','validation-launch.txt')){Copy-Item -LiteralPath (Join-Path $reportSource $name) -Destination $evidence}
if(Test-Path -LiteralPath (Join-Path $reportSource 'wsl-ui-result.txt')){Copy-Item -LiteralPath (Join-Path $reportSource 'wsl-ui-result.txt') -Destination $evidence}
foreach($name in @('focus-result.txt','tab-close-result.txt','codex2-ui-result.txt','checks-result.txt','smoke-result.txt','desktop-details.txt','ssh-integration-result.txt','menu-coverage-result.txt','rendering-result.txt','tab-theme-result.txt','interactive-ui-result.txt','workspace-result.txt','native-extension-result.txt','performance-result.json','interop-result.txt','keyboard-result.txt','sftp-navigation-result.txt','sftp-delete-result.txt','session-access-result.txt','codex-grants-ui-result.txt','mouse-result.txt','tmux-result.txt','mouse-ui-result.txt','tmux-ui-result.txt','tmux-local-result.txt','tmux-filter-result.txt')){Copy-Item -LiteralPath (Join-Path $reportSource $name) -Destination $evidence}
foreach($state in @('Dark/Chinese','Dark/English','Light/Chinese','Light/English')){if(-not(Select-String -LiteralPath (Join-Path $reportSource 'focus-result.txt') -SimpleMatch ('PASS focus walkthrough complete '+$state) -Quiet)){throw ('Missing automatic focus acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $reportSource 'codex2-ui-result.txt') -SimpleMatch ('PASS Codex compact footer walkthrough complete '+$state) -Quiet)){throw ('Missing compact footer acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $reportSource 'codex2-ui-result.txt') -SimpleMatch ('PASS Codex 2 real workflow complete '+$state) -Quiet)){throw ('Missing Codex 2 UI acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $reportSource 'codex-grants-ui-result.txt') -SimpleMatch ('PASS Codex grants real footer walkthrough complete '+$state) -Quiet)){throw ('Missing grants footer acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $reportSource 'mouse-result.txt') -SimpleMatch ('PASS mouse walkthrough complete '+$state) -Quiet)){throw ('Missing mouse acceptance: '+$state)};if(-not(Select-String -LiteralPath (Join-Path $reportSource 'sftp-delete-result.txt') -SimpleMatch ('PASS SFTP recursive deletion walkthrough complete '+$state) -Quiet)){throw ('Missing SFTP deletion acceptance: '+$state)};foreach($mode in @('inline hop','tab session access')){if(-not(Select-String -LiteralPath (Join-Path $reportSource 'session-access-result.txt') -SimpleMatch ('PASS '+$mode+' walkthrough complete '+$state) -Quiet)){throw ('Missing session acceptance: '+$mode+' '+$state)}};if(-not(Select-String -LiteralPath (Join-Path $reportSource 'sftp-navigation-result.txt') -SimpleMatch ('PASS SFTP navigation walkthrough complete '+$state) -Quiet)){throw ('Missing final SFTP navigation acceptance: '+$state)}}
if(Test-Path (Join-Path $reportSource 'tmux-linux-direct-result.txt')){foreach($name in @('tmux-linux-direct-result.txt','tmux-linux-three-hop-result.txt')){Copy-Item (Join-Path $reportSource $name) $evidence}}
$live=Join-Path $reportSource 'codex-mcp-live-result.json';if(Test-Path $live){Copy-Item -LiteralPath $live -Destination $evidence}
foreach($extra in @('focus-before-v2.0.2.txt','double-click-delay-before-v2.0.0.txt','tab-close-before-v2.0.0.txt','runtime-localization-before-v2.0.0.txt','codex-schema-v2.0.0.txt')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $extra) -Destination $evidence}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'pointer-before-v1.2.10.txt') -Destination $evidence
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'mouse-before-v1.2.7.txt') -Destination $evidence
foreach($name in @('tmux-wrapped-before-v1.2.8.txt','trzsz-interrupt-before-v1.2.8.txt')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination $evidence}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'performance-before-v1.2.6.json') -Destination $evidence
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'keyboard-before-v1.2.2.txt') -Destination $evidence
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'sftp-navigation-before-v1.2.5.txt') -Destination $evidence
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'validation-v2.1.0.txt') -Destination $evidence
Copy-Item -LiteralPath (Join-Path $projectRoot 'VALIDATION.md') -Destination $evidence
Copy-Item -LiteralPath (Join-Path $projectRoot 'docs') -Destination (Join-Path $evidence 'docs') -Recurse

Compress-Archive -Path (Join-Path $evidence '*') -DestinationPath $validationArchive -CompressionLevel Optimal
}
$checksums=foreach($path in @($archive,$validationArchive)){if(Test-Path -LiteralPath $path){(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLower()+'  '+[IO.Path]::GetFileName($path)}}
[IO.File]::WriteAllLines((Join-Path $projectRoot 'dist\SHA256SUMS-windows-v2.1.0.txt'),$checksums,(New-Object Text.UTF8Encoding($false)))
Get-Item $archive,$validationArchive -ErrorAction SilentlyContinue|Select-Object Name,Length
$checksums
