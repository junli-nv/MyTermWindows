$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$source=Join-Path $root 'src'
function Get-SourceFiles([string]$directory){Get-ChildItem -LiteralPath $directory -File;foreach($child in Get-ChildItem -LiteralPath $directory -Directory | Where-Object {$_.Name -notin @('bin','obj')}){Get-SourceFiles $child.FullName}}
$files=@(Get-SourceFiles $source)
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
$nativeProject=[IO.File]::ReadAllText((Join-Path $root 'native\MyTerm.Native.vcxproj'))
if($nativeProject -match 'WebView|TerminalControlLib|UIHelpers|TerminalMUX'){throw 'Native HWND build must not pull in WinUI/browser UI helpers'}
if(@($files | Where-Object {$_.Extension -eq '.cs' -and [IO.File]::ReadAllText($_.FullName) -match 'PrintWindow\(|RenderTargetBitmap|PngBitmapEncoder'}).Count){throw 'Screenshot/pixel acceptance paths must not be reintroduced'}
Write-Output 'PASS minimal native HWND build and screenshot-free regression boundary'
