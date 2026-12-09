param([switch]$Publish)
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'build\check-native-boundary.ps1')
& (Join-Path $PSScriptRoot 'build\check-docs.ps1')
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$local=Join-Path $PSScriptRoot 'tools\dotnet\dotnet.exe'
$dotnet=if(Test-Path $local){$local}else{(Get-Command dotnet -ErrorAction Stop).Source}
$project=Join-Path $PSScriptRoot 'src\MyTerm.Windows.csproj'
& (Join-Path $PSScriptRoot 'build\prepare-openssh-client.ps1')
& (Join-Path $PSScriptRoot 'build\build-transfer-bridge.ps1')
if($Publish){
 & (Join-Path $PSScriptRoot 'native\build.ps1')
 if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
 & $dotnet publish $project -c Release -r win-x64 --self-contained true --disable-build-servers -p:RestorePackagesWithLockFile=true -o (Join-Path $PSScriptRoot 'dist\MyTermWindows-v1.2.10')
 if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
 Write-Output 'Published candidate. Validate/package/extract and accept it before running build/install-local.ps1 with the extracted directory.'
}else{& $dotnet build $project -c Release --disable-build-servers;if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}}
