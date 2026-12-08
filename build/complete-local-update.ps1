param(
 [Parameter(Mandatory=$true)][string]$SourceDirectory,
 [Parameter(Mandatory=$true)][string]$ManifestPath,
 [Parameter(Mandatory=$true)][string]$ExpectedManifestSha256
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dist=[IO.Path]::GetFullPath((Join-Path $root 'dist'))
$source=[IO.Path]::GetFullPath($SourceDirectory)
$target=Join-Path $dist 'MyTermWindows'
$status=Join-Path $PSScriptRoot 'local-update-status.txt'
try{
 if(-not $source.StartsWith($dist+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Update source must stay within workspace dist'}
 if((Get-FileHash -LiteralPath $ManifestPath).Hash -ne $ExpectedManifestSha256){throw 'Accepted manifest changed'}
 $wanted=[version](Get-Item -LiteralPath (Join-Path $source 'MyTerm.Windows.exe')).VersionInfo.FileVersion
 [IO.File]::WriteAllText($status,'WAITING: active installed sessions are preserved; waiting for application exit.')
 $deadline=[DateTime]::UtcNow.AddHours(24)
 while([DateTime]::UtcNow -lt $deadline){
  $running=@(Get-CimInstance Win32_Process -Filter "Name='MyTerm.Windows.exe'"|Where-Object {$_.ExecutablePath -and $_.ExecutablePath.StartsWith($target+'\',[StringComparison]::OrdinalIgnoreCase)})
  if($running.Count -eq 0){break};Start-Sleep -Milliseconds 500
 }
 if($running.Count){throw 'Timed out waiting for active sessions; installation was not changed'}
 if(Test-Path -LiteralPath (Join-Path $target 'MyTerm.Windows.exe')){if([version](Get-Item -LiteralPath (Join-Path $target 'MyTerm.Windows.exe')).VersionInfo.FileVersion -ge $wanted){[IO.File]::WriteAllText($status,'SKIPPED: this version or a newer version is already installed.');exit 0}}
 foreach($line in Get-Content -LiteralPath $ManifestPath){if(-not $line){continue};$parts=$line -split '  ',2;$file=[IO.Path]::GetFullPath((Join-Path $source $parts[1]));if(-not $file.StartsWith($source+'\',[StringComparison]::OrdinalIgnoreCase) -or (Get-FileHash -LiteralPath $file).Hash -ne $parts[0]){throw 'Accepted portable files changed'}}
 & (Join-Path $PSScriptRoot 'install-local.ps1') -SourceDirectory $source
 foreach($line in Get-Content -LiteralPath $ManifestPath){if(-not $line){continue};$parts=$line -split '  ',2;$file=[IO.Path]::GetFullPath((Join-Path $target $parts[1]));if(-not $file.StartsWith($target+'\',[StringComparison]::OrdinalIgnoreCase) -or (Get-FileHash -LiteralPath $file).Hash -ne $parts[0]){throw 'Installed files differ from accepted archive'}}
 [IO.File]::WriteAllText($status,'INSTALLED: '+$wanted+'; all accepted file hashes verified; stable desktop shortcut retained.')
}catch{[IO.File]::WriteAllText($status,'FAILED: '+$_.Exception.Message);throw}
