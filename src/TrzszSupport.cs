using System.IO;
namespace MyTerm.Windows;

internal static class TrzszSupport
{
    public static string Executable=>Path.Combine(AppContext.BaseDirectory,"Transfer","trzsz.exe");
    public static (string Executable,string[] Arguments) Wrap(string executable,string[] arguments)
    {
        if(!File.Exists(Executable))throw new FileNotFoundException("缺少 trzsz 传输组件，请完整解压安装包。",Executable);
        return(Executable,new[]{"--dragfile",executable}.Concat(arguments).ToArray());
    }
}
