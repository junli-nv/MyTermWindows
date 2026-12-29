using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
namespace MyTerm.Windows;

// Synthetic CLI transport; only reachable through the existing explicit console
// fixture host. No accounts, models, real conversations or remote hosts.
internal static class CodexBackgroundFixture
{
    internal static int Run(string root,string[] args)=>Serve(root,args).GetAwaiter().GetResult();
    private static async Task<int> Serve(string root,string[] args){string capability=File.ReadAllText(args[Array.IndexOf(args,"--ws-token-file")+1]);var reserve=new TcpListener(IPAddress.Loopback,0);reserve.Start();int port=((IPEndPoint)reserve.LocalEndpoint).Port;reserve.Stop();using var listener=new HttpListener();listener.Prefixes.Add("http://127.0.0.1:"+port+"/");listener.Start();Console.Error.WriteLine("listening on: ws://127.0.0.1:"+port);Console.Error.Flush();while(true){var context=await listener.GetContextAsync();if(!context.Request.IsWebSocketRequest||context.Request.Headers["Authorization"]!="Bearer "+capability){context.Response.StatusCode=401;context.Response.Close();continue;}var socket=(await context.AcceptWebSocketAsync(null)).WebSocket;_=Client(socket,root);}}
    private static async Task Client(WebSocket socket,string root){using(socket)try{var buffer=new byte[16384];while(socket.State==WebSocketState.Open){using var bytes=new MemoryStream();WebSocketReceiveResult part;do{part=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),CancellationToken.None);if(part.MessageType==WebSocketMessageType.Close)return;bytes.Write(buffer,0,part.Count);if(bytes.Length>1048576)return;}while(!part.EndOfMessage);using var doc=JsonDocument.Parse(bytes.ToArray());var request=doc.RootElement;if(!request.TryGetProperty("id",out var id))continue;string method=request.GetProperty("method").GetString()!;var parameters=request.GetProperty("params");object result;
        if(method=="initialize")result=new{serverInfo="synthetic-background"};
        else if(method=="thread/resume"){string key=parameters.GetProperty("threadId").GetString()!;using var threads=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"threads.json")));var thread=threads.RootElement.GetProperty(key);result=new{sandbox=new{type="readOnly"},thread=new{id=key,cwd=thread.GetProperty("Cwd").GetString()}};}
        else if(method=="turn/start"){File.AppendAllText(Path.Combine(root,"background-results.jsonl"),parameters.GetRawText()+"\n");if(File.Exists(Path.Combine(root,"reject-completion"))){await Reply(new{id=id.Clone(),error=new{code=-32000,message="synthetic rejection"}});continue;}if(File.Exists(Path.Combine(root,"delay-completion-ack")))await Task.Delay(3000);result=new{turn=new{id=Guid.NewGuid().ToString("D")}};}
        else throw new IOException("Unexpected fixture background method");await Reply(new{id=id.Clone(),result});
        async Task Reply(object value)=>await socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(value)),WebSocketMessageType.Text,true,CancellationToken.None);
    }}catch(Exception ex)when(ex is IOException or WebSocketException or JsonException or ObjectDisposedException){}}
}
