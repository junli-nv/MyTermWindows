using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
namespace MyTerm.Windows;

internal sealed record SshProbeResult(bool Success,bool Authenticated,bool Forwarded,string Diagnostic);
internal static class SshConnectionProbe
{
    public static async Task<SshProbeResult> Run(ServerProfile profile,Window owner,CancellationToken token,string? destination=null,int destinationPort=22,string? password=null,IReadOnlyDictionary<Guid,string>? hopPasswords=null)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(120));
        using var authentication=await SshAuthentication.Create(profile with{Forwards=[],X11=X11Mode.Disabled},owner,password,hopPasswords);timeout.Token.ThrowIfCancellationRequested();
        var info=new ProcessStartInfo(SshTools.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var option in new[]{"-v","-o","ClearAllForwardings=yes"}.Concat(authentication.OptionsFor(false)).Concat(destination==null?new[]{"-N"}:new[]{"-W",(destination.Contains(':')?"["+destination.Trim('[',']')+"]":destination)+":"+destinationPort}).Concat(["--",profile.Host.Trim('[',']')]))info.ArgumentList.Add(option);
        foreach(var pair in authentication.Environment)info.Environment[pair.Key]=pair.Value;
        using var process=Process.Start(info)??throw new IOException("无法启动 SSH 连接测试。");using var job=new ChildProcessJob(process);var errors=new StringBuilder();bool banner=false;
        var stderr=Task.Run(()=>{try{string? line;while((line=process.StandardError.ReadLine())!=null){lock(errors){errors.AppendLine(line);if(errors.Length>16384)errors.Remove(0,errors.Length-8192);}}}catch(IOException){}catch(ObjectDisposedException){}});
        var stdout=Task.Run(()=>{try{string? line;while((line=process.StandardOutput.ReadLine())!=null){if(line.StartsWith("SSH-",StringComparison.Ordinal))Volatile.Write(ref banner,true);}}catch(IOException){}catch(ObjectDisposedException){}});
        using var cancel=timeout.Token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});
        try{
            while(!process.HasExited){timeout.Token.ThrowIfCancellationRequested();if(authentication.IsAuthenticated&&(destination==null||Volatile.Read(ref banner)))return new(true,true,destination!=null,"");await Task.Delay(80,timeout.Token);}
            await Task.WhenAll(stdout,stderr).WaitAsync(TimeSpan.FromSeconds(3));lock(errors)return new(false,authentication.IsAuthenticated,Volatile.Read(ref banner),CodexProxy.SafeDiagnostic(errors.ToString()));
        }catch(OperationCanceledException)when(!token.IsCancellationRequested){return new(false,authentication.IsAuthenticated,Volatile.Read(ref banner),L10n.T(authentication.WaitingForInput?"等待身份验证输入超时，请重新测试并处理认证窗口。":"SSH 连接测试超时。"));}
        finally{authentication.Dispose();job.Dispose();try{await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(3));await Task.WhenAll(stdout,stderr).WaitAsync(TimeSpan.FromSeconds(3));}catch(TimeoutException){}}
    }
}
