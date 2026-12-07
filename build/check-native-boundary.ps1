$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$source=Join-Path $root 'src'
$files=@(Get-ChildItem -LiteralPath $source -Recurse -File | Where-Object {$_.FullName -notmatch '[\\/](bin|obj)[\\/]'})
$unexpected=@($files | Where-Object {$_.Extension -in @('.html','.htm','.css','.js','.ts')})
if($unexpected.Count){throw 'Browser assets found in native application source'}
[xml]$project=Get-Content -LiteralPath (Join-Path $source 'MyTerm.Windows.csproj') -Raw
$packages=@($project.Project.ItemGroup.PackageReference | ForEach-Object {$_.Include})
if($packages -match '(?i)WebView|CefSharp|Electron|xterm'){throw 'Browser package dependency found'}
$lock=Get-Content -LiteralPath (Join-Path $source 'packages.lock.json') -Raw
if($lock -match '(?i)"(?:Microsoft\.Web\.WebView2|CefSharp[^"\r\n]*|ElectronNET[^"\r\n]*)"\s*:'){throw 'Browser dependency found in locked restore graph'}
foreach($file in $files | Where-Object {$_.Extension -eq '.cs'}){
    $code=[IO.File]::ReadAllText($file.FullName)
    if($code -match 'using\s+Microsoft\.Web\.WebView2|CoreWebView2\s+[A-Za-z_]|new\s+WebView2\s*\('){throw ('Browser implementation found: '+$file.Name)}
}
Write-Output 'PASS native architecture boundary: no browser assets, implementation or package dependencies'
