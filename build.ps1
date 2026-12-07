param([switch]$Publish)
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'build\check-native-boundary.ps1')
& (Join-Path $PSScriptRoot 'build\check-docs.ps1')
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$local=Join-Path $PSScriptRoot 'tools\dotnet\dotnet.exe'
$dotnet=if(Test-Path $local){$local}else{(Get-Command dotnet -ErrorAction Stop).Source}
$project=Join-Path $PSScriptRoot 'src\MyTerm.Windows.csproj'
if($Publish){
 & $dotnet publish $project -c Release -r win-x64 --self-contained true --disable-build-servers -p:RestorePackagesWithLockFile=true -o (Join-Path $PSScriptRoot 'dist\MyTermWindows-v1.1.1')
 if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
 & (Join-Path $PSScriptRoot 'build\install-local.ps1') -SourceDirectory (Join-Path $PSScriptRoot 'dist\MyTermWindows-v1.1.1')
}else{& $dotnet build $project -c Release --disable-build-servers;if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}}
