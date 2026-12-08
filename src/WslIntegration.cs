using System.Diagnostics;
using System.IO;
using System.Text;
namespace MyTerm.Windows;

internal static class WslIntegration
{
    public static string Executable=>Path.Combine(Environment.SystemDirectory,"wsl.exe");
    public static string[] Arguments(AppSettings settings){var args=new List<string>();if(settings.WslDistribution.Length>0)args.AddRange(["--distribution",settings.WslDistribution]);args.AddRange(["--cd",settings.LocalDirectory.Length>0?settings.WorkingDirectory:"~"]);return args.ToArray();}
    public static async Task<string[]> Distributions()
    {
        if(!File.Exists(Executable))return [];
        var info=new ProcessStartInfo(Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.Unicode,StandardErrorEncoding=Encoding.Unicode};info.ArgumentList.Add("--list");info.ArgumentList.Add("--quiet");
        using var process=Process.Start(info)??throw new IOException("无法检测 WSL 发行版。");var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(8));try{await process.WaitForExitAsync(deadline.Token);}catch(OperationCanceledException){process.Kill(true);throw new IOException("检测 WSL 发行版超时。");}
        var text=await stdout;await stderr;return process.ExitCode==0?ParseDistributions(text):[];
    }
    internal static string[] ParseDistributions(string text)=>text.Replace("\0","").Split(['\r','\n'],StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public static async Task EnsureAvailable(AppSettings settings){var installed=await Distributions();if(installed.Length==0)throw new IOException("未检测到可用 WSL 发行版，请先安装 WSL 和 Linux 发行版。");if(settings.WslDistribution.Length>0&&!installed.Contains(settings.WslDistribution,StringComparer.OrdinalIgnoreCase))throw new IOException("所选 WSL 发行版未安装，请在设置中重新选择。");}
}
