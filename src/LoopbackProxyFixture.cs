using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
namespace MyTerm.Windows;

// Test-only proxy: forwards exclusively to explicitly allowed loopback SSH ports.
internal sealed class LoopbackProxyFixture : IDisposable
{
    private readonly TcpListener listener=new(IPAddress.Loopback,0);
    private readonly CancellationTokenSource lifetime=new();
    private readonly bool socks;
    private readonly HashSet<int> allowed;
    private readonly ConcurrentDictionary<TcpClient,byte> connections=new();
    public ConcurrentQueue<int> Destinations{get;}=new();
    public int Port=>((IPEndPoint)listener.LocalEndpoint).Port;
    public LoopbackProxyFixture(bool socks,IEnumerable<int> ports){this.socks=socks;allowed=ports.ToHashSet();listener.Start();_=Listen();}
    private async Task Listen(){try{while(!lifetime.IsCancellationRequested){var client=await listener.AcceptTcpClientAsync(lifetime.Token);connections.TryAdd(client,0);_=Serve(client);}}catch(Exception ex)when(ex is SocketException or IOException or ObjectDisposedException or OperationCanceledException){ }}
    private async Task Serve(TcpClient client)
    {
        using(client)
        using(var remote=new TcpClient())try{
            var token=lifetime.Token;var stream=client.GetStream();string host;int port;
            if(socks){var greeting=await Read(stream,2,token);var methods=await Read(stream,greeting[1],token);if(greeting[0]!=5||!methods.Contains((byte)0))return;await stream.WriteAsync(new byte[]{5,0},token);var connect=await Read(stream,4,token);if(connect[0]!=5||connect[1]!=1||connect[3]!=3)return;int size=(await Read(stream,1,token))[0];host=Encoding.UTF8.GetString(await Read(stream,size,token));var bytes=await Read(stream,2,token);port=(bytes[0]<<8)|bytes[1];}
            else{var header=await Header(stream,token);var line=header.Split("\r\n")[0].Split(' ');if(line.Length!=3||line[0]!="CONNECT"||!Uri.TryCreate("https://"+line[1],UriKind.Absolute,out var uri))return;host=uri.Host;port=uri.Port;}
            if(host is not ("127.0.0.1" or "localhost")||!allowed.Contains(port))return;Destinations.Enqueue(port);await remote.ConnectAsync(IPAddress.Loopback,port,token);var upstream=remote.GetStream();
            await stream.WriteAsync(socks?new byte[]{5,0,0,1,127,0,0,1,0,0}:Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n"),token);
            using var relay=CancellationTokenSource.CreateLinkedTokenSource(token);var incoming=upstream.CopyToAsync(stream,32768,relay.Token);var outgoing=stream.CopyToAsync(upstream,32768,relay.Token);await Task.WhenAny(incoming,outgoing);relay.Cancel();try{await Task.WhenAll(incoming,outgoing);}catch(OperationCanceledException){ }
        }catch(Exception ex)when(ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException){ }finally{connections.TryRemove(client,out _);}
    }
    private static async Task<byte[]> Read(Stream stream,int count,CancellationToken token){var bytes=new byte[count];await stream.ReadExactlyAsync(bytes,token);return bytes;}
    private static async Task<string> Header(Stream stream,CancellationToken token){using var result=new MemoryStream();int tail=0;while(result.Length<16384){var single=await Read(stream,1,token);result.WriteByte(single[0]);tail=(tail<<8)|single[0];if(tail==0x0d0a0d0a)return Encoding.ASCII.GetString(result.ToArray());}throw new IOException("Proxy header too large");}
    public void Dispose(){lifetime.Cancel();listener.Stop();foreach(var client in connections.Keys)client.Dispose();}
}
