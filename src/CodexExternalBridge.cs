using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MyTerm.Windows;

// External clients receive read access only. Internal per-tab execution tokens
// never appear in tool arguments or in the discovery file.
internal sealed class CodexExternalBridge : IDisposable
{
    private sealed record Descriptor(string Pipe,string Token);
    private static string DescriptorPath=>Path.Combine(ProfileStore.DirectoryPath,"codex-external.dpapi");
    private readonly Descriptor descriptor=new("MyTerm-External-"+Guid.NewGuid().ToString("N"),Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    private readonly Func<Task<CodexSshAssociation[]>> associations;private readonly CancellationTokenSource lifetime=new();private NamedPipeServerStream? waiting;private readonly byte[] contents;
    internal CodexExternalBridge(Func<Task<CodexSshAssociation[]>> associations){this.associations=associations;contents=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(descriptor),null,DataProtectionScope.CurrentUser);Directory.CreateDirectory(ProfileStore.DirectoryPath);File.WriteAllBytes(DescriptorPath,contents);_=Listen();}
    internal static (string Pipe,string Token) Discover(){if(!File.Exists(DescriptorPath)||new FileInfo(DescriptorPath).Length>8192)throw new IOException("MyTerm external MCP is unavailable. Open MyTerm and explicitly associate an SSH tab first.");var value=JsonSerializer.Deserialize<Descriptor>(ProtectedData.Unprotect(File.ReadAllBytes(DescriptorPath),null,DataProtectionScope.CurrentUser))??throw new IOException("Invalid external bridge discovery");return(value.Pipe,value.Token);}
    private async Task Listen(){try{while(!lifetime.IsCancellationRequested){var pipe=new NamedPipeServerStream(descriptor.Pipe,PipeDirection.InOut,8,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);waiting=pipe;try{await pipe.WaitForConnectionAsync(lifetime.Token);}catch{pipe.Dispose();throw;}waiting=null;_=Serve(pipe);}}catch(OperationCanceledException){}catch(ObjectDisposedException){}catch(IOException){}}
    private async Task Serve(NamedPipeServerStream pipe){using(pipe)try{var request=await AuthWire.Read<CodexSshAssociation.McpBridgeRequest>(pipe,lifetime.Token);if(request.Token!=descriptor.Token)return;CodexSshAssociation.McpBridgeReply response;try{
        var active=(await associations()).Where(a=>a.Connected).ToArray();
        if(request.Name=="list_sessions")response=new(new{sessions=active.GroupBy(a=>a.Target.Id).Select(g=>new{session_id=g.Key,title=g.First().Target.Title,endpoint=g.First().Target.Endpoint,execution_authorization=new{enabled=false},connection_instructions="External clients have read access only and cannot borrow internal execution grants."}).ToArray()},null);
        else{
            if(request.Name is not ("read_output" or "capture_history" or "read_history_page"))throw new IOException("External clients cannot borrow an internal Codex tab's execution or local file access authorization.");
            if(!request.Arguments.TryGetProperty("session_id",out var id)||!Guid.TryParse(id.GetString(),out var target))throw new IOException("Invalid SSH session ID");var association=active.FirstOrDefault(a=>a.Target.Id==target)??throw new IOException("SSH target is not explicitly associated or is disconnected");
            using var forward=new NamedPipeClientStream(".",association.PipeName,PipeDirection.InOut,PipeOptions.Asynchronous);await forward.ConnectAsync(3000,lifetime.Token);await AuthWire.Write(forward,request with{Token=association.Token},lifetime.Token);response=await AuthWire.Read<CodexSshAssociation.McpBridgeReply>(forward,lifetime.Token);
        }
    }catch(Exception ex){response=new(null,ex.Message);}await AuthWire.Write(pipe,response,lifetime.Token);}catch(IOException){}catch(OperationCanceledException){}catch(ObjectDisposedException){}catch(JsonException){}}
    public void Dispose(){if(lifetime.IsCancellationRequested)return;lifetime.Cancel();waiting?.Dispose();try{if(File.Exists(DescriptorPath)&&File.ReadAllBytes(DescriptorPath).SequenceEqual(contents))File.Delete(DescriptorPath);}catch(IOException){}catch(UnauthorizedAccessException){}}
}
