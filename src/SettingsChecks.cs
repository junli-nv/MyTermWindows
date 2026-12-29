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
            check(!defaults.PreferLocalDragSelection,"preferred local drag is off for new and legacy settings");
            SettingsStore.SaveTo(defaults with{PreferLocalDragSelection=true},path);check(SettingsStore.LoadFrom(path).PreferLocalDragSelection,"preferred local drag persists without changing other selection preferences");File.Delete(path);
            var cygwinRoot=CygwinIntegration.ResolveRoot();if(cygwinRoot.Length>0)check(CygwinIntegration.EnvironmentFor(new AppSettings{CygwinRoot=cygwinRoot}).GetValueOrDefault("PATH","").StartsWith(Path.Combine(cygwinRoot,"bin"),StringComparison.OrdinalIgnoreCase),"Cygwin environment resolution is independent of the globally selected default shell");
            check(!defaults.CloseOnExit,"new profiles retain exited terminal output until a separate close action");
            File.WriteAllText(path,"{\"CloseOnExit\":false}");check(!SettingsStore.LoadFrom(path).CloseOnExit,"explicit keep-exited-output preference is preserved");File.Delete(path);
            check(defaults.CodexExecution.Minutes==60&&defaults.CodexExecution.Commands==300,"Codex defaults are 60 minutes and 300 commands");
            check(defaults.CodexExecution.CommandBytes==16384&&defaults.CodexExecution.OutputMiB==4&&defaults.CodexExecution.ReminderSeconds==60&&defaults.CodexExecution.TimeoutSeconds==600&&defaults.CodexExecution.TransferTimeoutSeconds==60,"new Codex limits separate reminder, command and transfer deadlines");
            foreach(var invalid in new[]{new CodexExecutionPreferences{SoftTimeoutSeconds=0},new(){SoftTimeoutSeconds=600},new(){TransferTimeoutSeconds=0},new(){TransferTimeoutSeconds=3601},new(){TimeoutSeconds=1,SoftTimeoutSeconds=2}}){bool rejected=false;try{invalid.Validate();}catch(ArgumentException){rejected=true;}check(rejected,"invalid reminder or independent transfer limit is rejected");}new CodexExecutionPreferences{TimeoutSeconds=1,SoftTimeoutSeconds=1}.Validate();
            foreach(int cap in new[]{1,60,3600}){File.WriteAllText(path,"{\"CodexExecution\":{\"TimeoutSeconds\":"+cap+",\"Commands\":51,\"Minutes\":25,\"CommandBytes\":4096,\"OutputMiB\":1}}");var migrated=SettingsStore.LoadFrom(path).CodexExecution;check(migrated.TimeoutSeconds==cap&&migrated.TransferTimeoutSeconds==cap&&migrated.Commands==51&&migrated.CommandBytes==4096&&migrated.OutputMiB==1,"legacy custom command and transfer limits survive migration "+cap);}
            File.WriteAllText(path,"{\"CodexExecution\":{\"Minutes\":15,\"Commands\":20}}");
            check(SettingsStore.LoadFrom(path).CodexExecution==new CodexExecutionPreferences(),"legacy complete default combination migrates to new limits");
            File.WriteAllText(path,"{\"CodexExecution\":{\"Minutes\":15,\"Commands\":20,\"TimeoutSeconds\":120}}");
            check(SettingsStore.LoadFrom(path).CodexExecution.TimeoutSeconds==120&&SettingsStore.LoadFrom(path).CodexExecution.Commands==20,"legacy custom limits are preserved");
            SettingsStore.SaveTo(new AppSettings{CodexExecution=new(){Minutes=15,Commands=20}},path);
            check(SettingsStore.LoadFrom(path).CodexExecution.Commands==20,"explicit legacy-sized limits remain configurable after migration");
            var savedBeforeOversize=File.ReadAllBytes(path);var oversized=defaults with{CodexAgents=new(){Preferred="oversized0",Profiles=Enumerable.Range(0,4).Select(n=>new CodexAgent{Id="oversized"+n,Name="Synthetic oversized profile "+n,Note=new string('界',8000)}).ToArray()}};bool oversizedDenied=false;try{SettingsStore.SaveTo(oversized,path);}catch(InvalidDataException){oversizedDenied=true;}check(oversizedDenied&&File.ReadAllBytes(path).SequenceEqual(savedBeforeOversize)&&SettingsStore.LoadFrom(path).CodexExecution.Commands==20,"oversized Agent configuration is rejected before replacing the last loadable settings file");
            var transient=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);var release=Task.Run(()=>{Thread.Sleep(80);transient.Dispose();});SettingsStore.SaveTo(defaults with{FontSize=19},path);release.GetAwaiter().GetResult();check(SettingsStore.LoadFrom(path).FontSize==19,"atomic settings save survives a real temporary Windows sharing conflict");
            var retained=File.ReadAllBytes(path);using(var held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){bool denied=false;try{SettingsStore.SaveTo(defaults with{FontSize=20},path);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){denied=true;}check(denied&&File.ReadAllBytes(path).SequenceEqual(retained),"persistent Windows sharing denial is reported and preserves the original configuration");}check(!Directory.EnumerateFiles(dir,"*.tmp").Any(),"failed atomic save leaves no temporary configuration file");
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
            var independent=value with{LocalTerminals=new(){WindowsPowerShell=new(){WindowsDirectory=dir},CommandPrompt=new(){WindowsDirectory=dir,UseCustomArguments=true,Arguments="/d /q"},Cygwin=new(){WindowsDirectory=""},Wsl=new(){WindowsDirectory=dir,LinuxDirectory="/tmp/space folder"}}};
            SettingsStore.SaveTo(independent,path);check(SettingsStore.LoadFrom(path)==independent,"per-terminal paths and raw arguments round-trip independently");
            check((independent with{LocalShell=LocalShell.Wsl}).ShellArguments[^1]=="/tmp/space folder"&&(independent with{LocalShell=LocalShell.Cygwin}).WorkingDirectory==Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"WSL Linux directory and Cygwin Windows directory do not inherit another terminal's path");
            var customWsl=independent with{LocalShell=LocalShell.Wsl,LocalTerminals=independent.LocalTerminals! with{Wsl=new(){Executable=defaults.ShellPath,UseCustomArguments=true,Arguments="--distribution \"Ubuntu Test\" --cd /tmp",LinuxDirectory="/ignored-generated-directory"}}};
            check(customWsl.ShellArguments.Length==0&&customWsl.RawShellArguments=="--distribution \"Ubuntu Test\" --cd /tmp"&&!customWsl.ShellCommandPreview.Contains("ignored-generated"),"custom WSL arguments replace generated options exactly without duplicate distribution or directory flags");
            SettingsStore.SaveTo(customWsl,path);check(SettingsStore.LoadFrom(path)==customWsl,"custom WSL executable and exact argument text persist");
            SettingsStore.SaveTo(value,path);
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
