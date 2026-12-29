using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
namespace MyTerm.Windows;
public static class CoreChecks
{
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern IntPtr CommandLineToArgvW(string line,out int count);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);
    public static int Run()
    {
        var report=new StringBuilder();
        void Check(bool value,string description){if(!value)throw new Exception(description);report.AppendLine("PASS "+description);}
        try{
            SshClientChecks.Run(Check);
            var clock=DateTimeOffset.UtcNow;var log=new DiagnosticLog(3,()=>clock);log.Record(DiagnosticEvent.Marker);Check(log.Snapshot().Entries.Length==0,"diagnostics off by default");log.Start();for(int i=1;i<=5;i++)log.Record(DiagnosticEvent.Output,bytes:i);var trace=log.Snapshot();Check(trace.Entries.Select(e=>e.ByteCount).SequenceEqual(new int?[]{3,4,5})&&trace.Dropped==3,"diagnostics bounded ordered ring records loss");clock=clock.AddMinutes(16);log.Record(DiagnosticEvent.Marker);Check(!log.Recording&&log.Snapshot().Entries.Length==3,"diagnostics stop automatically after time limit");log.Clear();Check(log.Snapshot().Entries.Length==0&&log.Snapshot().Started==null,"diagnostics clear removes metadata");
            var nativeInfo=Path.Combine(AppContext.BaseDirectory,"native-engine-info.json");
            if(File.Exists(nativeInfo)){
                using var info=System.Text.Json.JsonDocument.Parse(File.ReadAllText(nativeInfo));
                Check(NativeTerminalExtensions.Available,"versioned MyTerm native extension API");
                string digest=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Microsoft.Terminal.Control.dll")))).ToLowerInvariant();
                Check(info.RootElement.GetProperty("sha256").GetString()==digest,"native component provenance SHA256 matches actual DLL");
            }
            string[] arguments=["program.exe","","hello world",@"C:\key folder\","a\"b","中文","-flag",new string('\\',5)+"\"tail"];
            var argv=CommandLineToArgvW(WindowsCommandLine.Build(arguments[0],arguments.Skip(1)),out int count);
            try {Check(count==arguments.Length,"Windows argument count");for(int i=0;i<count;i++)Check(Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv,i*IntPtr.Size))==arguments[i],"argument round-trip "+i);}
            finally{LocalFree(argv);}
            var wslLine=WslIntegration.CommandLine(["--distribution","Ubuntu Test","--cd",@"C:\workspace folder\","--exec","/bin/sh","-c","printf '%s' \"hello\"","",@"C:\trailing folder\"]);
            Check(wslLine.Contains(" --distribution \"Ubuntu Test\" --cd ")&&!wslLine.Contains("\"--cd\""),"WSL option tokens remain unquoted for its raw command-line parser");
            string[] wslArguments=[WslIntegration.Executable,"--distribution","Ubuntu Test","--cd",@"C:\workspace folder\","--exec","/bin/sh","-c","printf '%s' \"hello\"","",@"C:\trailing folder\"];
            var wslArgv=CommandLineToArgvW(wslLine,out int wslCount);
            try{Check(wslCount==wslArguments.Length&&Enumerable.Range(0,wslCount).All(i=>Marshal.PtrToStringUni(Marshal.ReadIntPtr(wslArgv,i*IntPtr.Size))==wslArguments[i]),"WSL command line preserves spaced paths, trailing slashes, quotes and empty arguments");}
            finally{LocalFree(wslArgv);}
            var profile=new ServerProfile{Name="测试",Host="example.com",User="tester",Port=2222};
            profile.Validate();Check(profile.SshArguments().Contains("2222")&&profile.SshArguments()[^2]=="--"&&profile.SshArguments()[^1]=="example.com","SSH argument boundaries");
            ProfileChecks.Run(Check);
            CodexChecks.Run(Check);
            CodexJobsChecks.Run(Check).GetAwaiter().GetResult();
            SshFeatureChecks.Run(Check);
            CodexMetadataChecks.Run(Check).GetAwaiter().GetResult();
            SshKeyPermissionChecks.Run(Check);
            SshConfigChecks.Run(Check);
            SettingsChecks.Run(Check);
            InputChecks.Run(Check);
            foreach(var host in new[]{"-oProxyCommand=bad","host name","host\r\ncommand"}){
                bool rejected=false;try{(profile with{Host=host}).Validate();}catch(ArgumentException){rejected=true;}Check(rejected,"reject invalid host");
            }
            string temp=Path.Combine(Path.GetTempPath(),"MyTermChecks-"+Guid.NewGuid().ToString("N"),"servers.json");
            try{ProfileStore.Save([profile],temp);Check(ProfileStore.Load(temp).Single()==profile,"UTF-8 profile round-trip");}
            finally{Directory.Delete(Path.GetDirectoryName(temp)!,true);}
            var output=new StringBuilder();using var exited=new ManualResetEventSlim();
            using(var session=new ConPtySession()){
                session.Output+=bytes=>{lock(output)output.Append(Encoding.UTF8.GetString(bytes));};
                session.Exited+=_=>exited.Set();
                session.Start(Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);
                Check(session.IsRunning,"ConPTY process started");
                session.Resize(92,28);
                session.Write("echo MYTERM_PTY_OK\r");
                var deadline=Stopwatch.StartNew();bool found=false;
                while(deadline.Elapsed<TimeSpan.FromSeconds(10)){lock(output)found=output.ToString().Contains("MYTERM_PTY_OK");if(found)break;Thread.Sleep(30);}
                Check(found,"ConPTY input/output");
                session.Write("exit 0\r");Check(exited.Wait(5000),"ConPTY normal exit");
            }
            foreach(var probe in new[]{
                (Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),new[]{"-NoLogo","-NoProfile","-Command","Write-Output MYTERM_POWERSHELL_OK"},"MYTERM_POWERSHELL_OK"),
                (SshTools.Executable,new[]{"-V"},"OpenSSH")
            }){
                var content=new StringBuilder();using var done=new ManualResetEventSlim();
                using var child=new ConPtySession();
                child.Output+=bytes=>{lock(content)content.Append(Encoding.UTF8.GetString(bytes));};
                child.Exited+=_=>done.Set();
                child.Start(probe.Item1,probe.Item2);
                Check(done.Wait(15000),"native tool exits: "+Path.GetFileName(probe.Item1));
                var drain=Stopwatch.StartNew();bool received=false;
                while(drain.ElapsedMilliseconds<3000){lock(content)received=content.ToString().Contains(probe.Item3);if(received)break;Thread.Sleep(30);}
                Check(received,"native tool output: "+Path.GetFileName(probe.Item1));
            }
            var before=Process.GetCurrentProcess().HandleCount;
            var rawOutput=new StringBuilder();using(var rawDone=new ManualResetEventSlim())using(var rawChild=new ConPtySession()){
                int? rawExit=null;rawChild.Output+=bytes=>{lock(rawOutput)rawOutput.Append(Encoding.UTF8.GetString(bytes));};rawChild.Exited+=code=>{rawExit=code;rawDone.Set();};
                rawChild.Start(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),["--must-not-be-appended"],rawArguments:"-NoProfile -Command \"Write-Output MYTERM_RAW_ARGUMENTS_OK\"");
                Check(rawDone.Wait(15000)&&rawExit==0&&rawOutput.ToString().Contains("MYTERM_RAW_ARGUMENTS_OK"),"real ConPTY child receives custom raw arguments instead of generated arguments");
            }
            for(int i=0;i<5;i++){using var s=new ConPtySession();s.Start(Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);s.Dispose();Check(!s.IsRunning,"ConPTY cancellation "+i);}
            GC.Collect();GC.WaitForPendingFinalizers();
            Check(Process.GetCurrentProcess().HandleCount-before<30,"bounded handle growth");
            report.AppendLine("ALL CHECKS PASSED");File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"checks-result.txt"),report.ToString());return 0;
        }catch(Exception ex){report.AppendLine("FAIL "+ex);File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"checks-result.txt"),report.ToString());return 1;}
    }
}
