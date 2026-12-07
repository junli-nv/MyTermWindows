namespace MyTerm.Windows;

internal static class TerminalEnvironment
{
    public static Dictionary<string,string> Interactive(IReadOnlyDictionary<string,string>? overrides=null)
    {
        var values=Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>().ToDictionary(entry=>(string)entry.Key,entry=>(string)entry.Value!,StringComparer.OrdinalIgnoreCase);
        // Agent/CI launchers may mark their redirected output as dumb/no-color.
        // Those flags do not describe this real ConPTY + native terminal session.
        values.Remove("NO_COLOR");
        if(overrides!=null)foreach(var pair in overrides)values[pair.Key]=pair.Value;
        values["TERM"]="xterm-256color";values["COLORTERM"]="truecolor";values["TERM_PROGRAM"]="MyTerm";
        values["TERM_PROGRAM_VERSION"]=typeof(TerminalEnvironment).Assembly.GetName().Version!.ToString(3);
        return values;
    }
}
