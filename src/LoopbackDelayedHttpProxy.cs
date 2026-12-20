using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
namespace MyTerm.Windows;

// Synthetic one-connection fixture. The fixed loopback destination cannot be
// selected by requests. Its real handshake delay proves separate deadlines.
internal sealed class LoopbackDelayedHttpProxy : IDisposable
{
    private readonly TcpListener listener=new(IPAddress.Loopback,0);
    private readonly CancellationTokenSource stop=new();
    private readonly Task serving;
    private TcpClient? client,upstream;
    public int Port{get;}
    public LoopbackDelayedHttpProxy(string host,int port){if(!IPAddress.TryParse(host,out var address)||!IPAddress.IsLoopback(address))throw new ArgumentException("Fixture destination must be loopback");listener.Start();Port=((IPEndPoint)listener.LocalEndpoint).Port;serving=Task.Run(async()=>{
        try{using var accepted=await listener.AcceptTcpClientAsync(stop.Token);client=accepted;var input=accepted.GetStream();var header=new List<byte>();var one=new byte[1];while(header.Count<8192){if(await input.ReadAsync(one,stop.Token)==0)throw new IOException("Incomplete fixture CONNECT");header.Add(one[0]);if(header.Count>=4&&header.TakeLast(4).SequenceEqual(new byte[]{13,10,13,10}))break;}string request=Encoding.ASCII.GetString(header.ToArray());if(!request.StartsWith("CONNECT "+host+":"+port+" ",StringComparison.Ordinal))throw new IOException("Unexpected fixture CONNECT destination");await Task.Delay(2200,stop.Token);using var target=new TcpClient();upstream=target;await target.ConnectAsync(address,port,stop.Token);await input.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 Connection Established\r\n\r\n"),stop.Token);var remote=target.GetStream();var forward=input.CopyToAsync(remote,stop.Token);var backward=remote.CopyToAsync(input,stop.Token);await Task.WhenAny(forward,backward);accepted.Dispose();target.Dispose();try{await Task.WhenAll(forward,backward);}catch(Exception ex)when(ex is IOException or ObjectDisposedException or OperationCanceledException){}}catch(OperationCanceledException)when(stop.IsCancellationRequested){}catch(IOException)when(stop.IsCancellationRequested){}catch(SocketException)when(stop.IsCancellationRequested){}catch(ObjectDisposedException)when(stop.IsCancellationRequested){}
    });}
    public void Dispose(){stop.Cancel();listener.Stop();client?.Dispose();upstream?.Dispose();if(!serving.Wait(5000))throw new TimeoutException("Fixture proxy failed to exit");serving.GetAwaiter().GetResult();stop.Dispose();}
}
