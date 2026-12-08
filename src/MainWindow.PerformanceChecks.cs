using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct ProcessEntry{public uint size,usage,id;public UIntPtr heap;public uint module,threads,parent;public int priority;public uint flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;}
    [DllImport("kernel32.dll")]private static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool Process32First(IntPtr snapshot,ref ProcessEntry entry);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool Process32Next(IntPtr snapshot,ref ProcessEntry entry);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr hwnd);
    private static List<(int Id,int Parent)> ProcessParents(){
        var result=new List<(int,int)>();var snapshot=CreateToolhelp32Snapshot(2,0);if(snapshot==new IntPtr(-1))throw new System.ComponentModel.Win32Exception();
        try{var entry=new ProcessEntry{size=(uint)Marshal.SizeOf<ProcessEntry>()};if(Process32First(snapshot,ref entry))do{result.Add(((int)entry.id,(int)entry.parent));}while(Process32Next(snapshot,ref entry));}finally{CloseHandle(snapshot);}return result;
    }
    private static int[] ProcessTree(){var parents=ProcessParents();var ids=new HashSet<int>{Environment.ProcessId};using var own=Process.GetCurrentProcess();var start=own.StartTime;var excluded=new HashSet<int>();bool added;do{added=false;foreach(var entry in parents)if(!ids.Contains(entry.Id)&&!excluded.Contains(entry.Id)&&ids.Contains(entry.Parent))try{using var child=Process.GetProcessById(entry.Id);if(child.StartTime<start)excluded.Add(entry.Id);else if(ids.Add(entry.Id))added=true;}catch(ArgumentException){excluded.Add(entry.Id);}}while(added);return ids.ToArray();}
    private async Task CheckPerformance(){
        string report=Path.Combine(AppContext.BaseDirectory,"performance-result.json");string progressReport=Path.Combine(AppContext.BaseDirectory,"performance-progress.txt");File.WriteAllText(progressReport,"START performance regression\n");void Progress(string value)=>File.AppendAllText(progressReport,DateTime.UtcNow.ToString("O")+" "+value+"\n");var measurements=new List<object>();var children=new HashSet<int>();int code=1;
        try{
            Application.Current.ShutdownMode=ShutdownMode.OnExplicitShutdown;Application.Current.Exit+=(_,e)=>Progress("APPLICATION EXIT "+e.ApplicationExitCode);DesktopInput.RequireDesktop();await DesktopInput.Activate(this);
            SettingsStore.Save(SettingsStore.Current with{LocalShell=LocalShell.CommandPrompt,ConfirmClose=false});
            async Task<double> Echo(string marker){Progress("ECHO "+marker);
                var pane=Current!.Pane;await DesktopInput.Click(pane);var watch=Stopwatch.StartNew();await DesktopInput.Text("echo "+marker);await DesktopInput.Keys(0x0D);
                string screen="";for(int i=0;i<200;i++){screen=await pane.ReadScreen();if(screen.Split('\n').Any(s=>s.Trim()==marker))return watch.Elapsed.TotalMilliseconds;await Task.Delay(10);}throw new Exception("Interactive shell response timed out; synthetic screen tail="+screen[^Math.Min(screen.Length,2000)..]);
            }
            object Memory(int sessions){Progress("MEMORY "+sessions);long working=0,privateBytes=0;int count=0;using var own=Process.GetCurrentProcess();foreach(int id in ProcessTree()){if(id!=Environment.ProcessId)children.Add(id);try{using var p=Process.GetProcessById(id);working+=p.WorkingSet64;privateBytes+=p.PrivateMemorySize64;count++;}catch(ArgumentException){}}
                return new{sessions,processes=count,appWorkingSetMiB=own.WorkingSet64/1048576.0,appPrivateMiB=own.PrivateMemorySize64/1048576.0,managedAllocatedMiB=GC.GetTotalAllocatedBytes(false)/1048576.0,workingSetMiB=working/1048576.0,privateMiB=privateBytes/1048576.0};}
            async Task Idle(int sessions){
                static double Cpu(int[] ids){double sum=0;foreach(int id in ids)try{using var p=Process.GetProcessById(id);sum+=p.TotalProcessorTime.TotalMilliseconds;}catch(ArgumentException){}return sum;}
                await Task.Delay(500);var ids=ProcessTree();double before=Cpu(ids);long allocated=GC.GetTotalAllocatedBytes(false);var wall=Stopwatch.StartNew();await Task.Delay(3000);double cpu=Cpu(ids)-before;measurements.Add(new{sessions,idleWallMs=wall.Elapsed.TotalMilliseconds,idleCpuMs=cpu,oneCoreCpuPercent=100*cpu/wall.Elapsed.TotalMilliseconds,idleManagedAllocationKiB=(GC.GetTotalAllocatedBytes(false)-allocated)/1024.0});
            }
            await DesktopInput.Keys(0x11,0x54);await Echo("MYTERM_PERF_READY");
            using(var own=Process.GetCurrentProcess())measurements.Add(new{launchToFirstConfirmedShellMs=(DateTime.UtcNow-own.StartTime.ToUniversalTime()).TotalMilliseconds});
            measurements.Add(Memory(1));await Idle(1);
            for(int count=2;count<=20;count++){await DesktopInput.Keys(0x11,0x54);await Echo("MYTERM_PERF_READY_"+count);if(count is 5 or 10){measurements.Add(Memory(count));await Idle(count);}}
            measurements.Add(Memory(20));await Idle(20);var latency=new List<double>();for(int n=0;n<5;n++)latency.Add(await Echo("MYTERM_PERF_LATENCY_"+n));
            measurements.Add(new{keyboardToConfirmedShellMs=latency,includesInputDriverWaitMs=280,measurement="SendInput plus accessibility-observed shell output; not photon latency"});
            var busy=Current;await DesktopInput.Text("for /l %i in (1,1,15000) do @echo MYTERM_BACKGROUND_%i");await DesktopInput.Keys(0x0D);await DesktopInput.Keys(0x11,0x10,0x09);
            for(int n=0;n<50&&Current==busy;n++)await Task.Delay(20);if(Current==busy)throw new Exception("Tab switch did not complete during background output");
            measurements.Add(new{responseUnderBackgroundOutputMs=await Echo("MYTERM_PERF_RESPONSIVE")});measurements.Add(Memory(20));
            var nativeWindows=AllSessions.Select(s=>s.Pane.NativeHandleForCheck).ToArray();
            for(int n=0;n<19;n++)await DesktopInput.Keys(0x11,0x10,0x57);for(int n=0;n<100&&tabs.Items.Count!=1;n++)await Task.Delay(20);if(tabs.Items.Count!=1)throw new Exception("Closing 19 tabs did not leave exactly one session");await Echo("MYTERM_PERF_AFTER_CLOSE");await Task.Delay(500);int nativeRemaining=nativeWindows.Count(IsWindow);measurements.Add(new{closedTabs=19,nativeTerminalWindowsRemaining=nativeRemaining});if(nativeRemaining!=1)throw new Exception("Closed tabs retained native terminal HWND resources");measurements.Add(new{stage="after closing 19 tabs",memory=Memory(1)});await Idle(1);
            Progress("CLOSING WINDOW");Close();Progress("WINDOW CLOSED");for(int i=0;i<50&&children.Any(id=>ProcessParents().Any(p=>p.Id==id));i++)await Task.Delay(100);
            var live=ProcessParents().Select(p=>p.Id).ToHashSet();var remaining=children.Where(live.Contains).Select(id=>{using var p=Process.GetProcessById(id);return new{id,name=p.ProcessName};}).ToArray();measurements.Add(new{ownedChildrenRemaining=remaining});if(remaining.Length!=0)throw new Exception("Owned terminal child processes remain after closing");code=0;
        }catch(Exception e){Progress("FAIL "+e.GetType().Name+": "+e.Message);measurements.Add(new{error=e.ToString()});}
        finally{File.WriteAllText(report,JsonSerializer.Serialize(new{passed=code==0,measurements},new JsonSerializerOptions{WriteIndented=true}));Application.Current.Shutdown(code);}
    }
}
