using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace MyTerm.Windows;

internal sealed record CodexInterfaceHealth(bool Success,string Stage,string Message,DateTimeOffset CheckedAt);
internal static class CodexServices
{
    public static CodexInterfaceHealth? LastHealth{get;private set;}
    internal static async Task<(int Code,string Output)> Cli(IEnumerable<string> args,CancellationToken token)
    {
        var executable=CodexIntegration.ResolveExecutable();using var environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,AppContext.BaseDirectory);var info=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        foreach(var a in new[]{"-c","cli_auth_credentials_store=\"file\""}.Concat(args))info.ArgumentList.Add(a);foreach(var pair in environment.Variables)info.Environment[pair.Key]=pair.Value;
        using var process=Process.Start(info)??throw new IOException("无法启动 Codex CLI。");using var stop=token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}});var output=process.StandardOutput.ReadToEndAsync(token);var error=process.StandardError.ReadToEndAsync(token);await process.WaitForExitAsync(token);await Task.WhenAll(output,error);return(process.ExitCode,output.Result);
    }
    public static async Task<bool> LoggedIn(CancellationToken token){using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(15));return(await Cli(["login","status"],deadline.Token)).Code==0;}
    public static async Task<string> Registration(bool register,CancellationToken token){using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(20));if(register){var added=await Cli(["mcp","add","myterm","--",Path.Combine(AppContext.BaseDirectory,"MyTerm.Windows.exe"),"--myterm-mcp"],deadline.Token);if(added.Code!=0)throw new IOException("外部 MCP 注册失败，请检查 CLI 版本和配置。");}var result=await Cli(["mcp","get","myterm","--json"],deadline.Token);if(result.Code!=0)return L10n.T("未找到外部 MyTerm MCP 注册。");using var json=JsonDocument.Parse(result.Output);var root=json.RootElement;var transport=root.TryGetProperty("transport",out var t)?t:root;string command=transport.GetProperty("command").GetString()??"";return (string.Equals(command,Path.Combine(AppContext.BaseDirectory,"MyTerm.Windows.exe"),StringComparison.OrdinalIgnoreCase)?L10n.T("外部 MCP 已注册到当前程序："):L10n.T("外部 MCP 指向其他路径："))+command+"\n"+DateTimeOffset.Now.ToString("G");}
    public static async Task<CodexInterfaceHealth> CheckInterface(CancellationToken token)
    {
        string stage="launch";
        try{
            var info=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"MyTerm.Windows.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};info.ArgumentList.Add("--myterm-mcp");info.Environment.Remove("MYTERM_CODEX_PIPE");info.Environment.Remove("MYTERM_CODEX_TOKEN");
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(10));using var process=Process.Start(info)??throw new IOException("MCP helper did not start");using var kill=deadline.Token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}});_=process.StandardError.ReadToEndAsync(deadline.Token);
            async Task<JsonElement> Call(int id,string method,object parameters){await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{jsonrpc="2.0",id,method,@params=parameters}).AsMemory(),deadline.Token);await process.StandardInput.FlushAsync(deadline.Token);using var response=JsonDocument.Parse(await process.StandardOutput.ReadLineAsync(deadline.Token)??throw new IOException("Helper exited during handshake"));if(response.RootElement.TryGetProperty("error",out _))throw new IOException("Helper rejected "+method);return response.RootElement.GetProperty("result").Clone();}
            stage="initialize";await Call(1,"initialize",new{protocolVersion="2025-06-18",capabilities=new{},clientInfo=new{name="MyTermHealth",version="2.0.0"}});stage="tools/list";var tools=await Call(2,"tools/list",new{});var names=tools.GetProperty("tools").EnumerateArray().Select(t=>t.GetProperty("name").GetString()).ToArray();if(!new[]{"execute_command","command_status","upload_items","download_items"}.All(names.Contains))throw new IOException("Required MCP tools missing");process.StandardInput.Close();await process.WaitForExitAsync(deadline.Token);if(process.ExitCode!=0)throw new IOException("MCP helper exit "+process.ExitCode);return LastHealth=new(true,"complete","本机 MCP 初始化和工具发现通过；不代表 SSH 授权、外部客户端或远端连接已通过。",DateTimeOffset.UtcNow);
        }catch(Exception ex){return LastHealth=new(false,stage,"MCP helper check failed: "+ex.GetType().Name+" ("+ex.HResult+")",DateTimeOffset.UtcNow);}
    }
}
