using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
namespace MyTerm.Windows;

internal static class SshTransferChecks
{
    private sealed class ImmediateProgress(Action<(ulong Done,ulong Total)> action) : IProgress<(ulong Done,ulong Total)>{public void Report((ulong Done,ulong Total) value)=>action(value);}
    public static async Task Run(ServerProfile profile,Window owner,string directory,Action<bool,string> check)
    {
        var payload=RandomNumberGenerator.GetBytes(512123);var source=Path.Combine(directory,"resume source 中文.bin");File.WriteAllBytes(source,payload);var local=Path.Combine(directory,"resume download.bin");var remote=directory.Replace('\\','/')+"/resume-target.bin";
        var none=new ImmediateProgress(_=>{});
        using(var partial=await SftpClient.Connect(profile,owner,CancellationToken.None))
        using(var stop=new CancellationTokenSource()){
            try{await partial.Upload(source,remote,new ImmediateProgress(value=>{if(value.Done>=98304)stop.Cancel();}),stop.Token);throw new Exception("Upload unexpectedly completed");}catch(OperationCanceledException){}
        }
        using(var resumed=await SftpClient.Connect(profile,owner,CancellationToken.None)){
            ulong first=ulong.MaxValue;await resumed.Upload(source,remote,new ImmediateProgress(value=>{if(first==ulong.MaxValue)first=value.Done;}),CancellationToken.None);check(first>=98304,"SFTP upload resumes a validated nonzero offset after reconnect");
            using(var stop=new CancellationTokenSource()){try{await resumed.Download(remote,local,(ulong)payload.Length,new ImmediateProgress(value=>{if(value.Done>=131072)stop.Cancel();}),stop.Token);throw new Exception("Download unexpectedly completed");}catch(OperationCanceledException){}}
        }
        using(var resumed=await SftpClient.Connect(profile,owner,CancellationToken.None)){
            ulong first=ulong.MaxValue;await resumed.Download(remote,local,(ulong)payload.Length,new ImmediateProgress(value=>{if(first==ulong.MaxValue)first=value.Done;}),CancellationToken.None);check(first>=131072&&File.ReadAllBytes(local).SequenceEqual(payload),"SFTP download resumes after reconnect with complete hash-equivalent content");check(resumed.FileBytesReceived==(ulong)payload.Length-first,"clean download resume transfers only missing bytes over SFTP");
            using(var stop=new CancellationTokenSource()){try{await resumed.Download(remote,local+".corrupt",(ulong)payload.Length,new ImmediateProgress(value=>{if(value.Done>=32768)stop.Cancel();}),stop.Token);}catch(OperationCanceledException){}}
        }
        var corrupt=Directory.GetFiles(directory,"resume download.bin.corrupt.myterm-part-*").Single(path=>!path.EndsWith(".json"));using(var file=File.OpenWrite(corrupt)){file.WriteByte((byte)(payload[0]^255));}
        using(var resumed=await SftpClient.Connect(profile,owner,CancellationToken.None)){bool rejected=false;try{await resumed.Download(remote,local+".corrupt",(ulong)payload.Length,none,CancellationToken.None);}catch(IOException){rejected=true;}check(rejected&&File.Exists(corrupt),"SFTP rejects corrupt retained partial and preserves it for inspection");}
        using(var compatibility=await SftpClient.Connect(profile,owner,CancellationToken.None)){
            // Simulate a peer without the optional extension while retaining real SFTP operations.
            typeof(SftpClient).GetField("atomicRename",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(compatibility,false);
            var replacement=payload.Concat(new byte[]{9,8,7}).ToArray();File.WriteAllBytes(source,replacement);await compatibility.Upload(source,remote,none,CancellationToken.None);await compatibility.Download(remote,local,(ulong)replacement.Length,none,CancellationToken.None);
            check(File.ReadAllBytes(local).SequenceEqual(replacement),"SFTP compatibility replacement commits complete data without posix-rename");check(!(await compatibility.List(directory.Replace('\\','/'),CancellationToken.None)).Any(item=>item.Name.Contains(".myterm-backup-")),"successful SFTP backup replacement removes its backup");
        }
        await Forwarding(profile,owner,check);
        await Trzsz(profile,directory,check);
    }
    private static int FreePort(){var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();return port;}
    private static async Task Forwarding(ServerProfile profile,Window owner,Action<bool,string> check)
    {
        var echo=new TcpListener(IPAddress.Loopback,0);echo.Start();int target=((IPEndPoint)echo.LocalEndpoint).Port;
        using var lifetime=new CancellationTokenSource(TimeSpan.FromSeconds(50));
        async Task Echo(){try{while(!lifetime.IsCancellationRequested){using var peer=await echo.AcceptTcpClientAsync(lifetime.Token);var data=new byte[128];int count=await peer.GetStream().ReadAsync(data,lifetime.Token);await peer.GetStream().WriteAsync(data.AsMemory(0,count),lifetime.Token);}}catch(OperationCanceledException){}}
        var server=Echo();
        try{foreach(var kind in new[]{ForwardKind.Local,ForwardKind.Remote,ForwardKind.Dynamic}){
            int port=FreePort();var rule=new PortForward{Kind=kind,ListenPort=port,DestinationHost="127.0.0.1",DestinationPort=target};var runtime=new ForwardRuntime(owner,profile,rule,lifetime.Token);var running=runtime.Enable();
            var timer=Stopwatch.StartNew();bool connected=false;while(timer.Elapsed<TimeSpan.FromSeconds(12)&&!running.IsCompleted){try{using var probe=new TcpClient();await probe.ConnectAsync(IPAddress.Loopback,port,lifetime.Token);connected=true;break;}catch(SocketException){await Task.Delay(80,lifetime.Token);}}
            if(!connected)throw new Exception("Forward did not listen: "+runtime.Diagnostic);
            using(var client=new TcpClient()){await client.ConnectAsync(IPAddress.Loopback,port,lifetime.Token);var stream=client.GetStream();if(kind==ForwardKind.Dynamic){await stream.WriteAsync(new byte[]{5,1,0},lifetime.Token);var greeting=new byte[2];await stream.ReadExactlyAsync(greeting,lifetime.Token);if(!greeting.SequenceEqual(new byte[]{5,0}))throw new Exception("SOCKS greeting failed");await stream.WriteAsync(new byte[]{5,1,0,1,127,0,0,1,(byte)(target>>8),(byte)target},lifetime.Token);var response=new byte[10];await stream.ReadExactlyAsync(response,lifetime.Token);if(response[1]!=0)throw new Exception("SOCKS connection failed");}var marker=Encoding.UTF8.GetBytes("FORWARD_"+kind);await stream.WriteAsync(marker,lifetime.Token);var reply=new byte[marker.Length];await stream.ReadExactlyAsync(reply,lifetime.Token);check(reply.SequenceEqual(marker),"real "+kind+" forwarding transfers bytes");}
            runtime.Disable();await running.WaitAsync(TimeSpan.FromSeconds(8));bool stopped=false;try{using var probe=new TcpClient();await probe.ConnectAsync(IPAddress.Loopback,port,lifetime.Token);}catch(SocketException){stopped=true;}check(stopped,"disable "+kind+" forwarding closes listener without changing saved rules");
        }
            var occupied=new TcpListener(IPAddress.Loopback,0);occupied.Start();int occupiedPort=((IPEndPoint)occupied.LocalEndpoint).Port;var retry=new ForwardRuntime(owner,profile,new PortForward{ListenPort=occupiedPort,DestinationPort=target},lifetime.Token);
            try{await retry.Enable().WaitAsync(TimeSpan.FromSeconds(12));check(retry.Diagnostic.Contains("bind",StringComparison.OrdinalIgnoreCase)||retry.Diagnostic.Contains("forward",StringComparison.OrdinalIgnoreCase),"listener conflict is reported without terminating primary SSH");}finally{occupied.Stop();}
            var retried=retry.Enable();await Task.Delay(800,lifetime.Token);using(var probe=new TcpClient()){await probe.ConnectAsync(IPAddress.Loopback,occupiedPort,lifetime.Token);check(probe.Connected,"failed forwarding rule can retry after listener conflict is removed");}retry.Disable();await retried.WaitAsync(TimeSpan.FromSeconds(8));
            var stillAvailable=await SshTools.Run(SshTools.Executable,profile.SshOptions(false).Concat(["--",profile.Host,"echo FORWARD_HOST_OK"]),10);check(stillAvailable.Code==0&&stillAvailable.Output.Contains("FORWARD_HOST_OK"),"forwarding failure/disable leaves SSH host usable");
        }finally{lifetime.Cancel();echo.Stop();try{await server;}catch(SocketException){}catch(ObjectDisposedException){}}
    }
    private static async Task Trzsz(ServerProfile profile,string directory,Action<bool,string> check)
    {
        var executable=TrzszSupport.Executable;check(File.Exists(executable),"bundled trzsz native component exists");
        var result=await SshTools.Run(executable,["--version"]);check(result.Code==0&&result.Output.Contains("1.2.1"),"bundled trzsz component version verified");
        using var exited=new ManualResetEventSlim();var output=new StringBuilder();using var terminal=new ConPtySession();terminal.Output+=bytes=>{lock(output)output.Append(Encoding.UTF8.GetString(bytes));};terminal.Exited+=_=>exited.Set();
        var launch=TrzszSupport.Wrap(SshTools.Executable,profile.SshArguments().Concat(["echo TRZSZ_SSH_OK"]).ToArray());terminal.Start(launch.Executable,launch.Arguments,directory);
        check(exited.Wait(15000),"trzsz wrapper native SSH exits");lock(output)check(output.ToString().Contains("TRZSZ_SSH_OK"),"trzsz wrapping retains native SSH connection and output");
        var destination=Path.Combine(directory,"trzsz received");Directory.CreateDirectory(destination);var home=Path.Combine(directory,"trzsz isolated home");Directory.CreateDirectory(home);File.WriteAllText(Path.Combine(home,".trzsz.conf"),"DefaultDownloadPath = "+destination.Replace('\\','/')+"\n");
        var source=Path.Combine(directory,"trzsz 中文 payload.bin");var payload=RandomNumberGenerator.GetBytes(150123);File.WriteAllBytes(source,payload);
        var sender=Path.Combine(AppContext.BaseDirectory,"Transfer","tsz.exe");
        var command=WindowsCommandLine.Build("powershell.exe",["-NoProfile","-NonInteractive","-Command","& '"+sender.Replace("'","''")+"' -q -y '"+source.Replace("'","''")+"'"]);
        using var transfer=new ConPtySession();using var done=new ManualResetEventSlim();var trace=new StringBuilder();transfer.Output+=bytes=>{lock(trace)trace.Append(Encoding.UTF8.GetString(bytes));};transfer.Exited+=_=>done.Set();
        launch=TrzszSupport.Wrap(SshTools.Executable,profile.SshArguments().Concat([command]).ToArray());transfer.Start(launch.Executable,launch.Arguments,directory,new Dictionary<string,string>{{"USERPROFILE",home}});
        if(!done.Wait(25000)){transfer.Dispose();throw new Exception("trzsz real SSH transfer timed out: "+trace.ToString()[..Math.Min(trace.Length,1500)]);}
        var received=Path.Combine(destination,Path.GetFileName(source));check(File.Exists(received)&&File.ReadAllBytes(received).SequenceEqual(payload),"real trzsz transfer through SSH/ConPTY preserves Unicode filename and binary hash");
        var uploads=Path.Combine(directory,"trzsz uploaded");Directory.CreateDirectory(uploads);using var upload=new ConPtySession();using var uploadedExit=new ManualResetEventSlim();var uploadOutput=new StringBuilder();upload.Output+=bytes=>{lock(uploadOutput)uploadOutput.Append(Encoding.UTF8.GetString(bytes));};upload.Exited+=_=>uploadedExit.Set();
        launch=TrzszSupport.Wrap(SshTools.Executable,profile.SshArguments().Concat(["cmd.exe /d /q /k"]).ToArray());upload.Start(launch.Executable,launch.Arguments,directory);await Task.Delay(700);
        var sentinel=Path.Combine(directory,"trzsz-upload-shell-ready.txt");
        await upload.WriteAsync("set \"PATH="+Path.GetDirectoryName(sender)+";%PATH%\"\rcd /d \""+uploads+"\"\recho UPLOAD_FIXTURE_READY > \""+sentinel+"\"\r");
        var waiting=Stopwatch.StartNew();while(waiting.Elapsed<TimeSpan.FromSeconds(10)&&!File.Exists(sentinel))await Task.Delay(80);
        if(!File.Exists(sentinel))throw new Exception("trzsz upload shell fixture was not ready: "+uploadOutput.ToString()[..Math.Min(uploadOutput.Length,3000)]);await Task.Delay(300);await upload.WriteAsync("\""+source+"\" ");
        var uploaded=Path.Combine(uploads,Path.GetFileName(source));waiting.Restart();bool complete=false;
        while(waiting.Elapsed<TimeSpan.FromSeconds(20)){
            try{if(File.Exists(uploaded)&&new FileInfo(uploaded).Length==payload.Length){complete=File.ReadAllBytes(uploaded).SequenceEqual(payload);if(complete)break;}}
            catch(IOException ex)when((ex.HResult&0xffff) is 32 or 33){/* The receiver may still hold its write handle after reaching the final length. */}
            await Task.Delay(100);
        }
        check(complete,"real trzsz upload through native SSH validates complete binary hash");await upload.WriteAsync("exit\r");uploadedExit.Wait(5000);
    }
}
