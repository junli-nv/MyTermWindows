using System.IO;
namespace MyTerm.Windows;

internal static class TrzszSupport
{
    public static string Executable=>Path.Combine(AppContext.BaseDirectory,"Transfer","MyTerm.Trzsz.exe");
}
