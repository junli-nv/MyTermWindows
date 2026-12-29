param([ValidateSet('All','Core','Smoke','SSH','UI','Performance','Mouse','Tmux','RealCodex')][string]$Suite='All')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$output=Join-Path $root 'dist\Verified MyTerm 2.1.0\MyTermWindows'
$progress=Join-Path $PSScriptRoot 'final-acceptance-v2.1.0-progress.json'
$exitFile=Join-Path $PSScriptRoot 'final-acceptance-v2.1.0.exit'
$plan=if($Suite -eq 'All'){@('Core','Smoke','RealCodex','SSH','UI','Performance','Mouse','Tmux')}else{@($Suite)}
$rows=New-Object 'System.Collections.Generic.List[object]'
if($Suite -ne 'All' -and (Test-Path -LiteralPath $progress)){foreach($row in (Get-Content -LiteralPath $progress -Raw|ConvertFrom-Json)){if($row.suite -ne $Suite){$rows.Add($row)}}}
foreach($name in $plan){
 $watch=[Diagnostics.Stopwatch]::StartNew()
 try{
  $running=@(Get-CimInstance Win32_Process|Where-Object {$_.ExecutablePath -and $_.ExecutablePath.StartsWith($output+'\',[StringComparison]::OrdinalIgnoreCase)})
  if($running.Count){throw 'Extracted test package still has running processes; do not overlap GUI suites'}
  if($name -eq 'RealCodex'){
   $process=Start-Process -FilePath (Join-Path $output 'MyTerm.Windows.exe') -ArgumentList @('--self-test','--codex-background-real-check') -WorkingDirectory $output -WindowStyle Hidden -PassThru
   if(-not $process.WaitForExit(90000)){throw 'Real CLI metadata check exceeded 90 seconds'}
   if($process.ExitCode -ne 0){throw 'Real CLI background metadata/renewal failed'}
   if(-not(Select-String -LiteralPath (Join-Path $output 'codex-background-real-result.txt') -SimpleMatch 'PASS real CLI background metadata and renewal complete; no model turn requested' -Quiet)){throw 'Real CLI completion marker missing'}
  }elseif($name -eq 'SSH'){& (Join-Path $PSScriptRoot 'validate-v2.1.0.ps1') -OutputDirectory $output -Ssh}
  else{& (Join-Path $PSScriptRoot 'validate-v2.1.0.ps1') -OutputDirectory $output -Suite $name}
  $rows.Add([pscustomobject]@{suite=$name;exit=0;seconds=$watch.Elapsed.TotalSeconds})
 }catch{
  $rows.Add([pscustomobject]@{suite=$name;exit=1;seconds=$watch.Elapsed.TotalSeconds})
  [IO.File]::WriteAllText($progress,(ConvertTo-Json -InputObject ($rows.ToArray()) -Depth 8))
  [IO.File]::WriteAllText($exitFile,'1')
  throw
 }
 [IO.File]::WriteAllText($progress,(ConvertTo-Json -InputObject ($rows.ToArray()) -Depth 8))
 Write-Output ('PASS final extracted '+$name+' seconds='+$watch.Elapsed.TotalSeconds)
}
$required=@('Core','Smoke','RealCodex','SSH','UI','Performance','Mouse','Tmux')
if(@($rows|Where-Object {$_.exit -ne 0}).Count -eq 0 -and @($required|Where-Object {$_ -notin @($rows|ForEach-Object suite)}).Count -eq 0){[IO.File]::WriteAllText($exitFile,'0');Write-Output 'PASS all seven extracted suites and real CLI metadata'}
