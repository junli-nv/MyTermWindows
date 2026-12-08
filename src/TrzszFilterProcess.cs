using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading.Channels;
namespace MyTerm.Windows;

// Upstream's stream filter sits between the native view and our one ConPTY.
// The CLI's nested system-ConPTY path is deliberately not used.
internal sealed class TrzszFilterProcess : IDisposable
{
    private readonly NamedPipeServerStream data,size;
    private readonly Process process;
    private readonly CancellationTokenSource stopped=new();
    private readonly Channel<byte[]> serverOutput=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(128){SingleReader=true,SingleWriter=true});
    private readonly Channel<int> columns=Channel.CreateBounded<int>(new BoundedChannelOptions(1){FullMode=BoundedChannelFullMode.DropOldest,SingleReader=true});
    private readonly Task stdout,serverWriter,serverReader,resizeWriter;
    private readonly Task<string> stderr;
    private readonly SemaphoreSlim clientInput=new(1,1);
    private int disposed,completing,pendingCancel;
    internal int ProcessId=>process.Id;
    internal TrzszFilterProcess(int initialColumns,Action<byte[]> output,Action<byte[]> input,Action<Exception> failed,IReadOnlyDictionary<string,string>? environment,string? workingDirectory)
    {
        string name="MyTerm-Transfer-"+Guid.NewGuid().ToString("N");
        data=new(name,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        size=new(name+"-size",PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        var start=new ProcessStartInfo(TrzszSupport.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        if(workingDirectory!=null)start.WorkingDirectory=workingDirectory;
        if(environment!=null)foreach(var key in new[]{"USERPROFILE","HOME","HOMEDRIVE","HOMEPATH"})if(environment.TryGetValue(key,out var value))start.Environment[key]=value;
        start.ArgumentList.Add(name);start.ArgumentList.Add(name+"-size");
        try{process=Process.Start(start)??throw new IOException("Cannot start transfer filter");}catch{data.Dispose();size.Dispose();throw;}
        var ready=data.WaitForConnectionAsync(stopped.Token).WaitAsync(TimeSpan.FromSeconds(10),stopped.Token);
        var sizeReady=size.WaitForConnectionAsync(stopped.Token).WaitAsync(TimeSpan.FromSeconds(10),stopped.Token);
        void Fail(Exception error){if(Volatile.Read(ref disposed)==0&&Volatile.Read(ref completing)==0&&!stopped.IsCancellationRequested)failed(error);}
        stdout=Task.Factory.StartNew(()=>{try{var buffer=new byte[8192];int n;while((n=process.StandardOutput.BaseStream.Read(buffer))>0)output(buffer[..n]);if(Volatile.Read(ref completing)==0&&Volatile.Read(ref disposed)==0)Fail(new IOException("Transfer filter closed unexpectedly"));}catch(Exception e)when(e is IOException or ObjectDisposedException or OperationCanceledException){Fail(e);}},CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        stderr=process.StandardError.ReadToEndAsync();
        serverWriter=Task.Run(async()=>{try{await ready;byte[] header=new byte[4];await foreach(var bytes in serverOutput.Reader.ReadAllAsync(stopped.Token)){BinaryPrimitives.WriteInt32LittleEndian(header,bytes.Length);await data.WriteAsync(header,stopped.Token);await data.WriteAsync(bytes,stopped.Token);}Array.Clear(header);await data.WriteAsync(header,stopped.Token);await data.FlushAsync(stopped.Token);}catch(Exception e)when(e is IOException or TimeoutException or ObjectDisposedException or OperationCanceledException){Fail(e);}});
        serverReader=Task.Run(async()=>{try{await ready;var buffer=new byte[8192];int n;while((n=await data.ReadAsync(buffer,stopped.Token))>0)input(buffer[..n]);}catch(Exception e)when(e is IOException or TimeoutException or ObjectDisposedException or OperationCanceledException){if(Volatile.Read(ref completing)==0)Fail(e);}});
        resizeWriter=Task.Run(async()=>{try{await sizeReady;await foreach(int width in columns.Reader.ReadAllAsync(stopped.Token)){if(Interlocked.Exchange(ref pendingCancel,0)==1)await size.WriteAsync(Encoding.ASCII.GetBytes("cancel\n"),stopped.Token);if(width>0)await size.WriteAsync(Encoding.ASCII.GetBytes(width+"\n"),stopped.Token);await size.FlushAsync(stopped.Token);}}catch(Exception e)when(e is IOException or TimeoutException or ObjectDisposedException or OperationCanceledException){Fail(e);}});
        Resize(initialColumns);
    }
    // Pending cancellation survives coalesced resize notifications; it never enters VT input.
    internal void CancelTransfer(){Interlocked.Exchange(ref pendingCancel,1);columns.Writer.TryWrite(0);}
    internal void Resize(int width)=>columns.Writer.TryWrite(Math.Clamp(width,2,500));
    internal void FeedOutput(byte[] bytes)=>serverOutput.Writer.WriteAsync(bytes,stopped.Token).AsTask().GetAwaiter().GetResult();
    internal async Task WriteInput(string text,CancellationToken token){await clientInput.WaitAsync(token);try{await process.StandardInput.BaseStream.WriteAsync(Encoding.UTF8.GetBytes(text),token);await process.StandardInput.BaseStream.FlushAsync(token);}finally{clientInput.Release();}}
    internal async Task CompleteOutput(){Interlocked.Exchange(ref completing,1);serverOutput.Writer.TryComplete();await serverWriter.WaitAsync(TimeSpan.FromSeconds(15));await stdout.WaitAsync(TimeSpan.FromSeconds(15));await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));if(process.ExitCode!=0)throw new IOException("Transfer filter failed: "+await stderr);}
    public void Dispose(){if(Interlocked.Exchange(ref disposed,1)!=0)return;stopped.Cancel();serverOutput.Writer.TryComplete();columns.Writer.TryComplete();data.Dispose();size.Dispose();try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}try{process.WaitForExit(2000);}catch(InvalidOperationException){}process.Dispose();}
}
