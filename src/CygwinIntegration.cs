using System.IO;
using Microsoft.Win32;
namespace MyTerm.Windows;

internal static class CygwinIntegration
{
    public static string ResolveRoot(string configured="")
    {
        bool Installed(string root)=>File.Exists(Path.Combine(root,"bin","bash.exe"))&&File.Exists(Path.Combine(root,"bin","cygwin1.dll"));
        if(configured.Length>0){var root=Path.GetFullPath(ServerProfile.ExpandPath(configured));return Installed(root)?root:"";}
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32}){
            try{using var registry=RegistryKey.OpenBaseKey(hive,view);using var key=registry.OpenSubKey(@"SOFTWARE\Cygwin\setup");if(key?.GetValue("rootdir") is string root&&Installed(root))return root;}catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
        }
        foreach(var root in new[]{@"C:\cygwin64",@"C:\cygwin"})if(Installed(root))return root;
        return "";
    }
    public static string Executable(string root){var resolved=ResolveRoot(root);return resolved.Length>0?Path.Combine(resolved,"bin","bash.exe"):"";}
    public static Dictionary<string,string> EnvironmentFor(AppSettings settings)
    {
        var options=settings.OptionsFor(LocalShell.Cygwin);var executable=options.Executable.Length>0?ServerProfile.ExpandPath(options.Executable):Executable(settings.CygwinRoot);var root=options.Executable.Length>0?Path.GetDirectoryName(Path.GetDirectoryName(executable))??"":ResolveRoot(settings.CygwinRoot);if(root.Length==0||!File.Exists(Path.Combine(Path.GetDirectoryName(executable)??"","cygwin1.dll")))throw new IOException("未找到 Cygwin；请在设置中指定安装目录（包含 bin/bash.exe 和 bin/cygwin1.dll）。");
        var environment=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"PATH",Path.Combine(root,"bin")+";"+Environment.GetEnvironmentVariable("PATH")},{"TERM","xterm-256color"}};
        if(options.WindowsDirectory.Length>0)environment["CHERE_INVOKING"]="1";
        return environment;
    }
}
