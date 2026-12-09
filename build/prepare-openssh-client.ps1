$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$root=Split-Path $PSScriptRoot -Parent
$pin=Get-Content (Join-Path $PSScriptRoot 'openssh-client.json') -Raw|ConvertFrom-Json
$cache=Join-Path $root 'tools\openssh-download'
$archive=Join-Path $cache 'OpenSSH-Win64.zip'
$output=Join-Path $root 'tools\openssh-client\output'
New-Item -ItemType Directory -Path $cache,$output -Force|Out-Null
if(-not(Test-Path $archive)) { Invoke-WebRequest -UseBasicParsing $pin.url -OutFile $archive }
if((Get-Item $archive).Length -ne $pin.archiveBytes -or (Get-FileHash $archive).Hash -ne $pin.archiveSha256){throw 'Pinned OpenSSH archive size/hash mismatch; refusing dependency'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead($archive)
try{
 foreach($item in $pin.files.PSObject.Properties){
  if([IO.Path]::GetFileName($item.Name) -ne $item.Name){throw 'Unexpected dependency filename'}
  $entry=$zip.GetEntry('OpenSSH-Win64/'+$item.Name)
  if(-not $entry){throw ('Missing official client file: '+$item.Name)}
  $destination=Join-Path $output $item.Name
  if(-not(Test-Path $destination) -or (Get-FileHash $destination).Hash -ne $item.Value){[IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$destination,$true)}
  if((Get-FileHash $destination).Hash -ne $item.Value){throw ('OpenSSH file hash mismatch: '+$item.Name)}
 }
}finally{$zip.Dispose()}
# Only the explicit client allowlist is redistributed. No daemon, agent service or installer.
foreach($file in Get-ChildItem $output -File){if($file.Name -ne 'openssh-client-info.json' -and $file.Name -notin $pin.files.PSObject.Properties.Name){throw ('Unexpected file in client output: '+$file.Name)}}
[IO.File]::WriteAllText((Join-Path $output 'openssh-client-info.json'),($pin|ConvertTo-Json -Depth 5),(New-Object Text.UTF8Encoding($false)))
Write-Output ('PASS pinned bundled OpenSSH client '+$pin.version+'; client-only files and licenses verified')
