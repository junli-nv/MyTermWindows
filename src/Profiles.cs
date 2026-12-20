using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
namespace MyTerm.Windows;
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AuthenticationMode { Automatic, Password, Key }
public sealed record ServerProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Host { get; set; } = "";
    public string User { get; set; } = "";
    public int Port { get; set; }
    public string KeyFile { get; set; } = "";
    public string Group { get; set; } = "";
    public bool Favorite {get;init;}
    public DateTimeOffset? LastUsed {get;init;}
    public string JumpHost { get; set; } = "";
    public ValueList<JumpServer> DetailedJumps{get;set;}=[];
    public string ConfigFile { get; set; } = "";
    public AuthenticationMode Authentication { get; set; }
    public bool? Compression { get; set; }
    public bool KeepAlive { get; set; } = true;
    public bool DebugLogging { get; set; }
    public int ConnectTimeout { get; set; }
    public SessionLogging HistoryLogging{get;set;}
    public SshNetworkProxy Proxy{get;set;}
    public string ProxyHost{get;set;}="127.0.0.1";
    public int ProxyPort{get;set;}
    public ValueList<PortForward> Forwards{get;set;}=[];
    public X11Mode X11{get;set;}
    public string XDisplay{get;set;}="localhost:0";
    public TerminalAppearance? TabAppearance{get;set;}
    public string TabFontFamily{get;set;}="";
    public int TabFontSize{get;set;}
    [JsonIgnore] public string DisplayName => string.IsNullOrWhiteSpace(Name)?Host:Name;
    [JsonIgnore] public string GroupName => string.IsNullOrWhiteSpace(Group)?L10n.T("未分组"):Group;
    [JsonIgnore] public string Endpoint => (User.Length>0?User+"@":"")+Host+(Port>0?":"+Port:"");
    public override string ToString()=>DisplayName;
    public void Validate(bool checkFiles = true)
    {
        if(new[]{Name,Host,User,KeyFile,Group,JumpHost,ConfigFile}.Any(value=>value is null))throw new ArgumentException("连接字段不能为 null。");
        if(Id==Guid.Empty)throw new ArgumentException("连接 ID 不能为空。");
        if(Name.Any(char.IsControl)||Group.Any(char.IsControl))throw new ArgumentException("名称或分组不能包含控制字符。");
        if(Name.Length>100||Group.Length>100)throw new ArgumentException("名称或分组最多 100 字符。");
        if(Host.Length is 0 or >253 || !Regex.IsMatch(Host,@"\A(?:[A-Za-z0-9_][A-Za-z0-9.:%_-]*|\[[A-Fa-f0-9:.%]+\])\z"))throw new ArgumentException("请输入主机地址或 SSH 配置别名。");
        if(User.Length>100 || (User.Length>0&&!Regex.IsMatch(User,@"\A[A-Za-z0-9_][A-Za-z0-9_.@\\-]*\z")))throw new ArgumentException("用户名格式无效。");
        if(Port is <0 or >65535)throw new ArgumentException("端口留空或填写 1–65535。");
        if(ConnectTimeout is <0 or >600)throw new ArgumentException("连接超时应在 0–600 秒之间。");
        if(!Enum.IsDefined(Authentication))throw new ArgumentException("未知认证方式。");
        if(!Enum.IsDefined(HistoryLogging))throw new ArgumentException("会话日志选项无效。");
        if(TabFontFamily==null||TabFontFamily.Length>100||TabFontFamily.Any(char.IsControl)||TabFontSize!=0&&TabFontSize is <8 or >40)throw new ArgumentException("会话字体设置无效，字号留空或填写 8–40。");TabAppearance?.Validate();
        foreach(var path in new[]{KeyFile,ConfigFile})if(path.Any(char.IsControl))throw new ArgumentException("文件路径不能包含控制字符。");
        if(checkFiles&&Authentication!=AuthenticationMode.Password&&KeyFile.Length>0&&!File.Exists(ExpandPath(KeyFile)))throw new ArgumentException("私钥文件不存在。");
        if(checkFiles&&ConfigFile.Length>0&&!File.Exists(ExpandPath(ConfigFile)))throw new ArgumentException("SSH 配置文件不存在。");
        ValidateJump(JumpHost);
        if(DetailedJumps==null||DetailedJumps.Count>10||DetailedJumps.Any(jump=>jump==null)||DetailedJumps.Select(jump=>jump.Id).Distinct().Count()!=DetailedJumps.Count)throw new ArgumentException("详细跳板机配置无效，最多 10 台且不能重复。");
        if(DetailedJumps.Count>0&&JumpHost.Length>0)throw new ArgumentException("详细跳板机与别名跳板路径不能同时填写。");
        foreach(var jump in DetailedJumps)jump.ToProfile().Validate(checkFiles);
        if(!Enum.IsDefined(Proxy)||!Enum.IsDefined(X11)||XDisplay==null||XDisplay.Any(char.IsControl)||XDisplay.Any(char.IsWhiteSpace))throw new ArgumentException("SSH 网络选项无效。");
        if(Proxy!=SshNetworkProxy.None&&(!PortForward.Host(ProxyHost,false)||ProxyPort is <1 or >65535))throw new ArgumentException("SSH 代理地址或端口无效。");
        if(Forwards==null||Forwards.Count>32||Forwards.Any(forward=>forward==null))throw new ArgumentException("端口转发最多 32 项。");var listeners=new HashSet<string>();foreach(var forward in Forwards){forward.Validate();if(!listeners.Add((forward.Kind==ForwardKind.Remote?"remote":"local")+":"+forward.BindAddress+":"+forward.ListenPort))throw new ArgumentException("端口转发存在重复监听地址和端口。");}
    }
    public static string ExpandPath(string path)
    {
        if(path=="~")return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if(path.StartsWith("~/")||path.StartsWith(@"~\"))return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),path[2..]);
        return Environment.ExpandEnvironmentVariables(path);
    }
    public static void ValidateJump(string jump)
    {
        if(string.IsNullOrWhiteSpace(jump)||jump=="none")return;
        var parts=jump.Split(',');
        if(parts.Length>10)throw new ArgumentException("最多支持 10 级跳板。");
        foreach(var part in parts){
            var match=Regex.Match(part,@"\A(?:[A-Za-z0-9_][A-Za-z0-9_.-]*@)?(?:[A-Za-z0-9_][A-Za-z0-9_.-]*|\[[A-Fa-f0-9:.%]+\])(?::([0-9]+))?\z");
            if(!match.Success)throw new ArgumentException("跳板应为 SSH 别名或 user@host:port；多级用逗号分隔。");
            if(match.Groups[1].Success&&(!int.TryParse(match.Groups[1].Value,out var port)||port is <1 or >65535))throw new ArgumentException("跳板端口应在 1–65535 之间。");
        }
    }
    public string[] SshOptions(bool interactive=true)
    {
        Validate();
        var a=new List<string>(interactive?["-tt","-e","none"]:["-T"]);
        void Option(string value){a.Add("-o");a.Add(value);}
        if(ConfigFile.Length>0){a.Add("-F");a.Add(ExpandPath(ConfigFile));}
        if(DebugLogging)a.Add("-vv");
        if(KeepAlive){Option("ServerAliveInterval=30");Option("ServerAliveCountMax=6");}
        if(Compression.HasValue)Option("Compression="+(Compression.Value?"yes":"no"));
        if(ConnectTimeout>0)Option("ConnectTimeout="+ConnectTimeout);
        Option("ForwardX11="+(X11==X11Mode.Disabled?"no":"yes"));if(X11!=X11Mode.Disabled)Option("ForwardX11Trusted="+(X11==X11Mode.Trusted?"yes":"no"));
        if(Proxy!=SshNetworkProxy.None&&DetailedJumps.Count==0&&(JumpHost.Length==0||JumpHost=="none"))Option("ProxyCommand="+SshProxy.Command(this));
        if(interactive&&Forwards.Count>0){Option("ExitOnForwardFailure=yes");foreach(var forward in Forwards)a.AddRange(forward.Arguments());}
        switch(Authentication){
            case AuthenticationMode.Automatic:
                Option("PreferredAuthentications=publickey,password,keyboard-interactive,gssapi-with-mic,hostbased");if(KeyFile.Length>0)Option("IdentitiesOnly=yes");break;
            case AuthenticationMode.Password:
                Option("PubkeyAuthentication=no");Option("PasswordAuthentication=yes");Option("KbdInteractiveAuthentication=yes");Option("PreferredAuthentications=keyboard-interactive,password");break;
            case AuthenticationMode.Key:
                Option("PubkeyAuthentication=yes");Option("PasswordAuthentication=no");Option("KbdInteractiveAuthentication=no");Option("PreferredAuthentications=publickey");break;
        }
        if(Port>0){a.Add("-p");a.Add(Port.ToString());}
        if(User.Length>0){a.Add("-l");a.Add(User);}
        if(Authentication!=AuthenticationMode.Password&&KeyFile.Length>0){a.Add("-i");a.Add(ExpandPath(KeyFile));}
        if(JumpHost.Length>0){a.Add("-J");a.Add(JumpHost);}
        else if(DetailedJumps.Count>0){a.Add("-J");a.Add(string.Join(',',DetailedJumps.Select(jump=>(jump.User.Length>0?jump.User+"@":"")+jump.Host+(jump.Port>0?":"+jump.Port:""))));}
        return a.ToArray();
    }
    public string[] SshArguments()=>SshOptions().Concat(["--",Host.Trim('[',']')]).ToArray();
}
public static class ProfileStore
{
    private const int MaxFileBytes = 2 * 1024 * 1024;
    public static string DirectoryPath => Environment.GetCommandLineArgs().Contains("--self-test")?Path.Combine(AppContext.BaseDirectory,"selftest-profile-data"):Environment.GetCommandLineArgs().Contains("--smoke-test")?Path.Combine(AppContext.BaseDirectory,"smoke-profile-data"):Environment.GetCommandLineArgs().Contains("--ssh-integration")?Path.Combine(AppContext.BaseDirectory,"ssh-profile-data"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyTermWindows");
    public static string DefaultPath => Path.Combine(DirectoryPath, "servers.json");
    public static List<ServerProfile> Load(string? path = null)
    {
        path ??= DefaultPath;
        if (!File.Exists(path)) return [];
        if (new FileInfo(path).Length > MaxFileBytes) throw new IOException("服务器配置超过 2 MiB。");
        var profiles=JsonSerializer.Deserialize<List<ServerProfile>>(File.ReadAllText(path)) ?? throw new InvalidDataException("服务器配置必须是连接数组，不能为 null。");
        Validate(profiles);
        return profiles;
    }
    private static void Validate(IReadOnlyCollection<ServerProfile> profiles)
    {
        var ids=new HashSet<Guid>();
        foreach(var profile in profiles){
            if(profile is null)throw new InvalidDataException("服务器配置包含空连接。");
            profile.Validate(checkFiles:false);
            if(!ids.Add(profile.Id))throw new InvalidDataException("服务器配置包含重复的连接 ID。");
        }
    }
    public static void Save(IEnumerable<ServerProfile> profiles, string? path = null)
    {
        var snapshot=profiles.ToList();Validate(snapshot);
        var content=JsonSerializer.SerializeToUtf8Bytes(snapshot,new JsonSerializerOptions { WriteIndented = true });
        if(content.Length>MaxFileBytes)throw new IOException("服务器配置超过 2 MiB。");
        path = Path.GetFullPath(path ?? DefaultPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try {
            File.WriteAllBytes(temp, content);
            File.Move(temp, path, true);
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
public static class WindowsCommandLine
{
    public static string Quote(string value)
    {
        var result = new System.Text.StringBuilder("\"");
        int slashes = 0;
        foreach (char c in value) {
            if (c == '\\') { slashes++; continue; }
            if (c == '"') { result.Append('\\', slashes * 2 + 1).Append(c); slashes = 0; continue; }
            result.Append('\\', slashes).Append(c); slashes = 0;
        }
        return result.Append('\\', slashes * 2).Append('"').ToString();
    }
    public static string Build(string executable, IEnumerable<string> args) => string.Join(" ", new[] { executable }.Concat(args).Select(Quote));
}
