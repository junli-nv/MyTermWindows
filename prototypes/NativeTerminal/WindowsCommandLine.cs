// Keep the prototype's process launch quoting identical to src/Profiles.cs.
namespace MyTerm.Windows;
internal static class WindowsCommandLine
{
    public static string Quote(string value)
    {
        var result=new System.Text.StringBuilder("\"");int slashes=0;
        foreach(char c in value){if(c=='\\'){slashes++;continue;}if(c=='"'){result.Append('\\',slashes*2+1).Append(c);slashes=0;continue;}result.Append('\\',slashes).Append(c);slashes=0;}
        return result.Append('\\',slashes*2).Append('"').ToString();
    }
    public static string Build(string executable,IEnumerable<string> args)=>string.Join(" ",new[]{executable}.Concat(args).Select(Quote));
}
