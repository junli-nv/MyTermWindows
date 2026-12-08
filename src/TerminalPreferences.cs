using System.Text.Json;
using System.Text.RegularExpressions;
namespace MyTerm.Windows;

public enum TerminalSelection { Drag, SingleClickWord, DoubleClickWord }
public enum AlternateScroll { Standard, Fast, Pages }

public sealed record TerminalAppearance
{
    public string Preset{get;init;}="default";
    public string Foreground{get;init;}="";
    public string Background{get;init;}="";
    public string Cursor{get;init;}="";
    public string CursorText{get;init;}="";
    public string Selection{get;init;}="";
    public string SelectionText{get;init;}="";
    public string AnsiColors{get;init;}="";
    public bool BrightBold{get;init;}=true;
    public static string[] PresetIds=>["default","dark","light","solarized","midnight","paper","night-sky","nord","mist","cream"];
    public static string[] PresetNames=>["跟随终端配色","深色","浅色","Solarized","午夜蓝","柔和纸白","夜空","北境","柔雾","暖奶油"];
    public static bool ValidColor(string value)=>Regex.IsMatch(value,@"\A#[0-9a-fA-F]{6}\z");
    public void Validate(){if(!PresetIds.Contains(Preset)||new[]{Foreground,Background,Cursor,CursorText,Selection,SelectionText,AnsiColors}.Any(value=>value==null))throw new ArgumentException("终端配色无效。");foreach(var value in new[]{Foreground,Background,Cursor,CursorText,Selection,SelectionText})if(value.Length>0&&!ValidColor(value))throw new ArgumentException("颜色须为 #RRGGBB，留空使用预设。");if(AnsiColors.Length>0){var values=AnsiColors.Split(',',StringSplitOptions.TrimEntries);if(values.Length!=16||values.Any(value=>!ValidColor(value)))throw new ArgumentException("ANSI 色板必须包含 16 个 #RRGGBB 颜色，以逗号分隔。");}}
    public Dictionary<string,string> Palette(bool dark)
    {
        var result=TerminalPalette.For(Preset=="light"||Preset=="paper"||Preset=="mist"||Preset=="cream"?false:Preset=="default"?dark:true);
        string[]? values=Preset switch{
            "solarized"=>["002B36","839496","B58900","073642"],"midnight"=>["101827","D6E4F0","66E5BF","CDDDE9"],"paper"=>["FAF7F0","343B43","285C85","CDDDE9"],
            "night-sky"=>["1C2030","D5DDF1","87B4EF","384966"],"nord"=>["292F3A","DFE6EF","99C9D4","455569"],"mist"=>["E9EBF0","343F59","345D98","CBD6EB"],"cream"=>["FBF5E8","493E34","8B5B2E","E6D6B7"],_=>null};
        if(values!=null){result["background"]="#"+values[0];result["foreground"]="#"+values[1];result["cursor"]="#"+values[2];result["selectionBackground"]="#"+values[3];}
        var ansi=AnsiColors.Length>0?AnsiColors.Split(',',StringSplitOptions.TrimEntries):PresetAnsi(Preset)?.Select(value=>"#"+value).ToArray();
        if(ansi!=null){string[] keys=["black","red","green","yellow","blue","magenta","cyan","white","brightBlack","brightRed","brightGreen","brightYellow","brightBlue","brightMagenta","brightCyan","brightWhite"];for(int i=0;i<keys.Length;i++)result[keys[i]]=ansi[i];}
        foreach(var pair in new[]{("foreground",Foreground),("background",Background),("cursor",Cursor),("cursorAccent",CursorText),("selectionBackground",Selection),("selectionForeground",SelectionText)})if(pair.Item2.Length>0)result[pair.Item1]=pair.Item2;
        return result;
    }
    private static string[]? PresetAnsi(string preset)=>preset switch{
        "midnight"=>["182334","F27883","86D6A0","F4D58A","82B5F5","CAA4EA","7DD8DC","CFDCE8","62758B","FFA0A8","A9EDBB","FFE4A3","A6CCFF","E0C2FA","A1EBEE","F1F7FC"],
        "paper"=>["343B43","AC3343","35734A","886B17","315EAC","85469C","227980","CBD0D5","626E79","C44555","408354","98781B","426EBB","9957AF","2E8C92","EEECE5"],
        "solarized"=>["073642","DC322F","859900","B58900","268BD2","D33682","2AA198","EEE8D5","002B36","CB4B16","586E75","657B83","839496","6C71C4","93A1A1","FDF6E3"],
        "night-sky"=>["32394F","EE8697","A7CC83","E6C180","89ADF3","C4A0EC","83C9CE","D5DDF1","7A86A4","FFA8B5","C1E5A0","F5D89C","ACC8FF","DEBCFF","A6E3E5","F1F4FC"],
        "nord"=>["3B4453","D5878F","AAC79A","E5C48D","91ACD4","C6A3C4","8DC4CB","D8E0EC","8490A5","EBA4AC","C0DDB1","F5DAA8","AEC6EA","DEC0DC","ACDEE2","F2F5FA"],
        "mist"=>["30384D","A83F59","3D693D","79581F","365D9E","774A94","256974","BAC0CE","626D83","B54361","39703C","805919","315DA8","82509D","216E7B","DADEE8"],
        "cream"=>["493E34","A83E3E","4F6835","805B1E","3C6390","805080","356D6A","C9BEAA","796C5C","B44842","4D7037","87591A","396797","8B528B","317773","EBE1CE"],_=>null};
}

public sealed record HighlightRule
{
    public string Keywords{get;set;}="";
    public string Color{get;set;}="#EF5350";
    public bool Enabled{get;set;}=true;
    public bool WholeWords{get;set;}=true;
    public bool CaseSensitive{get;set;}
}
public sealed record HighlightPreferences
{
    public bool Enabled{get;init;}=true;
    public bool IncludeLocal{get;init;}
    public bool IncludeAlternate{get;init;}
    public bool PreserveAnsi{get;init;}=true;
    public List<HighlightRule> Rules{get;init;}=[new(){Keywords="error, fail, failed, failure, fatal, critical, denied",Color="#EF5350"},new(){Keywords="up, active, ok, success, successful, passed, running",Color="#4CAF50"},new(){Keywords="warn, warning, pending, retry",Color="#FFB74D"}];
    public void Validate(){if(Rules==null||Rules.Count>32)throw new ArgumentException("着色规则最多 32 条。");foreach(var rule in Rules){if(rule==null||rule.Keywords==null||rule.Keywords.Length>1024||rule.Keywords.Any(char.IsControl)||!TerminalAppearance.ValidColor(rule.Color))throw new ArgumentException("关键词或着色颜色无效。");var terms=rule.Keywords.Split([',','，'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);if(terms.Length>32||terms.Any(term=>term.Length>128))throw new ArgumentException("每条规则最多 32 个关键词，每个不超过 128 字符。");}}
    public bool Equals(HighlightPreferences? other)=>other!=null&&Enabled==other.Enabled&&IncludeLocal==other.IncludeLocal&&IncludeAlternate==other.IncludeAlternate&&PreserveAnsi==other.PreserveAnsi&&Rules.SequenceEqual(other.Rules);
    public override int GetHashCode()=>HashCode.Combine(Enabled,IncludeLocal,IncludeAlternate,PreserveAnsi,Rules.Count);
}
