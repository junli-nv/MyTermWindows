using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
namespace MyTerm.Windows;

internal static class CodexChecks
{
    public static void Run(Action<bool,string> check)
    {
        var parent=Environment.GetEnvironmentVariable("HTTPS_PROXY");
        var settings=new AppSettings{CodexProxyMode=CodexProxyMode.Http,CodexProxyHost="127.0.0.1",CodexProxyPort=7890,CodexProxyUsername="test@user",CodexProxyPasswordProtected=CodexProxy.Protect("p:@/中文")};
        check(CodexProxy.Unprotect(settings.CodexProxyPasswordProtected)=="p:@/中文"&&!settings.CodexProxyPasswordProtected.Contains("p:@/中文"),"Codex proxy password protected for Windows current user");
        using(var environment=new CodexLaunchEnvironment(settings)){
            var uri=new Uri(environment.Variables["HTTPS_PROXY"]);var credentials=uri.UserInfo.Split(':',2);
            check(uri.Port==7890&&Uri.UnescapeDataString(credentials[0])=="test@user"&&Uri.UnescapeDataString(credentials[1])=="p:@/中文","HTTP proxy credentials survive URI encoding");
            check(new[]{"HTTP_PROXY","HTTPS_PROXY","ALL_PROXY","WS_PROXY","WSS_PROXY"}.All(key=>environment.Variables[key]==uri.AbsoluteUri)&&environment.Variables["NO_PROXY"]=="localhost,127.0.0.1,::1","custom proxy replaces all Codex proxy protocols and bypass list");
        }
        check(Environment.GetEnvironmentVariable("HTTPS_PROXY")==parent,"Codex proxy leaves parent process environment unchanged");
        check(!CodexProxy.SafeDiagnostic("Failed http://user:secret@proxy:7890").Contains("secret"),"proxy credentials are removed from diagnostic URLs");
        using(var inherited=new CodexLaunchEnvironment(settings with{CodexProxyMode=CodexProxyMode.Inherited}))check(inherited.Variables.Count==0,"inherited proxy mode leaves environment untouched");
        foreach(var invalid in new[]{settings with{CodexProxyHost="http://localhost"},settings with{CodexProxyHost="bad\r\nhost"},settings with{CodexProxyPort=0},settings with{CodexProxyPort=65536},settings with{CodexProxyMode=(CodexProxyMode)99}}){bool rejected=false;try{CodexProxy.Validate(invalid);}catch(ArgumentException){rejected=true;}check(rejected,"invalid Codex proxy configuration rejected");}
        var directory=Path.GetTempPath();
        var arguments=CodexIntegration.TerminalArguments("codex.exe",directory);
        check(arguments.Contains("workspace-write")&&arguments.Contains("on-request")&&arguments.Contains(directory)&&!arguments.Any(arg=>arg.Contains("bypass")),"local Codex launch retains workspace sandbox and native approvals");
        check(CodexIntegration.TerminalArguments("codex.exe",directory,"login").TakeLast(2).SequenceEqual(new[]{"login","--device-auth"}),"Codex login uses device authentication");
        Socks(check,false).GetAwaiter().GetResult();Socks(check,true).GetAwaiter().GetResult();
        ChildEnvironment(check);
        InteractiveEnvironment(check);
    }
    private static void InteractiveEnvironment(Action<bool,string> check)
    {
        var keys=new[]{"TERM","NO_COLOR","COLORTERM","TERM_PROGRAM"};var before=keys.ToDictionary(key=>key,Environment.GetEnvironmentVariable);
        try{
            Environment.SetEnvironmentVariable("TERM","dumb");Environment.SetEnvironmentVariable("NO_COLOR","1");Environment.SetEnvironmentVariable("COLORTERM","");
            using var terminal=new ConPtySession();using var done=new ManualResetEventSlim();int? code=null;var output=new StringBuilder();terminal.Output+=bytes=>{lock(output)output.Append(Encoding.UTF8.GetString(bytes));};terminal.Exited+=value=>{code=value;done.Set();};
            terminal.Start(Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);terminal.Write("echo TERM=%TERM%\recho COLOR=%COLORTERM%\recho PROGRAM=%TERM_PROGRAM%\rif defined NO_COLOR (exit 13) else (exit 0)\r");
            check(done.Wait(8000),"interactive environment regression child exits");
            lock(output)check(code==0&&output.ToString().Contains("TERM=xterm-256color")&&output.ToString().Contains("COLOR=truecolor")&&output.ToString().Contains("PROGRAM=MyTerm"),"real ConPTY child replaces inherited dumb terminal identity and removes inherited no-color flag; output="+output);
            check(Environment.GetEnvironmentVariable("TERM")=="dumb"&&Environment.GetEnvironmentVariable("NO_COLOR")=="1","interactive terminal environment does not modify its parent");
        }finally{foreach(var pair in before)Environment.SetEnvironmentVariable(pair.Key,pair.Value);}
    }
    private static void ChildEnvironment(Action<bool,string> check)
    {
        using(var baseline=new ConPtySession()){
            using var baselineOutput=new ManualResetEventSlim();var text=new StringBuilder();int? baselineExit=null;
            baseline.Output+=bytes=>{text.Append(Encoding.UTF8.GetString(bytes));if(text.ToString().Contains("MYTERM_BASELINE_OK"))baselineOutput.Set();};baseline.Exited+=code=>baselineExit=code;
            baseline.Start(Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);baseline.Write("echo MYTERM_BASELINE_OK\r");
            check(baselineOutput.Wait(7000),"baseline ConPTY environment starts; exit="+baselineExit+"; output="+text);
        }
        var output=new StringBuilder();int? exitCode=null;using var done=new ManualResetEventSlim();using var received=new ManualResetEventSlim();using var child=new ConPtySession();
        child.Output+=bytes=>{lock(output){output.Append(Encoding.UTF8.GetString(bytes));if(output.ToString().Contains("MYTERM_CHILD_ENV_OK"))received.Set();}};child.Exited+=code=>{exitCode=code;done.Set();};
        child.Start(Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"],environment:new Dictionary<string,string>{{"MYTERM_ENV_PROBE","MYTERM_CHILD_ENV_OK"}});
        child.Write("echo %MYTERM_ENV_PROBE%\r");
        check(received.Wait(7000),"Codex private environment reaches native ConPTY child; exit="+exitCode+"; output="+output);child.Write("exit\r");
        check(done.Wait(7000),"ConPTY child with private environment exits");
        check(Environment.GetEnvironmentVariable("MYTERM_ENV_PROBE")==null,"private child environment does not leak into application");
    }
    private static async Task Socks(Action<bool,string> check,bool authenticated)
    {
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(8));var token=deadline.Token;
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        var port=((IPEndPoint)listener.LocalEndpoint).Port;
        try{
            using var relay=new CodexSocksProxy("127.0.0.1",port,authenticated?"用户":"",authenticated?"密码":"");
            using(var unauthenticated=new TcpClient()){
                await unauthenticated.ConnectAsync("127.0.0.1",relay.ProxyUri.Port,token);var stream=unauthenticated.GetStream();
                await stream.WriteAsync(Encoding.ASCII.GetBytes("CONNECT remote.invalid:443 HTTP/1.1\r\n\r\n"),token);
                check((await Header(stream,token)).Contains("407"),"local SOCKS bridge rejects missing random credentials");
            }
            var server=Task.Run(async()=>{
                using var peer=await listener.AcceptTcpClientAsync(token);var stream=peer.GetStream();
                var greeting=await Read(stream,3,token);check(greeting.SequenceEqual(new byte[]{5,1,(byte)(authenticated?2:0)}),"SOCKS5 greeting matches configured authentication");
                await stream.WriteAsync(new byte[]{5},token);await stream.WriteAsync(new byte[]{(byte)(authenticated?2:0)},token);
                if(authenticated){
                    var prefix=await Read(stream,2,token);var user=await Read(stream,prefix[1],token);var length=(await Read(stream,1,token))[0];var password=await Read(stream,length,token);
                    check(prefix[0]==1&&Encoding.UTF8.GetString(user)=="用户"&&Encoding.UTF8.GetString(password)=="密码","SOCKS5 authentication preserves UTF-8 credentials");
                    await stream.WriteAsync(new byte[]{1,0},token);
                }
                var request=await Read(stream,5,token);var host=await Read(stream,request[4],token);var targetPort=await Read(stream,2,token);
                check(request.Take(4).SequenceEqual(new byte[]{5,1,0,3})&&Encoding.UTF8.GetString(host)=="remote.invalid"&&targetPort.SequenceEqual(new byte[]{1,187}),"SOCKS5 receives destination domain without local DNS and preserves port");
                await stream.WriteAsync(new byte[]{5,0,0,1,127,0,0,1,0,0},token);
                var payload=await Read(stream,65536,token);await stream.WriteAsync(payload,token);
            },token);
            using var client=new TcpClient();await client.ConnectAsync("127.0.0.1",relay.ProxyUri.Port,token);var channel=client.GetStream();
            var auth=Convert.ToBase64String(Encoding.UTF8.GetBytes(Uri.UnescapeDataString(relay.ProxyUri.UserInfo)));
            await channel.WriteAsync(Encoding.ASCII.GetBytes("CONNECT remote.invalid:443 HTTP/1.1\r\nProxy-Authorization: Basic "+auth+"\r\n\r\n"),token);
            check((await Header(channel,token)).Contains("200 Connection Established"),"authenticated local CONNECT establishes SOCKS5 tunnel");
            var data=Enumerable.Range(0,65536).Select(i=>(byte)i).ToArray();await channel.WriteAsync(data,token);var echo=await Read(channel,data.Length,token);
            check(echo.SequenceEqual(data),"SOCKS5 bridge transfers 64 KiB without gaps");await server;
        }finally{listener.Stop();}
    }
    private static async Task<byte[]> Read(Stream stream,int count,CancellationToken token){var data=new byte[count];await stream.ReadExactlyAsync(data,token);return data;}
    private static async Task<string> Header(Stream stream,CancellationToken token){var bytes=new List<byte>();while(bytes.Count<16384){bytes.Add((await Read(stream,1,token))[0]);if(bytes.Count>=4&&bytes.TakeLast(4).SequenceEqual(new byte[]{13,10,13,10}))return Encoding.ASCII.GetString(bytes.ToArray());}throw new IOException("Header too large");}
}
