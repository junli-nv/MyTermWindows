using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
namespace MyTerm.Windows;
public static class SshTools
{
    public static string ClientDirectory=>Path.Combine(AppContext.BaseDirectory,"OpenSSH");
    public static string Executable=>ClientTool("ssh.exe");
    public static string KeygenExecutable=>ClientTool("ssh-keygen.exe");
    private static string ClientTool(string name)
    {
        var path=Path.Combine(ClientDirectory,name);
        if(!File.Exists(path))throw new FileNotFoundException(L10n.T("随包 OpenSSH 客户端不完整，请重新完整解压 MyTerm。"),path);
        return path;
    }
    public static string DefaultConfig=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh","config");
    public static async Task<(int Code,string Output,string Error)> Run(string executable,IEnumerable<string> arguments,int seconds=20)
    {
        var info=new ProcessStartInfo(executable){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,CreateNoWindow=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        foreach(var arg in arguments)info.ArgumentList.Add(arg);
        info.Environment["PATH"]=Path.GetDirectoryName(Executable)+";"+Environment.GetEnvironmentVariable("PATH");
        using var process=Process.Start(info)??throw new IOException("无法启动程序。");
        process.StandardInput.Close();
        var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
        try{await process.WaitForExitAsync(timeout.Token);}
        catch(OperationCanceledException){process.Kill(true);await process.WaitForExitAsync();throw new TimeoutException("SSH 配置检查超时。");}
        return(process.ExitCode,await output,await error);
    }
    public static async Task<string> Evaluate(ServerProfile p)
    {
        var a=new[]{"-G"}.Concat(p.SshOptions(false)).Concat(new[]{"--",p.Host});
        var result=await Run(Executable,a);
        if(result.Code!=0)throw new IOException(result.Error);
        var names=new[]{"host ","hostname ","user ","port ","identityfile ","proxyjump ","preferredauthentications ","compression "};
        return string.Join(Environment.NewLine,result.Output.Split('\n').Where(l=>names.Any(n=>l.StartsWith(n,StringComparison.Ordinal))));
    }
    public static IReadOnlyList<string> Aliases(string path)
    {
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Read(string file,int depth){
            file=Path.GetFullPath(file);if(depth>8||!seen.Add(file)||!File.Exists(file))return;
            foreach(var raw in File.ReadLines(file)){
                var line=raw.Trim();if(line.Length==0||line.StartsWith('#'))continue;
                var m=Regex.Match(line,@"\A(Host|Include)(?:\s*=\s*|\s+)(.+)",RegexOptions.IgnoreCase);if(!m.Success)continue;
                var tokens=Regex.Matches(m.Groups[2].Value,"\\\"([^\\\"]+)\\\"|([^\\s#]+)").Select(t=>t.Groups[1].Success?t.Groups[1].Value:t.Groups[2].Value);
                foreach(var token in tokens){
                    if(m.Groups[1].Value.Equals("Host",StringComparison.OrdinalIgnoreCase)){
                        if(!token.Contains('*')&&!token.Contains('?')&&!token.StartsWith('!'))names.Add(token);
                    }else{
                        var include=ServerProfile.ExpandPath(token);
                        if(!Path.IsPathRooted(include))include=Path.Combine(Path.GetDirectoryName(DefaultConfig)!,include);
                        var directory=Path.GetDirectoryName(include)!;var pattern=Path.GetFileName(include);
                        if(Directory.Exists(directory))foreach(var entry in Directory.EnumerateFiles(directory,pattern))Read(entry,depth+1);
                    }
                }
            }
        }
        Read(path,0);return names.Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
