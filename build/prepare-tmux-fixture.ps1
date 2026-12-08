param([string]$CygwinRoot='C:\cygwin64')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$destination=Join-Path $root 'tools\tmux-fixture'
if(-not(Test-Path -LiteralPath (Join-Path $CygwinRoot 'bin\cygwin1.dll'))){throw 'Install Cygwin separately before preparing this isolated test fixture'}
if(-not(Test-Path -LiteralPath (Join-Path $CygwinRoot 'bin\script.exe')) -or -not(Test-Path -LiteralPath (Join-Path $CygwinRoot 'bin\zstd.exe'))){throw 'Cygwin script and zstd are required for the real PTY fixture'}
New-Item -ItemType Directory -Path $destination -Force|Out-Null
# Pinned test tools only: not application dependencies, not bundled in portable ZIP.
# Cygwin labels tmux 3.7b as a test package. Do not mislabel it as stable tmux.
$packages=@(
    @{package='tmux';source='x86_64/release/tmux/tmux-3.7b-1-x86_64.tar.zst';size=516457;sha512='ef271fd445dbeedbb8f5b48fe6951a4cabb21d365e0763ee2dc03188525f980cb7daf267bfcf7724e8ee047c98f976fdf4149febd003a7064957959861a25df8'},
    @{package='libevent2.1_7';source='x86_64/release/libevent/libevent2.1_7/libevent2.1_7-2.1.13-1-x86_64.tar.xz';size=0;sha512='644f52ddc95137748988fe2e871d62b5827c6cc4d4d82ead38241ef6abfb3bed26ef590f6afd843c71dee3e75541f7469a98696af8ccbaa501357b92ef5bd61e'},
    @{package='libncursesw10';source='x86_64/release/ncurses/libncursesw10/libncursesw10-6.5+20240427-1.tar.xz';size=0;sha512='08102f7a7083cb5663fecc46d819f2ece4123444a8f94c42300f03f7eebd40395f556c44b22ab58bf57321b44d9b8fb8b19358e535c7500d36e52d48b05dcca8'}
)
$oldPath=$env:PATH
try{
    $env:PATH=(Join-Path $CygwinRoot 'bin')+';'+$env:PATH
    foreach($package in $packages){
        $archive=Join-Path $destination ([IO.Path]::GetFileName($package.source))
        if(-not(Test-Path -LiteralPath $archive)){Invoke-WebRequest -Uri ('https://mirrors.ustc.edu.cn/cygwin/'+$package.source) -OutFile $archive -UseBasicParsing}
        if((Get-FileHash -LiteralPath $archive -Algorithm SHA512).Hash.ToLower() -ne $package.sha512 -or ($package.size -gt 0 -and (Get-Item -LiteralPath $archive).Length -ne $package.size)){throw ('Fixture archive verification failed: '+$package.package)}
    }
    [IO.File]::WriteAllText((Join-Path $destination 'manifest.json'),($packages|ConvertTo-Json -Depth 4),(New-Object Text.UTF8Encoding($false)))
    @'
import sys,json,pathlib,subprocess,io,tarfile
root=pathlib.Path(sys.argv[1]);cygwin=pathlib.Path(sys.argv[2]);target=root/'usr'/'bin';target.mkdir(parents=True,exist_ok=True)
required={'tmux.exe','cygevent-2-1-7.dll','cygncursesw-10.dll'};found=set()
for item in json.loads((root/'manifest.json').read_text('utf-8-sig')):
 archive=root/pathlib.PurePosixPath(item['source']).name
 if archive.suffix=='.zst':
  data=subprocess.run([str(cygwin/'bin'/'zstd.exe'),'-d','-q','-c',str(archive)],check=True,stdout=subprocess.PIPE,timeout=30).stdout
  stream=tarfile.open(fileobj=io.BytesIO(data))
 else: stream=tarfile.open(archive)
 with stream:
  for member in stream.getmembers():
   name=pathlib.PurePosixPath(member.name).name
   if member.isfile() and member.name.startswith('usr/bin/') and name in required:
    (target/name).write_bytes(stream.extractfile(member).read());found.add(name)
assert found==required, 'Incomplete test fixture binaries'
'@ | python - $destination $CygwinRoot
    if($LASTEXITCODE -ne 0){throw 'Fixture file extraction failed'}
    $env:PATH=(Join-Path $destination 'usr\bin')+';'+$env:PATH
    & (Join-Path $destination 'usr\bin\tmux.exe') -V
    if($LASTEXITCODE -ne 0){throw 'Isolated tmux cannot start'}
}finally{$env:PATH=$oldPath}
