using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
namespace MyTerm.Windows;
public sealed class ConPtySession : IDisposable
{
    public event Action<byte[]>? Output;
    public event Action<int>? Exited;
    private IntPtr pseudo, process, job;
    private TrzszFilterProcess? filter;
    public event Action<Exception>? Failed;
    internal int TransferHelperProcessId=>filter?.ProcessId??0;
    private FileStream? input, output;
    private Task? reader, waiter, writer;
    private readonly System.Threading.Channels.Channel<string> writes=System.Threading.Channels.Channel.CreateBounded<string>(new System.Threading.Channels.BoundedChannelOptions(32){SingleReader=true,FullMode=System.Threading.Channels.BoundedChannelFullMode.Wait});
    private int disposed;
    private int lastColumns,lastRows;
    private readonly object writeGate = new();
    private readonly object pseudoGate = new();
    private readonly SemaphoreSlim inputOrder=new(1,1);
    internal int ProcessId {get;private set;}
    public bool IsRunning => Volatile.Read(ref disposed) == 0 && process != IntPtr.Zero && Native.WaitForSingleObject(process, 0) == 258;
    public void Start(string executable, string[] args, string? cwd = null, IReadOnlyDictionary<string,string>? environment = null,int columns=120,int rows=32,bool transferFilter=false,string? rawArguments=null)
    {
        if (pseudo != IntPtr.Zero || disposed != 0) throw new InvalidOperationException("Session cannot be started twice.");
        if (!File.Exists(executable)) throw new FileNotFoundException("找不到可执行文件。", executable);
        IntPtr inRead = 0, inWrite = 0, outRead = 0, outWrite = 0, attributes = 0, environmentBlock = 0;
        try {
            Check(Native.CreatePipe(out inRead, out inWrite, IntPtr.Zero, 0));
            Check(Native.CreatePipe(out outRead, out outWrite, IntPtr.Zero, 0));
            lastColumns=Math.Clamp(columns,2,500);lastRows=Math.Clamp(rows,1,300);
            Marshal.ThrowExceptionForHR(Native.CreatePseudoConsole(new Coord((short)lastColumns,(short)lastRows), inRead, outWrite, 0x10, out pseudo));
            Native.CloseHandle(inRead); inRead = 0;
            Native.CloseHandle(outWrite); outWrite = 0;
            IntPtr size = 0;
            Native.InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
            attributes = Marshal.AllocHGlobal(size);
            Check(Native.InitializeProcThreadAttributeList(attributes, 1, 0, ref size));
            Check(Native.UpdateProcThreadAttribute(attributes, 0, (IntPtr)0x00020016, pseudo, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero));
            var startup = new StartupInfoEx { AttributeList = attributes };
            startup.StartupInfo.Size = Marshal.SizeOf<StartupInfoEx>();
            job = Native.CreateJobObject(IntPtr.Zero, null);
            Check(job != IntPtr.Zero);
            var limits = new JobLimits { Basic = new BasicLimits { Flags = 0x2000 } };
            Check(Native.SetInformationJobObject(job, 9, ref limits, (uint)Marshal.SizeOf<JobLimits>()));
            var variables=TerminalEnvironment.Interactive(environment);
            environmentBlock=Marshal.StringToHGlobalUni(string.Join('\0',variables.OrderBy(pair=>pair.Key,StringComparer.OrdinalIgnoreCase).Select(pair=>pair.Key+"="+pair.Value))+"\0\0");
            // GUI components and launchers may install redirected process handles.
            // ConPTY children must attach their own console standard handles.
            Native.SetStdHandle(-10,IntPtr.Zero);Native.SetStdHandle(-11,IntPtr.Zero);Native.SetStdHandle(-12,IntPtr.Zero);
            var commandLine=rawArguments!=null?WindowsCommandLine.Quote(executable)+(rawArguments.Length>0?" "+rawArguments:""):string.Equals(executable,WslIntegration.Executable,StringComparison.OrdinalIgnoreCase)?WslIntegration.CommandLine(args):WindowsCommandLine.Build(executable,args);
            Check(Native.CreateProcess(executable, new StringBuilder(commandLine), IntPtr.Zero, IntPtr.Zero, false, 0x00080004 | (environmentBlock!=IntPtr.Zero?0x400u:0), environmentBlock, cwd, ref startup, out var pi));
            process = pi.Process;ProcessId=checked((int)pi.ProcessId);
            try {
                Check(Native.AssignProcessToJobObject(job, process));
                Check(Native.ResumeThread(pi.Thread) != uint.MaxValue);
            } catch { Native.TerminateProcess(process, 1); throw; }
            finally { Native.CloseHandle(pi.Thread); }
            input = new FileStream(new SafeFileHandle(inWrite, true), FileAccess.Write, 4096, false); inWrite = 0;
            output = new FileStream(new SafeFileHandle(outRead, true), FileAccess.Read, 8192, false); outRead = 0;
            if(transferFilter)filter=new TrzszFilterProcess(lastColumns,bytes=>Output?.Invoke(bytes),WriteRaw,error=>{lock(pseudoGate){if(disposed==0&&process!=IntPtr.Zero)Native.TerminateProcess(process,1);}if(disposed==0)Failed?.Invoke(error);},environment,cwd);
            writer = Task.Run(async () => {
                try {
                    await foreach(var value in writes.Reader.ReadAllAsync()) {
                        if(filter!=null)await filter.WriteInput(value,CancellationToken.None);
                        else WriteRaw(Encoding.UTF8.GetBytes(value));
                    }
                }catch(Exception ex) when(ex is IOException or ObjectDisposedException) { }
            });
            // Anonymous-pipe Read and process waits block for the full session.
            // Keep them off the shared pool used by UI continuations and input.
            reader = Task.Factory.StartNew(() => {
                var buffer = new byte[8192];
                try { int count; while ((count = output.Read(buffer, 0, buffer.Length)) > 0) {if(filter!=null)filter.FeedOutput(buffer[..count]);else Output?.Invoke(buffer[..count]);} }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException or System.Threading.Channels.ChannelClosedException) { }
            },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
            var runningProcess = process;
            waiter = Task.Factory.StartNew(() => {
                Native.WaitForSingleObject(runningProcess, uint.MaxValue);
                Native.GetExitCodeProcess(runningProcess, out var code);
                writes.Writer.TryComplete();
                CloseConsole();
                reader?.GetAwaiter().GetResult();
                try{if(filter!=null&&disposed==0)filter.CompleteOutput().GetAwaiter().GetResult();}catch(Exception error){code=1;if(disposed==0)Failed?.Invoke(error);}
                Exited?.Invoke(unchecked((int)code));
            },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        } catch { Dispose(); throw; }
        finally {
            foreach (var handle in new[] { inRead, inWrite, outRead, outWrite }) if (handle != IntPtr.Zero) Native.CloseHandle(handle);
            if (attributes != IntPtr.Zero) { Native.DeleteProcThreadAttributeList(attributes); Marshal.FreeHGlobal(attributes); }
            if (environmentBlock != IntPtr.Zero) Marshal.FreeHGlobal(environmentBlock);
        }
    }
    private void WriteRaw(byte[] bytes){lock(writeGate){if(disposed==0&&input!=null){input.Write(bytes);input.Flush();}}}
    public void Write(string value)
    {
        if(disposed!=0||input==null)return;
        if(value.Length>65536)throw new ArgumentException("单次输入最多 65,536 字符，请分段粘贴。");
        if(!writes.Writer.TryWrite(value))throw new InvalidOperationException("输入队列繁忙，请稍后重试。");
    }
    public async Task WriteAsync(string value,CancellationToken token=default)
    {
        if(value.Length>8*1024*1024+64)throw new ArgumentException("单次粘贴最多 8M 个字符，请分段粘贴。");
        await inputOrder.WaitAsync(token);
        try{
            if(disposed!=0)throw new ObjectDisposedException(nameof(ConPtySession));
            for(int offset=0;offset<value.Length;){
                int count=Math.Min(16384,value.Length-offset);
                if(offset+count<value.Length&&char.IsHighSurrogate(value[offset+count-1]))count--;
                await writes.Writer.WriteAsync(value.Substring(offset,count),token);offset+=count;
            }
        }finally{inputOrder.Release();}
    }
    internal void CancelTransfer()=>filter?.CancelTransfer();
    public void Resize(int cols, int rows)
    {
        cols=Math.Clamp(cols,2,500);rows=Math.Clamp(rows,1,300);
        lock(pseudoGate){if (disposed == 0 && pseudo != IntPtr.Zero&&(cols!=lastColumns||rows!=lastRows)){
            Marshal.ThrowExceptionForHR(Native.ResizePseudoConsole(pseudo, new Coord((short)cols,(short)rows)));lastColumns=cols;lastRows=rows;filter?.Resize(cols);}}
    }
    private void CloseConsole()
    {
        IntPtr owned;lock(pseudoGate){owned=pseudo;pseudo=IntPtr.Zero;}
        if(owned!=IntPtr.Zero)Native.ClosePseudoConsole(owned);
    }
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        writes.Writer.TryComplete();
        filter?.Dispose();
        if (job != IntPtr.Zero) Native.TerminateJobObject(job, 1);
        if (process != IntPtr.Zero) {
            Native.TerminateProcess(process, 1);
            CloseConsole();
            try { waiter?.Wait(2000); } catch (AggregateException) { }
        }
        lock (writeGate) { try{input?.Dispose();}catch(IOException){ } }
        CloseConsole();
        output?.Dispose();
        lock(pseudoGate){if (process != IntPtr.Zero) Native.CloseHandle(process);if (job != IntPtr.Zero) Native.CloseHandle(job);process = job = 0;}
    }
    private static void Check(bool ok) { if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error()); }
    [StructLayout(LayoutKind.Sequential)] internal readonly struct Coord(short x, short y) { public readonly short X = x, Y = y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] internal struct StartupInfo {
        public int Size; public string? Reserved, Desktop, Title; public int X,Y,XSize,YSize,XCountChars,YCountChars,FillAttribute,Flags;
        public short ShowWindow, Reserved2Size; public IntPtr Reserved2, StdInput, StdOutput, StdError;
    }
    [StructLayout(LayoutKind.Sequential)] internal struct StartupInfoEx { public StartupInfo StartupInfo; public IntPtr AttributeList; }
    [StructLayout(LayoutKind.Sequential)] internal struct ProcessInformation { public IntPtr Process, Thread; public uint ProcessId, ThreadId; }
    [StructLayout(LayoutKind.Sequential)] internal struct BasicLimits { public long ProcessTime, JobTime; public uint Flags; public UIntPtr MinWorkingSet,MaxWorkingSet; public uint ActiveProcesses; public UIntPtr Affinity; public uint Priority,Scheduling; }
    [StructLayout(LayoutKind.Sequential)] internal struct IoCounters { public ulong A,B,C,D,E,F; }
    [StructLayout(LayoutKind.Sequential)] internal struct JobLimits { public BasicLimits Basic; public IoCounters Io; public UIntPtr ProcessMemory,JobMemory,PeakProcess,PeakJob; }
    internal static class Native {
        [DllImport("kernel32.dll",SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool SetStdHandle(int id,IntPtr handle);
        [DllImport("kernel32.dll", SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool CreatePipe(out IntPtr read,out IntPtr write,IntPtr attributes,uint size);
        [DllImport("conpty.dll",EntryPoint="ConptyCreatePseudoConsole")] internal static extern int CreatePseudoConsole(Coord size,IntPtr input,IntPtr output,uint flags,out IntPtr handle);
        [DllImport("conpty.dll",EntryPoint="ConptyResizePseudoConsole")] internal static extern int ResizePseudoConsole(IntPtr handle,Coord size);
        [DllImport("conpty.dll",EntryPoint="ConptyClosePseudoConsole")] internal static extern void ClosePseudoConsole(IntPtr handle);
        [DllImport("kernel32.dll",SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref IntPtr size);
        [DllImport("kernel32.dll",SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool UpdateProcThreadAttribute(IntPtr list,uint flags,IntPtr attribute,IntPtr value,IntPtr size,IntPtr previous,IntPtr result);
        [DllImport("kernel32.dll")] internal static extern void DeleteProcThreadAttributeList(IntPtr list);
        [DllImport("kernel32.dll",EntryPoint="CreateProcessW",CharSet=CharSet.Unicode,SetLastError=true)] [return: MarshalAs(UnmanagedType.Bool)] internal static extern bool CreateProcess(string app,StringBuilder command,IntPtr processAttributes,IntPtr threadAttributes,bool inherit,uint flags,IntPtr environment,string? cwd,ref StartupInfoEx startup,out ProcessInformation info);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern uint ResumeThread(IntPtr thread);
        [DllImport("kernel32.dll")] internal static extern uint WaitForSingleObject(IntPtr handle,uint ms);
        [DllImport("kernel32.dll")] internal static extern bool GetExitCodeProcess(IntPtr handle,out uint code);
        [DllImport("kernel32.dll")] internal static extern bool TerminateProcess(IntPtr handle,uint code);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll",EntryPoint="CreateJobObjectW",CharSet=CharSet.Unicode,SetLastError=true)] internal static extern IntPtr CreateJobObject(IntPtr security,string? name);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool SetInformationJobObject(IntPtr job,int info,ref JobLimits limits,uint length);
        [DllImport("kernel32.dll",SetLastError=true)] internal static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
        [DllImport("kernel32.dll")] internal static extern bool TerminateJobObject(IntPtr job,uint code);
    }
}
