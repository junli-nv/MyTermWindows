$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$toolchain=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'go-toolchain.json') -Raw|ConvertFrom-Json
$go=Join-Path $root 'tools\go\bin\go.exe'
if(-not(Test-Path -LiteralPath $go)){
    $archive=Join-Path $root ('tools\'+$toolchain.filename)
    if(-not(Test-Path -LiteralPath $archive)){Invoke-WebRequest -UseBasicParsing -Uri ('https://go.dev/dl/'+$toolchain.filename) -OutFile $archive}
    if((Get-FileHash -LiteralPath $archive).Hash.ToLower() -ne $toolchain.sha256 -or (Get-Item -LiteralPath $archive).Length -ne $toolchain.size){throw 'Pinned Go toolchain archive mismatch'}
    Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $root 'tools')
}
if((& $go version) -notlike ('*'+$toolchain.version+' windows/amd64')){throw 'Unexpected Go compiler version'}
$env:GOTOOLCHAIN='local'
$env:GOPATH=Join-Path $root 'tools\go-work'
$env:GOMODCACHE=Join-Path $root 'tools\go-modules'
$env:GOCACHE=Join-Path $root 'tools\go-cache'
$module=Join-Path $root 'transfer-bridge'
$output=Join-Path $root 'src\Transfer\MyTerm.Trzsz.exe'
& $go -C $module mod verify
if($LASTEXITCODE -ne 0){throw 'Transfer module checksum verification failed'}
& $go -C $module build -mod=readonly -trimpath -ldflags '-s -w' -o $output .
if($LASTEXITCODE -ne 0){throw 'Transfer bridge build failed'}
$metadata=[ordered]@{upstream='https://github.com/trzsz/trzsz-go';version='v1.2.1';go=$toolchain.version;mode='stream filter; no nested PTY';sha256=(Get-FileHash -LiteralPath $output).Hash.ToLower();sourceSha256=(Get-FileHash -LiteralPath (Join-Path $module 'main.go')).Hash.ToLower();moduleLockSha256=(Get-FileHash -LiteralPath (Join-Path $module 'go.sum')).Hash.ToLower()}
[IO.File]::WriteAllText((Join-Path $root 'src\Transfer\transfer-engine-info.json'),($metadata|ConvertTo-Json),(New-Object Text.UTF8Encoding($false)))
$manifest=foreach($name in @('MyTerm.Trzsz.exe','trz.exe','tsz.exe')){(Get-FileHash -LiteralPath (Join-Path $root ('src\Transfer\'+$name))).Hash.ToLower()+'  '+$name}
[IO.File]::WriteAllLines((Join-Path $root 'src\Transfer\manifest.sha256'),$manifest,(New-Object Text.UTF8Encoding($false)))
Write-Output ('PASS transfer filter: '+$metadata.sha256)
