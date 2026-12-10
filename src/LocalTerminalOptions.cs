using System.IO;
namespace MyTerm.Windows;

public sealed record LocalTerminalOptions
{
    public string Executable {get;init;}="";
    public bool UseCustomArguments {get;init;}
    public string Arguments {get;init;}="";
    public string WindowsDirectory {get;init;}="";
    public string LinuxDirectory {get;init;}="";
    internal void Validate()
    {
        foreach(var value in new[]{Executable,Arguments,WindowsDirectory,LinuxDirectory})
            if(value==null||value.Length>8192||value.Any(char.IsControl))throw new ArgumentException("终端路径与参数必须为有效的单行文本。");
        if(Executable.Length>0&&!Path.IsPathFullyQualified(ServerProfile.ExpandPath(Executable)))throw new ArgumentException("终端程序必须使用绝对路径。");
    }
}
public sealed record LocalTerminalProfiles
{
    public LocalTerminalOptions WindowsPowerShell {get;init;}=new();
    public LocalTerminalOptions CommandPrompt {get;init;}=new();
    public LocalTerminalOptions PowerShell7 {get;init;}=new();
    public LocalTerminalOptions Cygwin {get;init;}=new();
    public LocalTerminalOptions Wsl {get;init;}=new();
    public LocalTerminalOptions For(LocalShell shell)=>shell switch{LocalShell.CommandPrompt=>CommandPrompt,LocalShell.PowerShell7=>PowerShell7,LocalShell.Cygwin=>Cygwin,LocalShell.Wsl=>Wsl,_=>WindowsPowerShell};
    internal void Validate(){foreach(var options in new[]{WindowsPowerShell,CommandPrompt,PowerShell7,Cygwin,Wsl}){if(options==null)throw new ArgumentException("终端配置无效。");options.Validate();}}
}
