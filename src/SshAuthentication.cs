using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32.SafeHandles;
namespace MyTerm.Windows;

internal sealed record SshIdentity(string Host,string User,int Port,string Jump,string KeyFile="")
{
    public static async Task<SshIdentity> Resolve(ServerProfile profile)
    {
        var resolution=profile.Proxy!=SshNetworkProxy.None&&profile.JumpHost.Length==0&&profile.DetailedJumps.Count==0?profile with{Proxy=SshNetworkProxy.None}:profile;
        var result=await SshTools.Run(SshTools.Executable,new[]{"-G"}.Concat(resolution.SshOptions(false)).Concat(["--",profile.Host.Trim('[',']')]));
        if(result.Code!=0)throw new IOException(result.Error);
        string Value(string key)=>result.Output.Split('\n').FirstOrDefault(line=>line.StartsWith(key+" ",StringComparison.Ordinal))?[(key.Length+1)..].Trim()??"";
        var key=profile.KeyFile.Length>0?profile.KeyFile:result.Output.Split('\n').Where(line=>line.StartsWith("identityfile ",StringComparison.Ordinal)).Select(line=>line[13..].Trim()).FirstOrDefault(path=>File.Exists(ServerProfile.ExpandPath(path)))??"";
        return new(Value("hostname"),Value("user"),int.TryParse(Value("port"),out var port)?port:22,Value("proxyjump"),key);
    }
    public string Scope(ServerProfile profile)=>SshCredentialStore.Scope(profile,Host,User,Port,Jump);
}

internal sealed class SshAuthentication : IDisposable
{
    private readonly ServerProfile profile;
    private readonly SshIdentity identity;
    private readonly Window owner;
    private readonly SshCredentialStore store;
    private readonly string pipeName="MyTerm-Auth-"+Guid.NewGuid().ToString("N"),token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly CancellationTokenSource cancellation=new();
    private readonly HashSet<string> attempted=[];
    private readonly Dictionary<string,string> pending=[];
    private readonly SemaphoreSlim prompts=new(1,1);
    private readonly string scope;
    private string? initialPassword;
    private readonly Dictionary<Guid,string> initialHopPasswords=[];
    public bool IsAuthenticated{get;private set;}
    public bool WaitingForInput{get;private set;}
    private volatile bool receivedChallenge;
    private volatile bool promptCancelled;
    private bool passwordRetry;
    internal bool PasswordRetryForCheck=>passwordRetry;
    private SshLoginDiagnostics? loginDiagnostics;
    public event Action<string>? DiagnosticOutput;
    internal bool CanRetryPassword(int code)=>code==255&&profile.Authentication==AuthenticationMode.Automatic&&!passwordRetry&&!receivedChallenge&&!IsAuthenticated&&loginDiagnostics?.ExhaustedKeys()==true;
    internal string ConnectionScope=>scope;
    private NamedPipeServerStream? waiting;
    private ServerProfile runtimeProfile;
    private string? configDirectory;
    private readonly Dictionary<string,(ServerProfile Profile,SshIdentity Identity)> hopAccounts=[];
    private readonly Dictionary<string,(Guid Id,string Label,string Endpoint)> metadata=[];
    public Dictionary<string,string> Environment {get;}
    public string[] Options=>["-o","PermitLocalCommand=yes","-o","LocalCommand=call \"%%MYTERM_ASKPASS_HELPER%%\" --authenticated"];
    public SshAuthentication(ServerProfile profile,SshIdentity identity,Window owner,SshCredentialStore? store=null,string? initialPassword=null,IReadOnlyDictionary<Guid,string>? hopPasswords=null)
    {
        this.profile=profile;this.identity=identity;this.owner=owner;this.store=store??SshCredentialStore.Default;scope=identity.Scope(profile);
        runtimeProfile=profile;
        this.initialPassword=initialPassword;if(hopPasswords!=null)foreach(var entry in hopPasswords)initialHopPasswords[entry.Key]=entry.Value;
        var helper=Path.Combine(AppContext.BaseDirectory,"MyTerm.Askpass.exe");
        if(!File.Exists(helper))throw new FileNotFoundException("缺少 SSH 认证辅助程序，请重新完整解压安装包。",helper);
        Environment=new(StringComparer.OrdinalIgnoreCase){{"SSH_ASKPASS",helper},{"SSH_ASKPASS_REQUIRE","force"},{"DISPLAY","myterm:0"},{"MYTERM_ASKPASS_PIPE",pipeName},{"MYTERM_ASKPASS_TOKEN",token},{"MYTERM_ASKPASS_HELPER",helper}};
        if(profile.X11!=X11Mode.Disabled&&profile.XDisplay.Length>0)Environment["DISPLAY"]=profile.XDisplay;
        _=Listen();
    }
    public static async Task<SshAuthentication> Create(ServerProfile profile,Window owner,string? initialPassword=null,IReadOnlyDictionary<Guid,string>? hopPasswords=null,bool passwordRetry=false)
    {
        var identity=await SshIdentity.Resolve(profile);var authentication=new SshAuthentication(profile,identity,owner,initialPassword:initialPassword,hopPasswords:hopPasswords);
        try{authentication.passwordRetry=passwordRetry;await authentication.PrepareJumps();return authentication;}catch{authentication.Dispose();throw;}
    }
    public string[] OptionsFor(bool interactive)=>BuildOptions(interactive);
    private string[] BuildOptions(bool interactive,bool includeForwards=true)
    {
        var options=(includeForwards?runtimeProfile:runtimeProfile with{Forwards=[]}).SshOptions(interactive).ToList();
        var route=runtimeProfile.JumpHost.Length>0?runtimeProfile.JumpHost:identity.Jump;
        if(route.Length>0&&route!="none"){
            int index=options.IndexOf("-J");if(index>=0)options.RemoveRange(index,2);
            options.InsertRange(0,new[]{"-o","ProxyCommand="+SshJumpProxy.Command(route,runtimeProfile.ConfigFile)});
        }
        return Options.Concat(options).ToArray();
    }
    public string[] Arguments(bool includeForwards=true){var options=BuildOptions(true,includeForwards);if(profile.Authentication==AuthenticationMode.Automatic){if(passwordRetry)options=new[]{"-o","PubkeyAuthentication=no","-o","PreferredAuthentications=password,keyboard-interactive"}.Concat(options).ToArray();else{if(loginDiagnostics==null){loginDiagnostics=new();loginDiagnostics.Output+=text=>DiagnosticOutput?.Invoke(text);}options=new[]{"-E",loginDiagnostics.Path}.Concat(options).ToArray();}}return options.Concat(["--",runtimeProfile.Host.Trim('[',']')]).ToArray();}
    private async Task PrepareJumps()
    {
        var namedRoute=profile.JumpHost.Length>0?profile.JumpHost:identity.Jump;
        if(profile.DetailedJumps.Count==0&&namedRoute.Length>0&&namedRoute!="none"){
            ServerProfile.ValidateJump(namedRoute);
            foreach(string entry in namedRoute.Split(',')){
                int at=entry.LastIndexOf('@');string user=at<0?"":entry[..at],endpoint=at<0?entry:entry[(at+1)..],host;int port=0;
                if(endpoint.StartsWith('[')){int close=endpoint.IndexOf(']');host=endpoint[1..close];if(close+1<endpoint.Length)port=int.Parse(endpoint[(close+2)..]);}else{int colon=endpoint.LastIndexOf(':');host=colon<0?endpoint:endpoint[..colon];if(colon>=0)port=int.Parse(endpoint[(colon+1)..]);}
                var id=new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(profile.Id.ToString("N")+"\n"+entry))[..16]);
                var hop=new ServerProfile{Id=id,Host=host,User=user,Port=port,ConfigFile=profile.ConfigFile,Name=entry};var resolved=await SshIdentity.Resolve(hop);cancellation.Token.ThrowIfCancellationRequested();hopAccounts[resolved.Scope(hop)+":password"]=(hop,resolved);
            }
        }
        if(profile.DetailedJumps.Count==0&&(profile.Proxy==SshNetworkProxy.None||namedRoute.Length==0||namedRoute=="none"))return;
        var text=new StringBuilder();var aliases=new List<string>();
        string Quote(string value)=>"\""+value.Replace('\\','/').Replace("\"","\\\"")+"\"";
        for(int i=0;i<profile.DetailedJumps.Count;i++){
            var snapshot=profile.DetailedJumps[i];var hop=snapshot.ToProfile();
            if(hop.DetailedJumps.Count>0||hop.JumpHost.Length>0)throw new ArgumentException("跳板机库中的单台主机不能再包含跳板路径。");
            var resolved=await SshIdentity.Resolve(hop);cancellation.Token.ThrowIfCancellationRequested();var alias="myterm-hop-"+profile.Id.ToString("N")+"-"+i;aliases.Add(alias);
            text.AppendLine("Host "+alias).AppendLine(" HostName "+Quote(resolved.Host.Trim('[',']'))).AppendLine(" User "+Quote(resolved.User)).AppendLine(" Port "+resolved.Port).AppendLine(" PermitLocalCommand no");
            if(i==0&&profile.Proxy!=SshNetworkProxy.None)text.AppendLine(" ProxyCommand "+SshProxy.Command(profile));
            if(resolved.KeyFile.Length>0&&hop.Authentication!=AuthenticationMode.Password)text.AppendLine(" IdentityFile "+Quote(ServerProfile.ExpandPath(resolved.KeyFile)));
            if(hop.Authentication==AuthenticationMode.Automatic){text.AppendLine(" PreferredAuthentications publickey,password,keyboard-interactive,gssapi-with-mic,hostbased");if(hop.KeyFile.Length>0)text.AppendLine(" IdentitiesOnly yes");}
            if(hop.Authentication==AuthenticationMode.Password)text.AppendLine(" PubkeyAuthentication no\n PreferredAuthentications keyboard-interactive,password");
            else if(hop.Authentication==AuthenticationMode.Key)text.AppendLine(" PasswordAuthentication no\n KbdInteractiveAuthentication no\n PreferredAuthentications publickey");
            var account=resolved.Scope(hop)+":password";hopAccounts[account]=(hop,resolved);
        }
        if(profile.DetailedJumps.Count==0){var first=namedRoute.Split(',')[0].Split('@')[^1];var hostname=first.StartsWith('[')?first[1..first.IndexOf(']')]:first.Split(':')[0];if(hostname.Equals(profile.Host.Trim('[',']'),StringComparison.OrdinalIgnoreCase))throw new ArgumentException("目标与第一台跳板机不能使用相同主机别名。");text.AppendLine("Host "+hostname).AppendLine(" ProxyCommand "+SshProxy.Command(profile));}
        text.AppendLine("Host *");var original=profile.ConfigFile.Length>0?ServerProfile.ExpandPath(profile.ConfigFile):SshTools.DefaultConfig;if(File.Exists(original))text.AppendLine(" Include "+Quote(Path.GetFullPath(original)));
        var system=Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.CommonApplicationData),"ssh","ssh_config");if(File.Exists(system))text.AppendLine(" Include "+Quote(system));
        var root=Path.Combine(ProfileStore.DirectoryPath,"Connections");Directory.CreateDirectory(root);if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException("连接临时目录不能是符号链接。");
        configDirectory=Path.Combine(root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(configDirectory);var config=Path.Combine(configDirectory,"ssh_config");File.WriteAllText(config,text.ToString(),new UTF8Encoding(false));
        runtimeProfile=profile with{ConfigFile=config,DetailedJumps=[],JumpHost=aliases.Count>0?string.Join(',',aliases):namedRoute};
    }
    private async Task Listen()
    {
        try{while(!cancellation.IsCancellationRequested){
            var pipe=new NamedPipeServerStream(pipeName,PipeDirection.InOut,8,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);waiting=pipe;
            try{await pipe.WaitForConnectionAsync(cancellation.Token);}catch{pipe.Dispose();throw;}
            waiting=null;_=Serve(pipe);
        }}catch(Exception ex) when(ex is OperationCanceledException or IOException or ObjectDisposedException){ }
    }
    private async Task Serve(NamedPipeServerStream pipe)
    {
        using(pipe)
        using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token)){
            deadline.CancelAfter(TimeSpan.FromMinutes(5));var ct=deadline.Token;
            try{
                var request=await AuthWire.Read<AuthRequest>(pipe,ct);
                if(request.Token!=token)return;
                await prompts.WaitAsync(ct);
                try{
                    if(request.Authenticated){Authenticated();await AuthWire.Write(pipe,new AuthReply(""),ct);return;}
                    receivedChallenge=true;var answer=await Answer(request.Prompt??"",request.Hint,ct);await AuthWire.Write(pipe,new AuthReply(answer),ct);
                }finally{prompts.Release();}
            }catch(Exception ex) when(ex is IOException or OperationCanceledException or ObjectDisposedException or JsonException){ }
        }
    }
    internal static bool IsPassword(string prompt)=>Regex.IsMatch(prompt.Trim(),@"^(?:[^\r\n]+@[^\r\n]+'s [Pp]assword:|\([^\r\n]+@[^\r\n]+\) [Pp]assword:)$");
    private bool Destination(string prompt)
    {
        if(profile.Authentication==AuthenticationMode.Key)return false;
        // Prompt text has no port: ambiguous jump routes must never receive the target secret.
        if(hopAccounts.Values.Any(hop=>PromptMatches(prompt,hop.Identity,hop.Profile.Host)))return false;
        return new[]{identity.Host,profile.Host.Trim('[',']')}.Distinct().Any(host=>new[]{identity.User+"@"+host+"'s password:","("+identity.User+"@"+host+") Password:"}.Any(value=>string.Equals(value,prompt.Trim(),StringComparison.OrdinalIgnoreCase)));
    }
    private async Task<string?> Answer(string prompt,string? hint,CancellationToken ct)
    {
        if(promptCancelled||ct.IsCancellationRequested)return null;
        bool password=IsPassword(prompt);var matches=hopAccounts.Where(pair=>PromptMatches(prompt,pair.Value.Identity,pair.Value.Profile.Host)&&pair.Value.Profile.Authentication!=AuthenticationMode.Key).ToArray();bool destination=Destination(prompt)&&matches.Length==0;
        var account=destination?scope+":password":matches.Length==1&&!PromptMatches(prompt,identity,profile.Host)?matches[0].Key:scope+":"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(prompt.Trim())));
        if(matches.Length==1&&account==matches[0].Key){var hop=matches[0].Value;metadata[account]=(hop.Profile.Id,hop.Profile.DisplayName,hop.Identity.User+"@"+hop.Identity.Host+":"+hop.Identity.Port);}
        bool repeat=false;
        if(password){
            lock(pending)pending.Remove(account);repeat=!attempted.Add(account);
            if(!repeat&&destination&&initialPassword!=null){var supplied=initialPassword;initialPassword=null;return supplied;}
            if(!repeat&&matches.Length==1&&!PromptMatches(prompt,identity,profile.Host)&&initialHopPasswords.Remove(matches[0].Value.Profile.Id,out var suppliedHop))return suppliedHop;
            if(!repeat){var saved=store.Get(account);if(saved!=null)return saved;}
            // A repeated challenge may be a method change. Retire this
            // candidate only for this attempt; cancellation must retain it.
        }
        return await owner.Dispatcher.InvokeAsync(()=>{
            if(ct.IsCancellationRequested)return null;WaitingForInput=true;try{
            if(hint=="confirm"||prompt.Contains("Are you sure you want to continue connecting",StringComparison.OrdinalIgnoreCase))return AppDialog.Show(owner,prompt,"SSH 主机指纹确认",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes?"yes":null;
            var dialog=new SshPasswordWindow(profile.DisplayName,prompt,password,repeat){Owner=owner};
            using var registration=ct.Register(()=>owner.Dispatcher.BeginInvoke(()=>dialog.Close()));
            if(dialog.ShowDialog()!=true){promptCancelled=true;lock(pending)pending.Clear();return null;}
            if(password&&dialog.Remember)lock(pending)pending[account]=dialog.Answer;
            return dialog.Answer;

            }finally{WaitingForInput=false;}
        });
    }
    public void Authenticated()
    {
        lock(pending){foreach(var pair in pending){var detail=metadata.GetValueOrDefault(pair.Key,(Id:profile.Id,Label:profile.DisplayName,Endpoint:identity.User+"@"+identity.Host+":"+identity.Port));store.Save(pair.Key,detail.Id,detail.Label,detail.Endpoint,pair.Value);}pending.Clear();IsAuthenticated=true;if(!profile.DebugLogging)loginDiagnostics?.Pause();}
    }
    private static bool PromptMatches(string prompt,SshIdentity identity,string original)=>new[]{identity.Host,original.Trim('[',']')}.Distinct().Any(host=>new[]{identity.User+"@"+host+"'s password:","("+identity.User+"@"+host+") Password:"}.Any(value=>string.Equals(value,prompt.Trim(),StringComparison.OrdinalIgnoreCase)));
    public void Dispose(){if(cancellation.IsCancellationRequested)return;cancellation.Cancel();waiting?.Dispose();loginDiagnostics?.Dispose();loginDiagnostics=null;DiagnosticOutput=null;initialPassword=null;initialHopPasswords.Clear();lock(pending)pending.Clear();if(configDirectory!=null){var config=Path.Combine(configDirectory,"ssh_config");try{File.Delete(config);Directory.Delete(configDirectory);}catch(IOException){ }catch(UnauthorizedAccessException){ }}}
    internal sealed record AuthRequest(string Token,string? Prompt,string? Hint,bool Authenticated=false);
    internal sealed record AuthReply(string? Answer);
}

internal static class AuthWire
{
    public static async Task<T> Read<T>(Stream stream,CancellationToken token){var length=new byte[4];await stream.ReadExactlyAsync(length,token);int count=BitConverter.ToInt32(length);if(count is <1 or >65536)throw new IOException("认证消息长度无效。");var data=new byte[count];await stream.ReadExactlyAsync(data,token);return JsonSerializer.Deserialize<T>(data)??throw new IOException("认证消息为空。");}
    public static async Task Write<T>(Stream stream,T value,CancellationToken token){var data=JsonSerializer.SerializeToUtf8Bytes(value);if(data.Length>65536)throw new IOException("认证消息过长。");await stream.WriteAsync(BitConverter.GetBytes(data.Length),token);await stream.WriteAsync(data,token);await stream.FlushAsync(token);}
}

internal static class SshAskpass
{
    [DllImport("kernel32.dll")]private static extern IntPtr GetStdHandle(int id);
    public static int Run(string[] args)
    {
        try{
            var name=System.Environment.GetEnvironmentVariable("MYTERM_ASKPASS_PIPE");var secret=System.Environment.GetEnvironmentVariable("MYTERM_ASKPASS_TOKEN");if(name==null||secret==null)return 1;
            using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(5));using var pipe=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous);
            pipe.ConnectAsync(10000,deadline.Token).GetAwaiter().GetResult();bool authenticated=args.Length==1&&args[0]=="--authenticated";
            AuthWire.Write(pipe,new SshAuthentication.AuthRequest(secret,authenticated?null:string.Join(" ",args),System.Environment.GetEnvironmentVariable("SSH_ASKPASS_PROMPT"),authenticated),deadline.Token).GetAwaiter().GetResult();
            var answer=AuthWire.Read<SshAuthentication.AuthReply>(pipe,deadline.Token).GetAwaiter().GetResult().Answer;if(answer==null)return 1;
            if(!authenticated){using var output=new FileStream(new SafeFileHandle(GetStdHandle(-11),false),FileAccess.Write);output.Write(Encoding.UTF8.GetBytes(answer+"\n"));output.Flush();}return 0;
        }catch{return 1;}
    }
}

internal sealed class SshPasswordWindow : Window
{
    private readonly RevealablePasswordBox password=new(){MinHeight=34};
    private readonly CheckBox remember=new(){Content="记住此密码（登录成功后保存到 MyTerm）",IsChecked=true,Margin=new Thickness(0,12,0,0)};
    public string Answer=>password.Password;
    public bool Remember=>remember.IsChecked==true;
    public SshPasswordWindow(string title,string prompt,bool allowRemember,bool rejected=false,string? submitLabel=null)
    {
        Title=title+" · SSH 认证";Width=480;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        var root=new StackPanel{Margin=new Thickness(24)};Content=root;
        root.Children.Add(new TextBlock{Text=rejected?"认证未通过，请重新输入":"SSH 身份验证",FontSize=19,FontWeight=FontWeights.SemiBold});
        root.Children.Add(new TextBlock{Text=prompt,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,14,0,12)});root.Children.Add(password);
        if(allowRemember)root.Children.Add(remember);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,20,0,0)};
        var cancel=new Button{Content="取消",IsCancel=true,Margin=new Thickness(0,0,8,0)};var connect=new Button{Content=submitLabel??"继续",IsDefault=true,Style=(Style)FindResource("PrimaryButton")};connect.Click+=(_,_)=>DialogResult=true;buttons.Children.Add(cancel);buttons.Children.Add(connect);root.Children.Add(buttons);
        Loaded+=(_,_)=>password.Focus();SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
}
