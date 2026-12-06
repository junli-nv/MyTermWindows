$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$directory=Join-Path $projectRoot 'src\Locales'
$result=New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
$base=Get-Content -Raw -Encoding UTF8 (Join-Path $directory 'en.json')|ConvertFrom-Json
foreach($property in $base.PSObject.Properties){$result[$property.Name]=[string]$property.Value}
Write-Output ('Checked standalone base English entries: '+$result.Count)
foreach($name in @('en.windows.json','en.settings.json')){$overrides=Get-Content -Raw -Encoding UTF8 (Join-Path $directory $name)|ConvertFrom-Json;foreach($property in $overrides.PSObject.Properties){$result[$property.Name]=[string]$property.Value}}
$missing=New-Object 'System.Collections.Generic.SortedSet[string]'
foreach($file in Get-ChildItem (Join-Path $projectRoot 'src') -Filter '*.cs'|Where-Object {$_.Name -notmatch 'Checks?|Fixture|L10n'}){
 foreach($match in [regex]::Matches([IO.File]::ReadAllText($file.FullName),'"((?:\\.|[^"\\])*)"')){
   if($match.Groups[1].Value -notmatch '[\u4e00-\u9fff]'){continue}
   try{$key=ConvertFrom-Json ('"'+$match.Groups[1].Value+'"')}catch{continue}
   if(-not $result.ContainsKey($key)){[void]$missing.Add($key)}
 }
}
foreach($file in Get-ChildItem (Join-Path $projectRoot 'src') -Filter '*.xaml'){
 foreach($match in [regex]::Matches([IO.File]::ReadAllText($file.FullName),'(?:Text|Content|Header|ToolTip|Tag|Title)="([^"]+)"')){
  $key=[Net.WebUtility]::HtmlDecode($match.Groups[1].Value)
  if($key -match '[\u4e00-\u9fff]' -and -not $result.ContainsKey($key)){[void]$missing.Add($key)}
 }
}
[IO.File]::WriteAllLines((Join-Path $projectRoot 'build\localization-missing.txt'),$missing,(New-Object Text.UTF8Encoding($false)))
Write-Output ('Windows-specific strings remaining: '+$missing.Count)
