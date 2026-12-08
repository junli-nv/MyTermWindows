using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
namespace MyTerm.Windows;


internal static class CodexIntegration
{
    internal const string DisableMyTermMcp="mcp_servers.myterm={enabled=false,required=false,command=\"cmd.exe\",args=[]}";
    public static string ResolveExecutable(string? configured=null)
    {
        configured??=SettingsStore.Current.CodexExecutable;
        if(!string.IsNullOrWhiteSpace(configured)){
            var full=Path.GetFullPath(ServerProfile.ExpandPath(configured));
            if(!File.Exists(full)||!full.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new FileNotFoundException("请选择有效的 Codex CLI 可执行文件（codex.exe）。",full);
            return full;
        }
        foreach(var directory in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)){
            if(!Path.IsPathFullyQualified(directory.Trim('"')))continue;
            var candidate=Path.Combine(directory.Trim('"'),"codex.exe");
            if(File.Exists(candidate))return candidate;
        }
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","OpenAI","Codex");
        if(Directory.Exists(root)){
            var candidate=Directory.GetDirectories(root).OrderByDescending(path=>Version.TryParse(Path.GetFileName(path),out var version)?version:new Version()).Select(path=>Path.Combine(path,"bin","codex.exe")).FirstOrDefault(File.Exists);
            if(candidate!=null)return candidate;
        }
        throw new FileNotFoundException("未找到 Codex CLI。请先安装，或在设置 → 终端中选择 codex.exe。");
    }
    public static string WorkingDirectory=>string.IsNullOrWhiteSpace(SettingsStore.Current.CodexDirectory)?SettingsStore.Current.WorkingDirectory:ServerProfile.ExpandPath(SettingsStore.Current.CodexDirectory);
    public static string ToolPath(string executable,string directory)
    {
        var bin=Path.GetDirectoryName(executable)!;
        var paths=new[]{bin,Path.GetFullPath(Path.Combine(bin,"..","codex-path")),Path.Combine(directory,"tools","dotnet")}.Where(Directory.Exists);
        return string.Join(Path.PathSeparator,paths);
    }
    public static string[] TerminalArguments(string executable,string directory,string action="new")
    {
        if(!Directory.Exists(directory))throw new DirectoryNotFoundException("Codex 项目目录不存在，请重新选择项目目录。");
        var args=new List<string>{"-c","cli_auth_credentials_store=\"file\""};
        if(action=="login"){args.AddRange(["login","--device-auth"]);return args.ToArray();}
        if(action is not ("new" or "resume"))throw new ArgumentException("未知 Codex 操作。");
        args.AddRange(["--cd",directory,"--sandbox","workspace-write","--ask-for-approval","on-request","-c",DisableMyTermMcp]);
        if(action=="resume")args.Add("resume");
        return args.ToArray();
    }
}
