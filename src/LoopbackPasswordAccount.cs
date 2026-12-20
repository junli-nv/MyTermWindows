using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
namespace MyTerm.Windows;

// Owned, disposable local account for Windows OpenSSH password acceptance.
// Credentials exist only in memory and the Windows account database.
internal sealed class LoopbackPasswordAccount : IDisposable
{
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct UserInfo{[MarshalAs(UnmanagedType.LPWStr)]public string Name;[MarshalAs(UnmanagedType.LPWStr)]public string Password;public uint Age,Privilege;public IntPtr Home,Comment;public uint Flags;public IntPtr Script;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct PasswordInfo{[MarshalAs(UnmanagedType.LPWStr)]public string Password;}
    [DllImport("Netapi32.dll",CharSet=CharSet.Unicode)]private static extern uint NetUserAdd(string? server,uint level,ref UserInfo value,out uint error);
    [DllImport("Netapi32.dll",CharSet=CharSet.Unicode)]private static extern uint NetUserSetInfo(string? server,string name,uint level,ref PasswordInfo value,out uint error);
    [DllImport("Netapi32.dll",CharSet=CharSet.Unicode)]private static extern uint NetUserDel(string? server,string name);
    [DllImport("userenv.dll",EntryPoint="DeleteProfileW",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool DeleteProfile(string sid,string? path,string? computer);
    public string Name{get;}="MyTermT_"+Guid.NewGuid().ToString("N")[..10];
    public string Password{get;private set;}=Generate();
    private readonly string sid;
    private bool disposed;
    private static string Generate()=>Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))+"aA1!";
    public LoopbackPasswordAccount(){var value=new UserInfo{Name=Name,Password=Password,Privilege=1,Flags=0x10001};uint status=NetUserAdd(null,1,ref value,out _);if(status!=0)throw new Win32Exception((int)status,"Cannot create owned loopback account");try{sid=((SecurityIdentifier)new NTAccount(Environment.MachineName,Name).Translate(typeof(SecurityIdentifier))).Value;}catch{NetUserDel(null,Name);throw;}}
    public void Rotate(){var next=Generate();var value=new PasswordInfo{Password=next};uint status=NetUserSetInfo(null,Name,1003,ref value,out _);if(status!=0)throw new Win32Exception((int)status,"Cannot rotate owned loopback account");Password=next;}
    public void Dispose(){if(disposed)return;disposed=true;uint status=NetUserDel(null,Name);Password="";if(status!=0)throw new Win32Exception((int)status,"Cannot remove owned loopback account");if(!DeleteProfile(sid,null,null)){int error=Marshal.GetLastWin32Error();if(error is not (2 or 3)){using var resource=typeof(LoopbackPasswordAccount).Assembly.GetManifestResourceStream("MyTerm.Windows.LoopbackProfileCleanup.ps1")??throw new InvalidOperationException("Missing owned-profile cleanup resource");using var reader=new System.IO.StreamReader(resource);string script="& { "+reader.ReadToEnd()+" } -OwnedSid '"+sid+"' -OwnedName '"+Name+"'";using var cleanup=new WindowsSystemFixtureTask(System.IO.Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe"),["-NoLogo","-NoProfile","-NonInteractive","-Command",script],"PT1M");cleanup.Wait(30000);}}}
}
