using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
namespace MyTerm.Windows;

internal sealed class CodexLaunchEnvironment : IDisposable
{
    public Dictionary<string,string> Variables {get;}=new(StringComparer.OrdinalIgnoreCase);
    private CodexSocksProxy? relay;
    public CodexLaunchEnvironment(AppSettings settings,string? executable=null,string? directory=null)
    {
        CodexProxy.Validate(settings);
        if(settings.CodexProxyMode!=CodexProxyMode.Inherited){
            var password=CodexProxy.Unprotect(settings.CodexProxyPasswordProtected);
            string proxy;
            if(settings.CodexProxyMode==CodexProxyMode.Socks5){
                relay=new CodexSocksProxy(settings.CodexProxyHost,settings.CodexProxyPort,settings.CodexProxyUsername,password);
                proxy=relay.ProxyUri.AbsoluteUri;
            }else proxy=CodexProxy.ProxyUri(settings,password).AbsoluteUri;
            foreach(var key in new[]{"HTTP_PROXY","HTTPS_PROXY","ALL_PROXY","WS_PROXY","WSS_PROXY"})Variables[key]=proxy;
            Variables["NO_PROXY"]="localhost,127.0.0.1,::1";
        }
        if(executable!=null&&directory!=null)Variables["PATH"]=CodexIntegration.ToolPath(executable,directory)+Path.PathSeparator+Environment.GetEnvironmentVariable("PATH");
    }
    public void Dispose()=>Interlocked.Exchange(ref relay,null)?.Dispose();
}

internal static class CodexProxy
{
    public static void Validate(AppSettings settings)
    {
        if(!Enum.IsDefined(settings.CodexProxyMode)||settings.CodexProxyHost==null||settings.CodexProxyUsername==null||settings.CodexProxyPasswordProtected==null)throw new ArgumentException("Codex 代理设置无效。");
        if(settings.CodexProxyMode==CodexProxyMode.Inherited)return;
        var host=settings.CodexProxyHost;
        if(string.IsNullOrWhiteSpace(host)||host.Any(c=>char.IsWhiteSpace(c)||char.IsControl(c)||"/@?#\\".Contains(c))||Uri.CheckHostName(host.Trim('[',']'))==UriHostNameType.Unknown||settings.CodexProxyPort is <1 or >65535)throw new ArgumentException("请填写有效的 Codex 代理地址和端口。");
        if(settings.CodexProxyUsername.Any(char.IsControl)||Encoding.UTF8.GetByteCount(settings.CodexProxyUsername)>255)throw new ArgumentException("代理用户名无效或超过 255 字节。");
    }
    public static Uri ProxyUri(AppSettings settings,string password)
    {
        Validate(settings);
        var uri=new UriBuilder(settings.CodexProxyMode==CodexProxyMode.Socks5?"socks5":"http",settings.CodexProxyHost,settings.CodexProxyPort);
        if(settings.CodexProxyUsername.Length>0){uri.UserName=Uri.EscapeDataString(settings.CodexProxyUsername);uri.Password=Uri.EscapeDataString(password);}
        return uri.Uri;
    }
    public static string Protect(string password)=>password.Length==0?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(password),null,DataProtectionScope.CurrentUser));
    public static string Unprotect(string encrypted)
    {
        if(encrypted.Length==0)return "";
        try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(encrypted),null,DataProtectionScope.CurrentUser));}
        catch(Exception ex) when(ex is CryptographicException or FormatException){throw new InvalidOperationException("无法读取代理密码，请在 Codex 配置中重新填写或清除密码。");}
    }
    public static string SafeDiagnostic(string message)
    {
        var result=System.Text.RegularExpressions.Regex.Replace(message,@"(?i)(https?|socks5h?)://[^\s/@]+:[^\s/@]+@","$1://[redacted]@");
        try{var password=Unprotect(SettingsStore.Current.CodexProxyPasswordProtected);if(password.Length>0){result=result.Replace(password,"[redacted]",StringComparison.Ordinal);result=result.Replace(Uri.EscapeDataString(password),"[redacted]",StringComparison.OrdinalIgnoreCase);}}catch(InvalidOperationException){ }
        return result;
    }
    public static async Task TestHttps(AppSettings settings,CancellationToken token)
    {
        if(settings.CodexProxyMode==CodexProxyMode.Inherited)throw new InvalidOperationException("请先选择 HTTP 或 SOCKS5 代理进行测试。");
        using var environment=new CodexLaunchEnvironment(settings);
        var uri=new Uri(environment.Variables["HTTPS_PROXY"]);
        var proxy=new WebProxy(new UriBuilder(uri){UserName="",Password=""}.Uri);
        if(uri.UserInfo.Length>0){var parts=uri.UserInfo.Split(':',2);proxy.Credentials=new NetworkCredential(Uri.UnescapeDataString(parts[0]),parts.Length>1?Uri.UnescapeDataString(parts[1]):"");}
        using var handler=new HttpClientHandler{UseProxy=true,Proxy=proxy,AllowAutoRedirect=false};
        using var client=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(20)};
        using var request=new HttpRequestMessage(HttpMethod.Head,"https://auth.openai.com/");
        using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
        if(response.StatusCode==HttpStatusCode.ProxyAuthenticationRequired)throw new IOException("代理认证失败。");
    }
}
