param([Parameter(Mandatory=$true)][string]$Directory)
$ErrorActionPreference='Stop'
$pin=Get-Content (Join-Path $PSScriptRoot 'openssh-client.json') -Raw|ConvertFrom-Json
$metadata=Get-Content (Join-Path $Directory 'openssh-client-info.json') -Raw|ConvertFrom-Json
if($metadata.version -ne $pin.version -or $metadata.archiveSha256 -ne $pin.archiveSha256){throw 'Bundled OpenSSH provenance mismatch'}
foreach($item in $pin.files.PSObject.Properties){if((Get-FileHash (Join-Path $Directory $item.Name)).Hash -ne $item.Value -or $metadata.files.($item.Name) -ne $item.Value){throw ('Bundled OpenSSH hash mismatch: '+$item.Name)}}
foreach($file in Get-ChildItem $Directory -File){if($file.Name -ne 'openssh-client-info.json' -and $file.Name -notin $pin.files.PSObject.Properties.Name){throw ('Unexpected client component: '+$file.Name)}}
Write-Output 'PASS bundled OpenSSH provenance, client-only allowlist and all file hashes'
