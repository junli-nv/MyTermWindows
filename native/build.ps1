param([string]$BuildTools,[string]$SdkVersion='10.0.26100.0',[switch]$PythonDownloads)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$cache=Join-Path $root 'tools\native-build'
$source=Join-Path $cache 'source'
$revision='9ae724aa5b080aafbeea2bbf88db630b182cc802'
$archiveHash='bcb4be0484c76a34ee543a39a9aa3efc926c53c0c45b3f4f32e3a4018fa26706'
New-Item -ItemType Directory -Path $cache -Force | Out-Null
if(-not(Test-Path (Join-Path $source 'common.openconsole.props'))){
    $archive=Join-Path $cache 'terminal-source.tar.gz'
    if(-not(Test-Path $archive)){Invoke-WebRequest -UseBasicParsing -Uri ('https://codeload.github.com/microsoft/terminal/tar.gz/'+$revision) -OutFile $archive}
    if((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLower() -ne $archiveHash){throw 'Pinned Microsoft Terminal source archive hash mismatch'}
    New-Item -ItemType Directory -Path $source -Force | Out-Null
    & tar -xzf $archive -C $source --strip-components=1
    if($LASTEXITCODE -ne 0){throw 'Source extraction failed'}
}
& python (Join-Path $PSScriptRoot 'apply.py') $source
if($LASTEXITCODE -ne 0){throw 'Native source verification/patch failed'}
if(-not $BuildTools){
    $local=Join-Path $cache 'vs'
    if(Test-Path (Join-Path $local 'MSBuild\Current\Bin\amd64\MSBuild.exe')){$BuildTools=$local}
    else{$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe';$BuildTools=& $vswhere -latest -version "[17.0,18.0)" -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath}
}
$msbuild=Join-Path $BuildTools 'MSBuild\Current\Bin\amd64\MSBuild.exe'
if(-not(Test-Path $msbuild)){throw 'Install VS 2022 C++ Build Tools, UWP base and UWP C++ tools, ATL/Spectre and the selected Windows SDK'}
$nuget=Join-Path $cache 'nuget.exe'
if(-not(Test-Path $nuget)){Invoke-WebRequest -UseBasicParsing -Uri 'https://dist.nuget.org/win-x86-commandline/v6.14.0/nuget.exe' -OutFile $nuget}
$signature=Get-AuthenticodeSignature -LiteralPath $nuget
if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notlike '*Microsoft Corporation*'){throw 'NuGet signature validation failed'}
[xml]$packages=Get-Content -LiteralPath (Join-Path $source 'dep\nuget\packages.config') -Raw
$nativePackages=@('Microsoft.Windows.CppWinRT','Microsoft.Windows.ImplementationLibrary')
@($packages.packages.package) | Where-Object {$_.id -notin $nativePackages} | ForEach-Object {[void]$packages.packages.RemoveChild($_)}
$config=Join-Path $cache 'packages.config';$packages.Save($config)
& $nuget restore $config -PackagesDirectory (Join-Path $source 'packages') -ConfigFile (Join-Path $source 'NuGet.Config') -NonInteractive -ForceEnglishOutput
if($LASTEXITCODE -ne 0){throw 'Native NuGet restore failed'}
$env:VCPKG_DOWNLOADS=Join-Path $root 'tools\native-downloads'
if($PythonDownloads){$python=(Get-Command python.exe).Source;$provider=Join-Path $PSScriptRoot 'fetch-asset.py';$env:X_VCPKG_ASSET_SOURCES='clear;x-script,"'+$python+'" "'+$provider+'" {url} {sha512} {dst};x-block-origin'}
$git=Join-Path $env:VCPKG_DOWNLOADS 'tools\git-2.7.4-windows\cmd';if(Test-Path $git){$env:PATH=$git+';'+$env:PATH}
$buildArguments=@('/m:4','/nr:false','/t:Build','/p:Platform=x64','/p:Configuration=Release',('/p:SolutionDir='+$source+'\'),('/p:WindowsTargetPlatformVersion='+$SdkVersion),('/p:TargetPlatformVersion='+$SdkVersion),'/v:minimal','/nologo')
& $msbuild (Join-Path $PSScriptRoot 'MyTerm.Native.vcxproj') @buildArguments
if($LASTEXITCODE -ne 0){throw 'Native compiler/linker failed'}
& $msbuild (Join-Path $PSScriptRoot 'UiAutomationProbe.vcxproj') @buildArguments
if($LASTEXITCODE -ne 0){throw 'UIA probe compiler/linker failed'}
$dll=@(Get-ChildItem (Join-Path $source 'bin\x64\Release') -Filter 'Microsoft.Terminal.Control.dll' -Recurse -File)
if($dll.Count -ne 1){throw 'Expected exactly one compiled native control'}
$output=Join-Path $cache 'output';New-Item -ItemType Directory -Path $output -Force | Out-Null
Copy-Item -LiteralPath $dll[0].FullName -Destination $output
Copy-Item -LiteralPath (Join-Path $source 'bin\x64\Release\MyTerm.UiaProbe.exe') -Destination $output
$metadata=[ordered]@{upstream='https://github.com/microsoft/terminal';revision=$revision;sourceArchiveSha256=$archiveHash;nativeApi=3;sha256=(Get-FileHash -LiteralPath $dll[0].FullName -Algorithm SHA256).Hash.ToLower();uiaProbeSha256=(Get-FileHash -LiteralPath (Join-Path $output 'MyTerm.UiaProbe.exe') -Algorithm SHA256).Hash.ToLower();builder='MyTermWindows';authenticode='Not Microsoft-signed; project-built MIT-licensed extension'}
[IO.File]::WriteAllText((Join-Path $output 'native-engine-info.json'),($metadata|ConvertTo-Json),(New-Object Text.UTF8Encoding($false)))
Write-Output ('Native component ready: '+$output)
