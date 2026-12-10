# Compatible with Windows PowerShell 5.1. No administrator rights required.
[CmdletBinding()]
param(
    [string]$OutputDirectory = $PSScriptRoot,
    [string]$Distribution = '',
    [string]$StartDirectory = '',
    [switch]$SkipLinuxProbes,
    [switch]$SelfTest
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

function Quote-Argument([string]$Value) {
    '"' + [regex]::Replace([regex]::Replace($Value, '(\\*)"', '$1$1\"'), '(\\+)$', '$1$1') + '"'
}

function Decode-Output([byte[]]$Bytes) {
    if ($Bytes.Length -eq 0) { return '' }
    $zeros = 0
    for ($i=1; $i -lt [Math]::Min($Bytes.Length,2048); $i+=2) { if ($Bytes[$i] -eq 0) { $zeros++ } }
    if (($Bytes.Length -ge 2 -and $Bytes[0] -eq 255 -and $Bytes[1] -eq 254) -or $zeros -gt [Math]::Min($Bytes.Length,2048)/8) {
        return [Text.Encoding]::Unicode.GetString($Bytes).TrimStart([char]0xfeff)
    }
    try { return (New-Object Text.UTF8Encoding($false,$true)).GetString($Bytes).TrimStart([char]0xfeff) }
    catch { return [Text.Encoding]::GetEncoding([Globalization.CultureInfo]::CurrentCulture.TextInfo.OEMCodePage).GetString($Bytes) }
}

function Run-Probe([string]$Name, [string]$Executable, [string[]]$Arguments, [int]$TimeoutSeconds = 15, [bool]$MyTermEnvironment = $false) {
    Write-Host ('Checking: ' + $Name)
    $result = [ordered]@{ Name=$Name; Executable=$Executable; Arguments=$Arguments; TimeoutSeconds=$TimeoutSeconds; MyTermEnvironment=$MyTermEnvironment; ExitCode=$null; TimedOut=$false; Stdout=''; Stderr=''; Error='' }
    $process = New-Object Diagnostics.Process
    try {
        $info = New-Object Diagnostics.ProcessStartInfo
        $info.FileName = $Executable
        $info.Arguments = (($Arguments | ForEach-Object { Quote-Argument $_ }) -join ' ')
        $info.UseShellExecute = $false
        $info.CreateNoWindow = $true
        $info.RedirectStandardInput = $true
        $info.RedirectStandardOutput = $true
        $info.RedirectStandardError = $true
        $info.WorkingDirectory = [Environment]::GetFolderPath('UserProfile')
        if ($StartDirectory) { $info.WorkingDirectory = $StartDirectory }
        if ($MyTermEnvironment) {
            $info.EnvironmentVariables['TERM'] = 'xterm-256color'
            $info.EnvironmentVariables['COLORTERM'] = 'truecolor'
            $info.EnvironmentVariables['TERM_PROGRAM'] = 'MyTerm'
            $info.EnvironmentVariables.Remove('NO_COLOR')
        }
        $process.StartInfo = $info
        if (-not $process.Start()) { throw 'Process did not start.' }
        $process.StandardInput.Close()
        $outBytes = New-Object IO.MemoryStream
        $errBytes = New-Object IO.MemoryStream
        $stdout = $process.StandardOutput.BaseStream.CopyToAsync($outBytes)
        $stderr = $process.StandardError.BaseStream.CopyToAsync($errBytes)
        if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
            $result.TimedOut = $true
            # Kill only this probe client, never terminate/shutdown a WSL distro.
            $process.Kill()
            [void]$process.WaitForExit(3000)
        }
        if ($process.HasExited) { $result.ExitCode = $process.ExitCode }
        if ($stdout.Wait(2000)) { $result.Stdout = Decode-Output $outBytes.ToArray() } else { $result.Error += 'stdout did not close; ' }
        if ($stderr.Wait(2000)) { $result.Stderr = Decode-Output $errBytes.ToArray() } else { $result.Error += 'stderr did not close; ' }
        foreach ($key in @('Stdout','Stderr')) {
            if ($result[$key].Length -gt 65536) { $result[$key] = $result[$key].Substring(0,65536) + "`n[truncated]" }
        }
    } catch {
        $result.Error += $_.Exception.Message
    } finally {
        $process.Dispose()
    }
    [pscustomobject]$result
}

if ($SelfTest) {
    $powershell = Join-Path ([Environment]::SystemDirectory) 'WindowsPowerShell\v1.0\powershell.exe'
    $test = Run-Probe 'Synthetic stdout/stderr and exit code' $powershell @('-NoProfile','-Command',"[Console]::WriteLine('MYTERM_OUT'); [Console]::Error.WriteLine('MYTERM_ERR'); exit 7")
    if ($test.ExitCode -ne 7 -or $test.Stdout -notmatch 'MYTERM_OUT' -or $test.Stderr -notmatch 'MYTERM_ERR') { throw 'Output collection self-test failed.' }
    $test = Run-Probe 'Synthetic timeout' $powershell @('-NoProfile','-Command','Start-Sleep -Seconds 10') 1
    if (-not $test.TimedOut) { throw 'Timeout self-test failed.' }
    $test = Run-Probe 'Synthetic missing executable' (Join-Path $PSScriptRoot 'not-a-real-program.exe') @()
    if (-not $test.Error) { throw 'Missing-program self-test failed.' }
    $unicode = 'MYTERM_' + [char]0x4e2d + [char]0x6587
    if ((Decode-Output ([Text.Encoding]::Unicode.GetBytes($unicode))) -cne $unicode) { throw 'Unicode self-test failed.' }
    Write-Host 'PASS: output, stderr, exit code, timeout, missing executable. No WSL invoked.'
    return
}

if ($Distribution -match '[\x00-\x1f]' -or $Distribution.Length -gt 100) { throw 'Invalid distribution name.' }
if ($StartDirectory -and -not (Test-Path -LiteralPath $StartDirectory -PathType Container)) { throw 'StartDirectory must be an existing Windows directory.' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
[void][IO.Directory]::CreateDirectory($OutputDirectory)
$context = if ($env:TERM_PROGRAM -eq 'MyTerm') { 'MyTerm' } else { 'External' }
$name = 'MyTermWindows-WSL-' + $context + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,6)
$folder = Join-Path $OutputDirectory $name
[void][IO.Directory]::CreateDirectory($folder)
$system = [Environment]::SystemDirectory
if ([Environment]::Is64BitOperatingSystem -and -not [Environment]::Is64BitProcess) { $system = Join-Path $env:SystemRoot 'Sysnative' }
$wsl = Join-Path $system 'wsl.exe'
$bash = Join-Path $system 'bash.exe'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
$report = [ordered]@{
    Time = (Get-Date).ToString('o')
    Context = $context
    Windows = [Environment]::OSVersion.VersionString
    PowerShell = $PSVersionTable.PSVersion.ToString()
    Is64BitOS = [Environment]::Is64BitOperatingSystem
    Is64BitProcess = [Environment]::Is64BitProcess
    Elevated = $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
    WslPath = $wsl
    WslExists = [IO.File]::Exists($wsl)
    BashPath = $bash
    BashExists = [IO.File]::Exists($bash)
    Distribution = $Distribution
    StartDirectory = $StartDirectory
    ParentTerm = $env:TERM
    ParentTermProgram = $env:TERM_PROGRAM
    Probes = @()
    Notes = 'Fixed diagnostic commands only. No settings, histories, keys, passwords, tokens or full environment dump are read. Linux probes can start the selected/default distro. No installation/update/reset/shutdown/unregister commands are run. Output is not anonymized. Redirected probes do not reproduce MyTerm ConPTY rendering.'
}
$identity.Dispose()
$where = Join-Path $system 'where.exe'
$report.Probes += Run-Probe 'CMD resolution of wsl.exe' $where @('wsl.exe')
$report.Probes += Run-Probe 'CMD resolution of bash.exe' $where @('bash.exe')
if ($report.WslExists) {
    $list = Run-Probe 'MyTerm distribution detection: exact 8 second deadline' $wsl @('--list','--quiet') 8
    $report.Probes += $list
    $report.Probes += Run-Probe 'WSL version' $wsl @('--version')
    $report.Probes += Run-Probe 'WSL status' $wsl @('--status')
    $report.Probes += Run-Probe 'Distribution list with longer deadline' $wsl @('--list','--quiet') 30
    $report.Probes += Run-Probe 'Detailed distribution list' $wsl @('--list','--verbose')
    $report.Probes += Run-Probe 'Supported WSL arguments' $wsl @('--help')
    if (-not $SkipLinuxProbes) {
        $prefix = @()
        if ($Distribution) { $prefix = @('--distribution',$Distribution) }
        # Bypass user shell startup files; do not read Linux user files or history.
        $linux = 'printf "MYTERM_WSL_PROBE_OK\n"; if [ "$PWD" = "$HOME" ]; then printf "cwd=home\n"; else printf "cwd=other\n"; fi; if [ -t 0 ]; then printf "stdin=tty\n"; else printf "stdin=redirected\n"; fi'
        $execution = @('--exec','/bin/sh','-c',$linux)
        $report.Probes += Run-Probe 'Linux command without --cd' $wsl ($prefix + $execution) 30
        $directory = if ($StartDirectory) { $StartDirectory } else { '~' }
        $report.Probes += Run-Probe 'Linux command with MyTerm --cd arguments' $wsl ($prefix + @('--cd',$directory) + $execution) 30
        $report.Probes += Run-Probe 'Same arguments with MyTerm terminal environment' $wsl ($prefix + @('--cd',$directory) + $execution) 30 $true
    }
}
$utf8 = New-Object Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $folder 'report.json'),($report | ConvertTo-Json -Depth 8),$utf8)
$summary = New-Object Text.StringBuilder
[void]$summary.AppendLine('MyTerm Windows WSL diagnostics')
[void]$summary.AppendLine(('Context: ' + $context + '; Windows: ' + $report.Windows + '; elevated: ' + $report.Elevated))
foreach ($probe in $report.Probes) {
    [void]$summary.AppendLine("`n=== " + $probe.Name + ' ===')
    [void]$summary.AppendLine(('Executable: ' + $probe.Executable))
    [void]$summary.AppendLine(('Arguments: ' + (($probe.Arguments | ForEach-Object { Quote-Argument $_ }) -join ' ')))
    [void]$summary.AppendLine(('ExitCode: ' + $probe.ExitCode + '; timed out: ' + $probe.TimedOut))
    [void]$summary.AppendLine(('ERROR: ' + $probe.Error))
    [void]$summary.AppendLine(('STDOUT: ' + $probe.Stdout))
    [void]$summary.AppendLine(('STDERR: ' + $probe.Stderr))
}
[IO.File]::WriteAllText((Join-Path $folder 'report.txt'),$summary.ToString(),$utf8)
$zip = Join-Path $OutputDirectory ($name + '.zip')
Compress-Archive -Path (Join-Path $folder '*') -DestinationPath $zip
Write-Host "`nDONE. Send this ZIP back:"
Write-Host $zip
Write-Host 'The ZIP contains command outputs, distribution names and paths; no anonymization is performed.'
