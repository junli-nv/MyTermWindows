param([string]$PublishedDirectory)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$projectRoot=Split-Path $PSScriptRoot -Parent
& (Join-Path $PSScriptRoot 'check-docs.ps1')
& (Join-Path $PSScriptRoot 'check-native-boundary.ps1')
$published=if($PublishedDirectory){[IO.Path]::GetFullPath($PublishedDirectory)}else{Join-Path $projectRoot 'dist\MyTermWindows-v1.1.1'}
$staging=Join-Path $projectRoot 'dist\portable-v1.1.1\MyTermWindows'
$evidence=Join-Path $projectRoot 'dist\validation-v1.1.1'
$archive=Join-Path $projectRoot 'dist\MyTermWindows-v1.1.1-win-x64.zip'
$validationArchive=Join-Path $projectRoot 'dist\MyTermWindows-v1.1.1-validation.zip'
if((Test-Path $archive) -or (Test-Path $staging)){throw 'Release staging/archive already exists; do not overwrite prepared artifacts'}
New-Item -ItemType Directory -Path $staging,$evidence -Force|Out-Null
foreach($file in Get-ChildItem $published -File){if($file.Extension -in @('.dll','.exe','.json') -and $file.Name -notmatch 'InputFixture|result|smoke'){Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $staging $file.Name)}}
foreach($folder in @('Locales','Transfer','x64','arm64','runtimes')){if(Test-Path (Join-Path $published $folder)){Copy-Item -LiteralPath (Join-Path $published $folder) -Destination (Join-Path $staging $folder) -Recurse}}
Copy-Item -LiteralPath (Join-Path $projectRoot 'docs') -Destination (Join-Path $staging 'Docs') -Recurse
foreach($name in @('README.md','README.zh-CN.md','README.en.md','THIRD-PARTY-NOTICES.md','LICENSE','LICENSE.ConPTY','LICENSE.Microsoft.Terminal','NOTICE.Microsoft.Terminal.md')){Copy-Item -LiteralPath (Join-Path $projectRoot $name) -Destination (Join-Path $staging $name)}
foreach($name in @('LICENSE.txt','ThirdPartyNotices.txt')){$source=Join-Path $projectRoot ('tools\dotnet\'+$name);if(Test-Path $source){Copy-Item -LiteralPath $source -Destination (Join-Path $staging ('dotnet-'+$name))}}
foreach($name in @('checks-result.txt','smoke-result.txt','desktop-details.txt','ssh-integration-result.txt','menu-coverage-result.txt','rendering-result.txt','tab-theme-result.txt','interactive-ui-result.txt')){Copy-Item -LiteralPath (Join-Path $published $name) -Destination $evidence}
$live=Join-Path $published 'codex-mcp-live-result.json';if(Test-Path $live){Copy-Item -LiteralPath $live -Destination $evidence}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'validation-v1.1.1.txt') -Destination $evidence
Copy-Item -LiteralPath (Join-Path $projectRoot 'VALIDATION.md') -Destination $evidence
Copy-Item -LiteralPath (Join-Path $projectRoot 'docs') -Destination (Join-Path $evidence 'docs') -Recurse
$files=Get-ChildItem $staging -Recurse -File
$disallowed=@($files|Where-Object {$_.FullName -match '(?i)smoke-browser|smoke-settings|\\settings\.json|\\servers\.json|\\auth\.json|codex-proxy|start-codex|github-release|\\t1$|\\Credentials\\|\\Keys\\'})
if($disallowed.Count -gt 0){throw 'Unexpected private/development file in release staging'}
foreach($required in @('MyTerm.Windows.exe','MyTerm.Askpass.exe','Locales\en.json','Docs\DEVELOPMENT.en.md','Docs\DEVELOPMENT.zh-CN.md','Microsoft.Terminal.Control.dll','Microsoft.Terminal.Wpf.dll','Transfer\trzsz.exe','Transfer\LICENSE.trzsz')){if(-not(Test-Path (Join-Path $staging $required))){throw ('Required release component missing: '+$required)}}
$manifest=$files|Sort-Object FullName|ForEach-Object {(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLower()+'  '+$_.FullName.Substring($staging.Length+1).Replace('\','/')}
[IO.File]::WriteAllLines((Join-Path $evidence 'portable-file-manifest.sha256'),$manifest,(New-Object Text.UTF8Encoding($false)))
Compress-Archive -LiteralPath $staging -DestinationPath $archive -CompressionLevel Optimal
Compress-Archive -Path (Join-Path $evidence '*') -DestinationPath $validationArchive -CompressionLevel Optimal
$checksums=foreach($path in @($archive,$validationArchive)){(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLower()+'  '+[IO.Path]::GetFileName($path)}
[IO.File]::WriteAllLines((Join-Path $projectRoot 'dist\SHA256SUMS-windows-v1.1.1.txt'),$checksums,(New-Object Text.UTF8Encoding($false)))
Get-Item $archive,$validationArchive|Select-Object Name,Length
$checksums
