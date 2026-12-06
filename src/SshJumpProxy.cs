using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
namespace MyTerm.Windows;

// Windows OpenSSH's implicit ProxyJump command can lose quoting around -F paths.
// Each hop uses Windows argument quoting and directly inherited binary pipes.
// Passwords and private capabilities remain outside command arguments.
internal static class SshJumpProxy
{
    [DllImport("kernel32.dll")]private static extern IntPtr GetStdHandle(int id);
    [DllImport("kernel32.dll")]private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool AttachConsole(uint processId);
    [DllImport("kernel32.dll")]private static extern uint GetConsoleCP();
    [DllImport("kernel32.dll",EntryPoint="CreateFileW",CharSet=CharSet.Unicode,SetLastError=true)]private static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr attributes,uint disposition,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool WriteFile(IntPtr handle,byte[] bytes,uint length,out uint written,IntPtr overlapped);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool DuplicateHandle(IntPtr sourceProcess,IntPtr source,IntPtr destinationProcess,out IntPtr destination,uint access,bool inherit,uint options);
    internal static string Command(string route,string config)=>WindowsCommandLine.Build(Path.Combine(AppContext.BaseDirectory,"MyTerm.Askpass.exe").Replace('\\','/').Replace("%","%%"),["--ssh-jump",route.Replace("%","%%"),config.Replace('\\','/').Replace("%","%%"),"%h","%p"]);
    public static int Run(string[] args)
    {
        SafeFileHandle? fallbackError=null;
        try{
            // A GUI-subsystem ProxyCommand helper does not automatically attach to
            // OpenSSH's console. In a ConPTY/trzsz session stderr may be null.
            // Attach to recover console stderr while preserving the binary SSH
            // transport pipes; never restore a null stderr over the recovered one.
            var standard=new[]{GetStdHandle(-10),GetStdHandle(-11),GetStdHandle(-12)};
            if(GetConsoleCP()==0&&AttachConsole(uint.MaxValue))for(int i=0;i<standard.Length;i++)if(standard[i]!=IntPtr.Zero&&standard[i]!=new IntPtr(-1))ConPtySession.Native.SetStdHandle(-10-i,standard[i]);
            if(GetStdHandle(-12)==IntPtr.Zero||GetStdHandle(-12)==new IntPtr(-1)){
                fallbackError=CreateFile("NUL",0x40000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
                if(fallbackError.IsInvalid)throw new System.ComponentModel.Win32Exception();
                ConPtySession.Native.SetStdHandle(-12,fallbackError.DangerousGetHandle());
            }
            if(args.Length!=4||!PortForward.Host(args[2],false)||!int.TryParse(args[3],out int targetPort)||targetPort is <1 or >65535)return 1;
            ServerProfile.ValidateJump(args[0]);var route=args[0].Split(',');if(route.Length is <1 or >10||route.Any(string.IsNullOrWhiteSpace))return 1;
            var last=route[^1];var at=last.LastIndexOf('@');var user=at<0?"":last[..at];var endpoint=at<0?last:last[(at+1)..];string host;int port=0;
            if(endpoint.StartsWith('[')){int end=endpoint.IndexOf(']');if(end<0)return 1;host=endpoint[1..end];if(end+1<endpoint.Length)port=int.Parse(endpoint[(end+2)..]);}
            else{int colon=endpoint.LastIndexOf(':');host=colon<0?endpoint:endpoint[..colon];if(colon>=0)port=int.Parse(endpoint[(colon+1)..]);}
            var options=new List<string>{"-T","-o","PermitLocalCommand=no","-o","ClearAllForwardings=yes"};
            if(args[1].Length>0){options.Add("-F");options.Add(args[1]);}
            if(route.Length>1){options.Add("-o");options.Add("ProxyCommand="+Command(string.Join(',',route[..^1]),args[1]));}
            if(user.Length>0){options.Add("-l");options.Add(user);}if(port>0){options.Add("-p");options.Add(port.ToString());}
            options.AddRange(["-W",(args[2].Contains(':')?"["+args[2].Trim('[',']')+"]":args[2])+":"+targetPort,"--",host]);
            var duplicates=new List<IntPtr>();var pi=new ConPtySession.ProcessInformation();IntPtr job=IntPtr.Zero;
            IntPtr Duplicate(int id){if(!DuplicateHandle(GetCurrentProcess(),GetStdHandle(id),GetCurrentProcess(),out var handle,0,true,2))throw new System.ComponentModel.Win32Exception();duplicates.Add(handle);return handle;}
            try{
                var startup=new ConPtySession.StartupInfoEx{StartupInfo=new ConPtySession.StartupInfo{Size=Marshal.SizeOf<ConPtySession.StartupInfo>(),Flags=0x100,StdInput=Duplicate(-10),StdOutput=Duplicate(-11),StdError=Duplicate(-12)}};
                uint flags=0x4u|(GetConsoleCP()==0?0x08000000u:0u);
                if(!ConPtySession.Native.CreateProcess(SshTools.Executable,new StringBuilder(WindowsCommandLine.Build(SshTools.Executable,options)),IntPtr.Zero,IntPtr.Zero,true,flags,IntPtr.Zero,null,ref startup,out pi))throw new System.ComponentModel.Win32Exception();
                job=ConPtySession.Native.CreateJobObject(IntPtr.Zero,null);var limits=new ConPtySession.JobLimits{Basic=new ConPtySession.BasicLimits{Flags=0x2000}};
                if(job==IntPtr.Zero||!ConPtySession.Native.SetInformationJobObject(job,9,ref limits,(uint)Marshal.SizeOf<ConPtySession.JobLimits>())||!ConPtySession.Native.AssignProcessToJobObject(job,pi.Process)||ConPtySession.Native.ResumeThread(pi.Thread)==uint.MaxValue)throw new System.ComponentModel.Win32Exception();
                if(ConPtySession.Native.WaitForSingleObject(pi.Process,uint.MaxValue)!=0||!ConPtySession.Native.GetExitCodeProcess(pi.Process,out var code))throw new System.ComponentModel.Win32Exception();return unchecked((int)code);
            }finally{if(pi.Process!=IntPtr.Zero){if(ConPtySession.Native.WaitForSingleObject(pi.Process,0)==258)ConPtySession.Native.TerminateProcess(pi.Process,1);ConPtySession.Native.CloseHandle(pi.Process);}if(pi.Thread!=IntPtr.Zero)ConPtySession.Native.CloseHandle(pi.Thread);if(job!=IntPtr.Zero)ConPtySession.Native.CloseHandle(job);foreach(var handle in duplicates)ConPtySession.Native.CloseHandle(handle);}

        }catch(Exception ex){var bytes=Encoding.UTF8.GetBytes("MyTerm SSH jump: "+ex.Message+"\n");WriteFile(GetStdHandle(-12),bytes,(uint)bytes.Length,out _,IntPtr.Zero);return 1;}
        finally{fallbackError?.Dispose();}
    }
}
