using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
namespace MyTerm.Windows;

// Matches macOS CodexSOCKSProxy: authenticated loopback HTTP CONNECT -> SOCKS5.
// Destination names travel to the SOCKS server, without local destination DNS.
internal sealed class CodexSocksProxy : IDisposable
{
    private readonly TcpListener listener=new(IPAddress.Loopback,0);
    private readonly CancellationTokenSource cancellation=new();
    private readonly ConcurrentDictionary<TcpClient,byte> clients=new();
    private readonly SemaphoreSlim capacity=new(32,32);
    private readonly string host,user,password,expected;
    private readonly int port;
    public Uri ProxyUri {get;}
    public CodexSocksProxy(string host,int port,string user,string password)
    {
        if(Encoding.UTF8.GetByteCount(user)>255||Encoding.UTF8.GetByteCount(password)>255)throw new ArgumentException("SOCKS5 用户名或密码超过 255 字节。");
        this.host=host;this.port=port;this.user=user;this.password=password;
        var secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        expected="Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes("myterm:"+secret));
        listener.Start(32);
        ProxyUri=new Uri($"http://myterm:{secret}@127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}");
        _=Accept();
    }
    private async Task Accept()
    {
        try{
            while(!cancellation.IsCancellationRequested){
                var client=await listener.AcceptTcpClientAsync(cancellation.Token);
                if(!capacity.Wait(0)){client.Dispose();continue;}
                clients.TryAdd(client,0);_=Serve(client);
            }
        }catch(Exception ex) when(ex is OperationCanceledException or SocketException or ObjectDisposedException){ }
    }
    private async Task Serve(TcpClient client)
    {
        using var owned=client;
        using var upstream=new TcpClient();
        try{
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);timeout.CancelAfter(TimeSpan.FromSeconds(15));
            var token=timeout.Token;var input=client.GetStream();
            var header=await ReadHeader(input,token);var lines=header.Split("\r\n",StringSplitOptions.None);var request=lines[0].Split(' ');
            bool authenticated=lines.Skip(1).Any(line=>line.StartsWith("Proxy-Authorization:",StringComparison.OrdinalIgnoreCase)&&line[(line.IndexOf(':')+1)..].Trim()==expected);
            if(!authenticated){await Send(input,"HTTP/1.1 407 Proxy Authentication Required\r\nProxy-Authenticate: Basic realm=\"MyTerm\"\r\nContent-Length: 0\r\n\r\n",token);return;}
            if(request.Length!=3||request[0]!="CONNECT"||!Uri.TryCreate("https://"+request[1],UriKind.Absolute,out var destination)||destination.UserInfo.Length>0||destination.AbsolutePath!="/"||destination.Query.Length>0||destination.Fragment.Length>0||destination.Port is <1 or >65535){await Send(input,"HTTP/1.1 400 Bad Request\r\nContent-Length: 0\r\n\r\n",token);return;}
            var name=Encoding.UTF8.GetBytes(destination.IdnHost.Trim('[',']'));
            if(name.Length is 0 or >255)throw new IOException("SOCKS5 destination name too long.");
            await upstream.ConnectAsync(host,port,token);var remote=upstream.GetStream();
            byte method=(byte)(user.Length==0?0:2);
            await remote.WriteAsync(new byte[]{5,1,method},token);var reply=await Read(remote,2,token);
            if(reply[0]!=5||reply[1]!=method)throw new IOException("SOCKS5 authentication method rejected.");
            if(method==2){
                var username=Encoding.UTF8.GetBytes(user);var secret=Encoding.UTF8.GetBytes(password);
                await remote.WriteAsync(new byte[]{1,(byte)username.Length}.Concat(username).Concat([(byte)secret.Length]).Concat(secret).ToArray(),token);
                reply=await Read(remote,2,token);if(reply[0]!=1||reply[1]!=0)throw new IOException("SOCKS5 authentication rejected.");
            }
            await remote.WriteAsync(new byte[]{5,1,0,3,(byte)name.Length}.Concat(name).Concat([(byte)(destination.Port>>8),(byte)(destination.Port&255)]).ToArray(),token);
            reply=await Read(remote,4,token);if(reply[0]!=5||reply[1]!=0||reply[2]!=0)throw new IOException("SOCKS5 connection rejected.");
            int addressLength=reply[3] switch{1=>4,4=>16,3=>(await Read(remote,1,token))[0],_=>throw new IOException("Invalid SOCKS5 reply.")};
            await Read(remote,addressLength+2,token);
            await Send(input,"HTTP/1.1 200 Connection Established\r\n\r\n",token);
            timeout.CancelAfter(Timeout.InfiniteTimeSpan);
            var outgoing=input.CopyToAsync(remote,32768,token);var incoming=remote.CopyToAsync(input,32768,token);
            await Task.WhenAny(outgoing,incoming);timeout.Cancel();
            try{await Task.WhenAll(outgoing,incoming);}catch(OperationCanceledException){ }
        }catch(Exception ex) when(ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException){ }
        finally{clients.TryRemove(client,out _);capacity.Release();}
    }
    private static async Task<byte[]> Read(Stream stream,int count,CancellationToken token){var data=new byte[count];await stream.ReadExactlyAsync(data,token);return data;}
    private static Task Send(Stream stream,string value,CancellationToken token)=>stream.WriteAsync(Encoding.ASCII.GetBytes(value),token).AsTask();
    private static async Task<string> ReadHeader(Stream stream,CancellationToken token)
    {
        using var result=new MemoryStream();var single=new byte[1];int tail=0;
        while(result.Length<16384){await stream.ReadExactlyAsync(single,token);result.WriteByte(single[0]);tail=(tail<<8)|single[0];if(tail==0x0d0a0d0a)return Encoding.ASCII.GetString(result.ToArray());}
        throw new IOException("Proxy header too large.");
    }
    public void Dispose(){if(cancellation.IsCancellationRequested)return;cancellation.Cancel();listener.Stop();foreach(var client in clients.Keys)client.Dispose();}
}
