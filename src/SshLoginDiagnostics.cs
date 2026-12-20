using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Threading;
namespace MyTerm.Windows;

// Only OpenSSH's private -E stream determines login recovery. Never inspect
// remote stdout, banners or terminal history to make an authentication decision.
internal sealed class SshLoginDiagnostics : IDisposable
{
    private readonly string directory;
    private readonly DispatcherTimer timer;
    private readonly Decoder decoder=Encoding.UTF8.GetDecoder();
    private long position;
    private string tail="";
    public event Action<string>? Output;
    public string Path{get;}
    public SshLoginDiagnostics(){
        var parent=System.IO.Path.Combine(ProfileStore.DirectoryPath,"Connections");Directory.CreateDirectory(parent);if((File.GetAttributes(parent)&FileAttributes.ReparsePoint)!=0)throw new IOException("连接临时目录不能是符号链接。");
        directory=System.IO.Path.Combine(parent,"login-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);var security=new DirectorySecurity();var sid=WindowsIdentity.GetCurrent().User!;security.SetOwner(sid);security.SetAccessRuleProtection(true,false);
        foreach(var identity in new[]{sid,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null)})security.AddAccessRule(new FileSystemAccessRule(identity,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));new DirectoryInfo(directory).SetAccessControl(security);
        Path=System.IO.Path.Combine(directory,"client-log");
        timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(100)};timer.Tick+=(_,_)=>Drain();timer.Start();
    }
    public void Pause(){if(timer.Dispatcher.CheckAccess())timer.Stop();else timer.Dispatcher.BeginInvoke(()=>timer.Stop());}
    public void Drain(){
        try{if(!File.Exists(Path))return;using var stream=new FileStream(Path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);if(stream.Length<=position)return;stream.Position=position;var bytes=new byte[65536];int count=stream.Read(bytes);if(count==0)return;position+=count;var chars=new char[Encoding.UTF8.GetMaxCharCount(count)];int length=decoder.GetChars(bytes,0,count,chars,0);string text=new(chars,0,length);tail+=text;if(tail.Length>8192)tail=tail[^8192..];Output?.Invoke(text.Replace("\r\n","\n").Replace("\n","\r\n"));}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    public bool ExhaustedKeys(){Drain();return tail.Split('\n').Any(line=>Regex.IsMatch(line.TrimEnd('\r'),@"^Received disconnect from .+:2: Too many authentication failures$"));}
    public void Dispose(){Pause();Drain();Output=null;tail="";try{File.Delete(Path);Directory.Delete(directory);}catch(IOException){}catch(UnauthorizedAccessException){}}
}
