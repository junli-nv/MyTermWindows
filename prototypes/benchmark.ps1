param([int]$Repetitions=3,[int[]]$Counts=@(1,10))
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$report=Join-Path $root 'dist\NativePrototype\benchmark-results.json'
$results=@()
foreach($count in $Counts){foreach($repeat in 1..$Repetitions){foreach($backend in @('native','browser')){
 $directory=Join-Path $root ('dist\NativePrototype\'+$backend)
 $name=if($backend -eq 'native'){'MyTerm.NativePrototype.exe'}else{'MyTerm.BrowserBaseline.exe'}
 $ready=Join-Path $directory 'bench-ready.json';$stop=Join-Path $directory 'bench-stop'
 foreach($file in @($ready,$stop)){if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file}}
 $watch=[Diagnostics.Stopwatch]::StartNew();$process=Start-Process -FilePath (Join-Path $directory $name) -ArgumentList ('--bench='+$count) -WorkingDirectory $directory -WindowStyle Normal -PassThru
 try{
  while(-not(Test-Path -LiteralPath $ready)){if($process.HasExited){throw ('Benchmark exited before readiness: '+$backend)};if($watch.Elapsed.TotalSeconds -gt 30){throw ('Benchmark timed out: '+$backend)};Start-Sleep -Milliseconds 40}
  $readyMs=$watch.ElapsedMilliseconds
  Start-Sleep -Seconds 2
  $samples=@()
  foreach($sample in 1..3){
   $all=@(Get-CimInstance Win32_Process);$ids=New-Object 'System.Collections.Generic.HashSet[int]';[void]$ids.Add($process.Id)
   do{$added=$false;foreach($row in $all){if($ids.Contains([int]$row.ParentProcessId) -and $ids.Add([int]$row.ProcessId)){$added=$true}}}while($added)
   $members=@($all|Where-Object {$ids.Contains([int]$_.ProcessId)})
   $measured=@($members|ForEach-Object {Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue})
   $samples+=[pscustomobject]@{PrivateBytes=($measured|Measure-Object PrivateMemorySize64 -Sum).Sum;WorkingSetBytes=($measured|Measure-Object WorkingSet64 -Sum).Sum;Processes=@($members|Select-Object Name,ProcessId,ParentProcessId)}
   Start-Sleep -Milliseconds 250
  }
  $results+=[pscustomobject]@{Backend=$backend;Sessions=$count;Repeat=$repeat;LaunchToReadyMs=$readyMs;PrivateBytes=($samples|Measure-Object PrivateBytes -Average).Average;WorkingSetBytes=($samples|Measure-Object WorkingSetBytes -Average).Average;Samples=$samples}
  [IO.File]::WriteAllText($report,($results|ConvertTo-Json -Depth 8),(New-Object Text.UTF8Encoding($false)))
  Write-Output ($backend+' sessions='+$count+' repeat='+$repeat+' readyMs='+$readyMs+' privateMiB='+[Math]::Round($results[-1].PrivateBytes/1MB,1))
 }finally{[IO.File]::WriteAllText($stop,'stop');if(-not $process.WaitForExit(8000)){$process.Kill()}}
}}}
