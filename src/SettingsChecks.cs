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
            check(defaults.CodexExecution.Minutes==60&&defaults.CodexExecution.Commands==300,"Codex defaults are 60 minutes and 300 commands");
            File.WriteAllText(path,"{\"CodexExecution\":{\"Minutes\":15,\"Commands\":20}}");
            check(SettingsStore.LoadFrom(path).CodexExecution==new CodexExecutionPreferences(),"legacy complete default combination migrates to new limits");
            File.WriteAllText(path,"{\"CodexExecution\":{\"Minutes\":15,\"Commands\":20,\"TimeoutSeconds\":120}}");
            check(SettingsStore.LoadFrom(path).CodexExecution.TimeoutSeconds==120&&SettingsStore.LoadFrom(path).CodexExecution.Commands==20,"legacy custom limits are preserved");
            SettingsStore.SaveTo(new AppSettings{CodexExecution=new(){Minutes=15,Commands=20}},path);
            check(SettingsStore.LoadFrom(path).CodexExecution.Commands==20,"explicit legacy-sized limits remain configurable after migration");
            check(defaults.Theme==AppTheme.Dark&&defaults.Appearance.Preset=="nord"&&!defaults.ShowToolbar,"new profiles default to dark, Nord and hidden toolbar");
            check(defaults.CopyOnSelect&&defaults.MiddleClickPaste&&defaults.ClipboardShortcuts&&!defaults.CtrlShiftShortcuts&&!defaults.WindowsClipboardShortcuts&&defaults.Scrollback==10000,"mintty interaction defaults");
            var value=defaults with{FontSize=18,FontFamily="Consolas",Scrollback=16000,Theme=AppTheme.Dark,TerminalTheme=TerminalTheme.Light,CursorBlink=false,CursorStyle=TerminalCursor.Bar,LocalShell=LocalShell.CommandPrompt,LocalDirectory=dir,CopyOnSelect=false,RightClick=RightClickAction.Paste,WindowsClipboardShortcuts=true};
            SettingsStore.SaveTo(value,path);check(SettingsStore.LoadFrom(path)==value,"all application settings persist");
            var features=value with{Language=InterfaceLanguage.English,Appearance=new(){Preset="solarized",Foreground="#ABCDEF",BrightBold=false},Highlighting=new(){IncludeLocal=true,Rules=[new(){Keywords="literal.*,中文",Color="#123456",WholeWords=false}]},Selection=TerminalSelection.SingleClickWord,AlternateScroll=AlternateScroll.Pages,History=new(){Enabled=true,FileMiB=2,TotalMiB=4,MemoryMiB=32}};
            SettingsStore.SaveTo(features,path);check(SettingsStore.LoadFrom(path)==features,"macOS theme/highlighting/language/history preferences survive structural round-trip");SettingsStore.SaveTo(value,path);
            foreach(var id in TerminalAppearance.PresetIds){var palette=new TerminalAppearance{Preset=id}.Palette(true);check(palette.Values.All(TerminalAppearance.ValidColor),"complete valid terminal theme preset: "+id);}
            check(value.ShellPath.EndsWith("cmd.exe")&&value.ShellArguments.SequenceEqual(new[]{"/d"})&&value.WorkingDirectory==dir,"local shell and directory resolution");
            var localOptions=value with{CygwinRoot=@"C:\optional Cygwin",WslDistribution="Ubuntu Test"};SettingsStore.SaveTo(localOptions,path);check(SettingsStore.LoadFrom(path)==localOptions,"optional Cygwin root and WSL distribution persist without changing the chosen default shell");SettingsStore.SaveTo(value,path);
            var wsl=localOptions with{LocalShell=LocalShell.Wsl};check(wsl.ShellArguments.Take(2).SequenceEqual(new[]{"--distribution","Ubuntu Test"})&&wsl.ShellArguments[^1]==dir,"WSL distribution and working directory remain distinct arguments including spaces");
            check(WslIntegration.ParseDistributions("Ubuntu\r\nDebian\0\r\nUbuntu\r\n").SequenceEqual(new[]{"Ubuntu","Debian"}),"WSL installed-distribution parser handles Unicode output padding and duplicate names");
            bool missingCygwin=false;try{SettingsStore.SaveTo(value with{LocalShell=LocalShell.Cygwin,CygwinRoot=Path.Combine(dir,"missing")},path);}catch(ArgumentException){missingCygwin=true;}check(missingCygwin&&SettingsStore.LoadFrom(path)==value,"missing explicitly configured Cygwin installation cannot silently launch a different shell or overwrite settings");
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
