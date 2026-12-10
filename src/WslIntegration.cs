using System.Diagnostics;
using System.IO;
using System.Text;
namespace MyTerm.Windows;

internal static class WslIntegration
{
    public static string Executable=>Path.Combine(Environment.SystemDirectory,"wsl.exe");
    // WSL parses its own raw command line and treats a quoted option as a Linux
    // command. Quote only arguments that actually need Windows escaping.
    internal static string ArgumentText(IEnumerable<string> arguments)=>string.Join(" ",arguments.Select(argument=>argument.Length>0&&!argument.Any(c=>char.IsWhiteSpace(c)||c=='"')?argument:WindowsCommandLine.Quote(argument)));
    internal static string CommandLine(IEnumerable<string> arguments)=>WindowsCommandLine.Quote(Executable)+" "+ArgumentText(arguments);
    public static string[] Arguments(AppSettings settings){var args=new List<string>();if(settings.WslDistribution.Length>0)args.AddRange(["--distribution",settings.WslDistribution]);args.AddRange(["--cd",settings.OptionsFor(LocalShell.Wsl).LinuxDirectory.Length>0?settings.OptionsFor(LocalShell.Wsl).LinuxDirectory:"~"]);return args.ToArray();}
    public static async Task<string[]> Distributions(AppSettings? settings=null)
    {
        var executable=settings==null?Executable:(settings with{LocalShell=LocalShell.Wsl}).ShellPath;
        if(!File.Exists(executable))return [];
        var info=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.Unicode,StandardErrorEncoding=Encoding.Unicode};info.ArgumentList.Add("--list");info.ArgumentList.Add("--quiet");
        using var process=Process.Start(info)??throw new IOException("无法检测 WSL 发行版。");var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(30));try{await process.WaitForExitAsync(deadline.Token);}catch(OperationCanceledException){process.Kill(true);throw new IOException("检测 WSL 发行版超时。");}
        var text=await stdout;var failure=await stderr;if(process.ExitCode!=0)throw new IOException(L10n.T("检测 WSL 发行版失败，退出码：")+process.ExitCode+Environment.NewLine+(failure.Length>0?failure:text).Replace("\0","").Trim());return ParseDistributions(text);
    }
    internal static string[] ParseDistributions(string text)=>text.Replace("\0","").Split(['\r','\n'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public static async Task EnsureAvailable(AppSettings settings){if(settings.OptionsFor(LocalShell.Wsl).UseCustomArguments)return;var installed=await Distributions(settings);if(installed.Length==0)throw new IOException("未检测到可用 WSL 发行版，请先安装 WSL 和 Linux 发行版。");if(settings.WslDistribution.Length>0&&!installed.Contains(settings.WslDistribution,StringComparer.OrdinalIgnoreCase))throw new IOException("所选 WSL 发行版未安装，请在设置中重新选择。");}
}
