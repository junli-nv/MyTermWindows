using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace MyTerm.Windows;

internal sealed record CodexConversation(string Id,string Title,string Directory,DateTimeOffset LastOpened,Guid[] Servers){[System.Text.Json.Serialization.JsonIgnore]public string CheckStatus{get;init;}="";}
internal sealed record CodexConversationIndex(int Version,CodexConversation[] Conversations);
internal sealed class CodexThreadException(string method,int? code,string message):IOException(message)
{
    public bool Missing(string id)=>method=="thread/read"&&code==-32600&&Message=="no rollout found for thread id "+id;
}
internal sealed class CodexThreadClient : IDisposable
{
    private readonly Process process;private readonly CodexLaunchEnvironment environment;private int next;
    private CodexThreadClient(Process process,CodexLaunchEnvironment environment){this.process=process;this.environment=environment;}
    public static async Task<CodexThreadClient> Open(CancellationToken token)
    {
        var executable=CodexIntegration.ResolveExecutable();var environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,AppContext.BaseDirectory);
        var info=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardInputEncoding=new UTF8Encoding(false)};
        foreach(var arg in new[]{"-c","cli_auth_credentials_store=\"file\"","-c",CodexIntegration.DisableMyTermMcp,"app-server","--stdio"})info.ArgumentList.Add(arg);
        foreach(var pair in environment.Variables)info.Environment[pair.Key]=pair.Value;
        CodexThreadClient? client=null;try{var process=Process.Start(info)??throw new IOException("无法启动 Codex 会话管理进程。");client=new(process,environment);_=process.StandardError.ReadToEndAsync();await client.Call("initialize",new{clientInfo=new{name="myterm_windows",title="MyTerm Windows",version="2.0.0"}},token);await process.StandardInput.WriteLineAsync("{\"method\":\"initialized\",\"params\":{}}");return client;}catch{if(client!=null)client.Dispose();else environment.Dispose();throw;}
    }
    internal async Task<JsonElement> Call(string method,object parameters,CancellationToken token)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(30));int id=++next;
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new{id,method,@params=parameters}).AsMemory(),timeout.Token);await process.StandardInput.FlushAsync(timeout.Token);
        while(true){string line=await process.StandardOutput.ReadLineAsync(timeout.Token)??throw new IOException("Codex 会话管理进程已退出。");if(Encoding.UTF8.GetByteCount(line)>8*1048576)throw new IOException("Codex 会话信息过大。");using var response=JsonDocument.Parse(line);var root=response.RootElement;if(!root.TryGetProperty("id",out var responseId)||!responseId.TryGetInt32(out int found)||found!=id)continue;if(root.TryGetProperty("error",out var error))throw new CodexThreadException(method,error.TryGetProperty("code",out var code)?code.GetInt32():null,error.GetProperty("message").GetString()??"Codex request failed");return root.GetProperty("result").Clone();}
    }
    public async Task<string> Create(string directory,string title,CancellationToken token){var result=await Call("thread/start",new{cwd=directory,sandbox="read-only",approvalPolicy="on-request"},token);var id=result.GetProperty("thread").GetProperty("id").GetString()!;if(!Guid.TryParse(id,out _))throw new IOException("Codex 返回的对话 ID 无效。");await Rename(id,title,token);return id;}
    public async Task<string?> Read(CodexConversation record,CancellationToken token){var result=await Call("thread/read",new{threadId=record.Id,includeTurns=false},token);var thread=result.GetProperty("thread");if(thread.GetProperty("id").GetString()!=record.Id||!string.Equals(Path.GetFullPath(thread.GetProperty("cwd").GetString()!),Path.GetFullPath(record.Directory),StringComparison.OrdinalIgnoreCase))throw new IOException("Codex 对话工作目录与记录不一致。");return thread.TryGetProperty("name",out var title)&&title.ValueKind==JsonValueKind.String?title.GetString():null;}
    public async Task Rename(string id,string title,CancellationToken token)=>await Call("thread/name/set",new{threadId=id,name=CodexConversations.ValidTitle(title)},token);
    public void Dispose(){try{if(!process.HasExited){process.Kill(true);if(!process.WaitForExit(2000))throw new IOException("Codex metadata process did not exit in time.");}}catch(InvalidOperationException){}process.Dispose();environment.Dispose();}
}
internal static class CodexConversations
{
    internal static string IndexPath=>Path.Combine(ProfileStore.DirectoryPath,"codex-conversations.json");
    internal static IReadOnlyList<CodexConversation> Load(){if(!File.Exists(IndexPath))return [];if(new FileInfo(IndexPath).Length>32*1048576)throw new IOException("Codex 对话索引超过大小限制。");var index=JsonSerializer.Deserialize<CodexConversationIndex>(File.ReadAllText(IndexPath))??throw new IOException("Codex 对话索引无效。");if(index.Version!=1||index.Conversations.Select(c=>c.Id).Distinct().Count()!=index.Conversations.Length||index.Conversations.Any(c=>!Guid.TryParse(c.Id,out _)||!Path.IsPathFullyQualified(c.Directory)||c.Servers==null))throw new IOException("Codex 对话索引无效，未覆盖原文件。");return index.Conversations;}
    internal static void Save(IEnumerable<CodexConversation> records){var data=JsonSerializer.SerializeToUtf8Bytes(new CodexConversationIndex(1,records.ToArray()),new JsonSerializerOptions{WriteIndented=true});if(data.Length>32*1048576)throw new IOException("Codex 对话索引超过大小限制。");Directory.CreateDirectory(ProfileStore.DirectoryPath);var temporary=IndexPath+"."+Guid.NewGuid().ToString("N");File.WriteAllBytes(temporary,data);try{File.Move(temporary,IndexPath,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}}
    internal static string Root=>SettingsStore.Current.CodexConversationRoot.Length==0?Path.Combine(ProfileStore.DirectoryPath,"CodexProjects","Conversations"):Path.GetFullPath(SettingsStore.Current.CodexConversationRoot);
    internal static string ValidTitle(string text){text=text.Trim();if(text.Length is <1 or >100||text.Any(char.IsControl))throw new IOException("名称需为 1–100 个字符，不能包含控制字符。");return text;}
    internal static string Unique(string title){title=ValidTitle(title);var used=Load().Select(c=>c.Title).ToHashSet(StringComparer.OrdinalIgnoreCase);if(!used.Contains(title))return title;for(int n=2;n<10000;n++){var suffix=" · "+n;var value=title[..Math.Min(title.Length,100-suffix.Length)]+suffix;if(!used.Contains(value))return value;}throw new IOException("无法生成唯一对话名称。");}
    internal static void Upsert(CodexConversation record)=>Save(Load().Where(c=>c.Id!=record.Id).Append(record));
}
