using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.WebSockets;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
namespace MyTerm.Windows;

// Private child, capability and verified thread per association. Never published
// in external MCP discovery; loopback traffic explicitly bypasses HTTP proxies.
internal sealed class CodexBackgroundServer : IDisposable
{
    internal const string TokenVariable="MYTERM_PRIVATE_CODEX_TOKEN";
    private readonly ClientWebSocket socket=new();private readonly CancellationTokenSource lifetime=new();private readonly SemaphoreSlim sendGate=new(1,1);
    private readonly ConcurrentDictionary<string,TaskCompletionSource<JsonElement>> requests=new();
    private readonly string capability=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private string? root;private Process? child;private ChildProcessJob? childJob;private int disposed;
    public string Address{get;private set;}="";public string ThreadId{get;private set;}="";
    public bool Connected=>Volatile.Read(ref disposed)==0&&socket.State==WebSocketState.Open;
    public event Action? Disconnected;
    internal async Task Start(string executable,IReadOnlyDictionary<string,string> environment,string[] connectionArguments,CodexConversation conversation,CancellationToken token)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token,lifetime.Token);deadline.CancelAfter(TimeSpan.FromSeconds(18));
        root=Path.Combine(ProfileStore.DirectoryPath,"CodexRuntime",Guid.NewGuid().ToString("N"));
        for(string? parent=Path.GetDirectoryName(root);parent!=null;parent=Path.GetDirectoryName(parent))if(Directory.Exists(parent)&&(File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0)throw new IOException("后台目录包含重解析点。");
        Directory.CreateDirectory(root);var acl=new DirectorySecurity();var sid=WindowsIdentity.GetCurrent().User!;acl.SetOwner(sid);acl.SetAccessRuleProtection(true,false);foreach(var identity in new[]{sid,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null)})acl.AddAccessRule(new FileSystemAccessRule(identity,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));new DirectoryInfo(root).SetAccessControl(acl);
        string file=Path.Combine(root,"capability");await File.WriteAllTextAsync(file,capability,new UTF8Encoding(false),deadline.Token);
        var start=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=conversation.Directory,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        for(int i=0;i<connectionArguments.Length-1;i++)if(connectionArguments[i]=="-c"&&i+1<connectionArguments.Length) {start.ArgumentList.Add("-c");start.ArgumentList.Add(connectionArguments[++i]);}
        foreach(var arg in new[]{"app-server","--listen","ws://127.0.0.1:0","--ws-auth","capability-token","--ws-token-file",file})start.ArgumentList.Add(arg);
        foreach(var pair in environment)start.Environment[pair.Key]=pair.Value;
        child=Process.Start(start)??throw new IOException("无法启动 Codex 后台进程。");childJob=new(child);child.StandardInput.Close();_=Drain(child.StandardOutput,lifetime.Token);
        const string prefix="listening on: ws://127.0.0.1:";int read=0;
        while(Address.Length==0){string line=await child.StandardError.ReadLineAsync(deadline.Token)??throw new IOException("Codex 后台进程已退出。");read+=line.Length;if(read>65536)throw new IOException("Codex 后台初始化信息过大。");line=line.Trim();if(line.StartsWith(prefix,StringComparison.Ordinal)&&ushort.TryParse(line[prefix.Length..],out var port)&&port>0)Address="ws://127.0.0.1:"+port;}
        _=Drain(child.StandardError,lifetime.Token);socket.Options.Proxy=null;socket.Options.SetRequestHeader("Authorization","Bearer "+capability);await socket.ConnectAsync(new Uri(Address),deadline.Token);_=Receive();
        await Rpc("initialize",new{clientInfo=new{name="myterm_windows",version=typeof(CodexBackgroundServer).Assembly.GetName().Version?.ToString(3)}},deadline.Token);
        await Send(new{method="initialized",@params=new{}},deadline.Token);
        var resumed=await Rpc("thread/resume",new{threadId=conversation.Id,sandbox="read-only",approvalPolicy="on-request"},deadline.Token);
        if(resumed.GetProperty("sandbox").GetProperty("type").GetString()!="readOnly"||resumed.GetProperty("thread").GetProperty("id").GetString()!=conversation.Id||!string.Equals(Path.GetFullPath(resumed.GetProperty("thread").GetProperty("cwd").GetString()!),Path.GetFullPath(conversation.Directory),StringComparison.OrdinalIgnoreCase))throw new IOException("Codex 后台对话或工作目录不匹配。");
        ThreadId=conversation.Id;
    }
    private static async Task Drain(StreamReader reader,CancellationToken token){try{var buffer=new char[4096];while(await reader.ReadAsync(buffer.AsMemory(),token)>0){}}catch(Exception ex)when(ex is IOException or OperationCanceledException or ObjectDisposedException){}}
    private async Task Send(object message,CancellationToken token){byte[] data=JsonSerializer.SerializeToUtf8Bytes(message);await sendGate.WaitAsync(token);try{await socket.SendAsync(data.AsMemory(),WebSocketMessageType.Text,true,token);}finally{sendGate.Release();}}
    internal async Task<JsonElement> Rpc(string method,object parameters,CancellationToken token){if(!Connected)throw new IOException("Codex 后台连接已断开。");string id=Guid.NewGuid().ToString("D");var pending=new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);if(!requests.TryAdd(id,pending))throw new IOException("Duplicate RPC ID");using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token,lifetime.Token);deadline.CancelAfter(TimeSpan.FromSeconds(15));try{await Send(new{id,method,@params=parameters},deadline.Token);var reply=await pending.Task.WaitAsync(deadline.Token);if(reply.TryGetProperty("error",out var error))throw new IOException(method+": "+(error.TryGetProperty("message",out var message)?CodexProxy.SafeDiagnostic(message.GetString()??""):"request rejected")+"; "+"Codex 后台拒绝请求；未自动重试。");return reply.GetProperty("result").Clone();}finally{requests.TryRemove(id,out _);}}
    private async Task Receive(){try{var buffer=new byte[16384];while(!lifetime.IsCancellationRequested){using var bytes=new MemoryStream();ValueWebSocketReceiveResult part;do{part=await socket.ReceiveAsync(buffer.AsMemory(),lifetime.Token);if(part.MessageType==WebSocketMessageType.Close)return;if(part.MessageType!=WebSocketMessageType.Text||bytes.Length+part.Count>32*1048576)throw new IOException("Invalid background message");bytes.Write(buffer,0,part.Count);}while(!part.EndOfMessage);using var doc=JsonDocument.Parse(bytes.ToArray());if(doc.RootElement.TryGetProperty("id",out var id)&&id.ValueKind==JsonValueKind.String&&requests.TryGetValue(id.GetString()!,out var pending))pending.TrySetResult(doc.RootElement.Clone());}}catch(Exception ex)when(ex is IOException or WebSocketException or JsonException or OperationCanceledException or ObjectDisposedException){}finally{foreach(var pending in requests.Values)pending.TrySetException(new IOException("Codex 后台连接已断开。"));socket.Abort();Disconnected?.Invoke();}}
    internal string[] TerminalArguments(string[] arguments,IDictionary<string,string> environment){int resume=Array.IndexOf(arguments,"resume");if(!Connected||resume<0)throw new IOException("Codex 后台连接已断开。");environment[TokenVariable]=capability;return ["--remote",Address,"--remote-auth-token-env",TokenVariable,"-c","tui.collapse_turn_details=true",..arguments[resume..]];}
    internal static object CompletionEnvelope(object result){var root=JsonSerializer.SerializeToElement(result);bool transfer=root.TryGetProperty("operation",out _);string[] allowed=transfer?["job_id","state","operation","completed","skipped","failed","failures_truncated","total_bytes","processed_bytes","transferred_bytes","resumed_bytes","next_action"]:["job_id","state","output","exit_code","remote_process_state","next_offset","total_characters","truncated","incomplete","incomplete_reason","output_complete","all_retained_output_delivered","output_discarded","output_mode","can_execute_next_command","next_action"];if(!root.TryGetProperty("job_id",out var id)||!Guid.TryParse(id.GetString(),out _)||root.GetProperty("state").GetString() is not ("completed" or "failed" or "cancelled" or "timed_out" or "rejected")||root.TryGetProperty("user_stopped",out var stopped)&&stopped.GetBoolean())throw new IOException("Invalid background result");return root.EnumerateObject().Where(p=>allowed.Contains(p.Name)).ToDictionary(p=>p.Name,p=>p.Value.Clone());}
    public async Task<bool> Deliver(object result,CancellationToken token){var root=JsonSerializer.SerializeToElement(result);return await ToolResult(root.TryGetProperty("operation",out _)?"transfer_status":"command_status",CompletionEnvelope(result),token);}
    public Task<bool> Answer(string id,string answer,CancellationToken token)=>ToolResult("ask_user",new{question_id=id,answer},token);
    private async Task<bool> ToolResult(string tool,object output,CancellationToken token){try{var result=await Rpc("turn/start",new{threadId=ThreadId,input=Array.Empty<string>(),toolOutput=new{name=tool,@namespace="myterm",output=JsonSerializer.Serialize(output)}},token);return result.TryGetProperty("turn",out var turn)&&turn.TryGetProperty("id",out var id)&&id.ValueKind==JsonValueKind.String&&!string.IsNullOrEmpty(id.GetString());}catch(Exception ex)when(ex is IOException or OperationCanceledException or WebSocketException or JsonException){return false;}}
    public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;lifetime.Cancel();socket.Abort();socket.Dispose();childJob?.Dispose();if(child!=null){try{if(!child.HasExited){child.Kill(true);child.WaitForExit(2000);}}catch(InvalidOperationException){}child.Dispose();}if(root!=null&&Path.GetFullPath(root).StartsWith(Path.GetFullPath(Path.Combine(ProfileStore.DirectoryPath,"CodexRuntime"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(root))Directory.Delete(root,true);}
}
