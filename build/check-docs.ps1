$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$documents=@(Get-ChildItem -LiteralPath (Join-Path $root 'docs') -Filter '*.md' -File)
foreach($name in @('README.md','README.en.md','README.zh-CN.md','AGENTS.md','WINDOWS_CODEX_HANDOFF.md','VALIDATION.md')){$documents+=Get-Item -LiteralPath (Join-Path $root $name)}
[xml]$project=Get-Content -LiteralPath (Join-Path $root 'src\MyTerm.Windows.csproj') -Raw
$version=[string]$project.Project.PropertyGroup.Version
foreach($document in $documents){
    $content=[IO.File]::ReadAllText($document.FullName)
    foreach($match in [regex]::Matches($content,'\]\(([^)]+)\)')){
        $target=($match.Groups[1].Value -split '#',2)[0]
        if(-not $target -or $target -match '^[A-Za-z][A-Za-z0-9+.-]*:' -or $target.StartsWith('/')){continue}
        if(-not(Test-Path -LiteralPath (Join-Path $document.DirectoryName $target))){throw ('Broken document link in '+$document.Name+': '+$target)}
    }
    foreach($match in [regex]::Matches($content,'build/[A-Za-z0-9_.-]+\.(?:ps1|py)')){
        if(-not(Test-Path -LiteralPath (Join-Path $root $match.Value))){throw ('Missing script in '+$document.Name+': '+$match.Value)}
    }
    if($document.Name -like 'README*' -and ($content -split '\r?\n',2)[0] -notmatch ('^# MyTerm Windows '+[regex]::Escape($version)+'(?:\s|$)')){throw ('Stale README version: '+$document.Name)}
    if($content -match '(?i)This is a Windows preview|Windows 0\.6 handoff|PARITY(?:-AUDIT[^/)]*)?\.(?:en|zh-CN)\.md|import-locales\.ps1') {throw ('Retired documentation guidance in '+$document.Name)}
    if($document.Name -match '\.(en|zh-CN)\.md$'){
        $other=if($Matches[1] -eq 'en'){$document.Name -replace '\.en\.md$','.zh-CN.md'}else{$document.Name -replace '\.zh-CN\.md$','.en.md'}
        if(-not(Test-Path -LiteralPath (Join-Path $document.DirectoryName $other))){throw ('Missing bilingual counterpart: '+$other)}
    }
}
if(@(Get-ChildItem -LiteralPath (Join-Path $root 'docs') -Filter 'PARITY*.md').Count){throw 'Retired platform-comparison docs must not ship as current documentation'}
Write-Output ('PASS documentation: '+$documents.Count+' files, bilingual pairs, versions, local links and script references')
