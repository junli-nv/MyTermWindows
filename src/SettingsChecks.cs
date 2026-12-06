using System.IO;
namespace MyTerm.Windows;
internal static class SettingsChecks
{
    public static void Run(Action<bool,string> check)
    {
        var dir=Path.Combine(Path.GetTempPath(),"MyTermSettings-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);var path=Path.Combine(dir,"settings.json");
        try{
            var defaults=SettingsStore.LoadFrom(path);
            check(defaults.CopyOnSelect&&defaults.MiddleClickPaste&&defaults.ClipboardShortcuts&&!defaults.CtrlShiftShortcuts&&!defaults.WindowsClipboardShortcuts&&defaults.Scrollback==10000,"mintty interaction defaults");
            var value=defaults with{FontSize=18,FontFamily="Consolas",Scrollback=16000,Theme=AppTheme.Dark,TerminalTheme=TerminalTheme.Light,CursorBlink=false,CursorStyle=TerminalCursor.Bar,LocalShell=LocalShell.CommandPrompt,LocalDirectory=dir,CopyOnSelect=false,RightClick=RightClickAction.Paste,WindowsClipboardShortcuts=true};
            SettingsStore.SaveTo(value,path);check(SettingsStore.LoadFrom(path)==value,"all application settings persist");
            check(value.ShellPath.EndsWith("cmd.exe")&&value.ShellArguments.SequenceEqual(new[]{"/d"})&&value.WorkingDirectory==dir,"local shell and directory resolution");
            var original=File.ReadAllText(path);
            foreach(var invalid in new[]{value with{FontSize=0},value with{Scrollback=499},value with{Theme=(AppTheme)99},value with{FontFamily="bad\nfont"},value with{LocalDirectory=Path.Combine(dir,"missing")}}){
                bool rejected=false;try{SettingsStore.SaveTo(invalid,path);}catch(ArgumentException){rejected=true;}
                check(rejected&&File.ReadAllText(path)==original,"invalid settings preserve saved file");
            }
            File.WriteAllText(path,"{broken");bool failed=false;try{SettingsStore.LoadFrom(path);}catch(System.Text.Json.JsonException){failed=true;}
            check(failed&&File.ReadAllText(path)=="{broken","corrupt settings are detected and preserved");
            check(!value.TerminalIsDark(true)&&(value with{TerminalTheme=TerminalTheme.FollowApplication}).TerminalIsDark(true),"independent terminal palette");
        }finally{Directory.Delete(dir,true);}
    }
}
