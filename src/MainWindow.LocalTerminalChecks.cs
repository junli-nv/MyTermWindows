using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private async Task CheckLocalTerminalSettings(Action<bool,string> check)
    {
        string report=Path.Combine(AppContext.BaseDirectory,"local-terminal-settings-result.txt");File.WriteAllText(report,"Real settings profile tabs, keyboard editing, unsaved test launch, save/reopen/cancel\n");
        var original=SettingsStore.Current;string directory=Path.Combine(Path.GetTempPath(),"MyTerm profile settings "+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);string psDir=Path.Combine(directory,"PowerShell"),cmdDir=Path.Combine(directory,"CMD");Directory.CreateDirectory(psDir);Directory.CreateDirectory(cmdDir);
        void Verify(bool ok,string text){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+text+"\n");check(ok,text);}
        async Task Wait(Func<bool> condition,string text){for(int n=0;n<160&&!condition();n++)await Task.Delay(50);Verify(condition(),text);}
        async Task<SettingsWindow> Open(){await DesktopInput.Activate(this);await DesktopInput.Menu(mainMenu,0,settingsButton);await Wait(()=>OwnedWindows.OfType<SettingsWindow>().Any(w=>w.IsVisible),"settings opens from actual menu");var window=OwnedWindows.OfType<SettingsWindow>().Single(w=>w.IsVisible);await DesktopInput.Activate(window);var categories=(ListBox)window.FindName("settingsCategories");await DesktopInput.Click((FrameworkElement)categories.ItemContainerGenerator.ContainerFromIndex(3));return window;}
        async Task Pick(SettingsWindow window,string name){var tab=(TabItem)window.FindName(name+"Profile");await DesktopInput.Reveal(window,tab,"settingsPage_5");await DesktopInput.Click(tab);Verify(tab.IsSelected,"actual terminal profile tab selected: "+name);}
        async Task Fill(SettingsWindow window,string name,string text){var field=(TextBox)window.FindName(name);await DesktopInput.Reveal(window,field,"settingsPage_5");await DesktopInput.Click(field);await DesktopInput.Keys(0x11,0x41);await DesktopInput.Text(text);await Wait(()=>field.Text==text,"real profile text input: "+name);}
        async Task Custom(SettingsWindow window,string prefix){var box=(CheckBox)window.FindName(prefix+"CustomArguments");await DesktopInput.Reveal(window,box,"settingsPage_5");if(box.IsChecked!=true)await DesktopInput.Click(box);Verify(box.IsChecked==true,"custom arguments enabled from actual checkbox: "+prefix);}
        try{
            foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
                string state=theme+"/"+language;SettingsStore.Save(original with{Theme=theme,Language=language,LocalShell=LocalShell.CommandPrompt,LocalDirectory="",LocalTerminals=null,ConfirmClose=false,CloseOnExit=false});
                var window=await Open();await Pick(window,"windowsPowerShell");await Fill(window,"localDirectory",psDir);await Custom(window,"windowsPowerShell");await Fill(window,"windowsPowerShellArguments","-NoLogo -NoProfile");
                await Pick(window,"commandPrompt");await Fill(window,"commandPromptWindowsDirectory",cmdDir);await Custom(window,"commandPrompt");await Fill(window,"commandPromptArguments","/d /q");
                await Pick(window,"cygwin");Verify(((TextBox)window.FindName("cygwinWindowsDirectory")).Text=="","Cygwin directory remains independent");
                await Pick(window,"wsl");await Fill(window,"wslLinuxDirectory","/tmp");await Custom(window,"wsl");await Fill(window,"wslArguments","--cd /tmp");
                Verify(!((TextBox)window.FindName("wslDistribution")).IsEnabled&&!((TextBox)window.FindName("wslLinuxDirectory")).IsEnabled,"custom WSL arguments disable automatic distribution and Linux directory controls");
                Verify(((TextBox)window.FindName("wslCommandPreview")).Text.EndsWith(" --cd /tmp"),"WSL actual command preview uses the exact custom argument text");
                Verify(((ComboBox)window.FindName("localShell")).SelectedIndex==(int)LocalShell.CommandPrompt,"editing profile tabs does not change the default terminal");
                await Pick(window,"windowsPowerShell");var test=(Button)window.FindName("windowsPowerShellTestTerminal");await DesktopInput.Reveal(window,test,"settingsPage_5");await DesktopInput.Click(test);
                await Wait(()=>window.OwnedWindows.OfType<LocalTerminalTestWindow>().Any(w=>w.IsVisible),"unsaved profile opens an actual native terminal test window");var terminal=window.OwnedWindows.OfType<LocalTerminalTestWindow>().Single(w=>w.IsVisible);await Wait(()=>terminal.Pane.Running&&NativeTerminalInput.HasFocus(terminal.Pane.NativeHandleForCheck),"test window focuses the live native terminal");
                bool prompt=false;for(int n=0;n<200&&!prompt;n++){prompt=System.Text.RegularExpressions.Regex.IsMatch(await terminal.Pane.ReadScreen(),@"(?m)^PS .*>");if(!prompt)await Task.Delay(50);}Verify(prompt,"native test window renders a ready PowerShell prompt");
                var inputTrace=new System.Text.StringBuilder();terminal.Pane.ObservedInputForCheck+=text=>inputTrace.AppendLine(System.Text.Json.JsonSerializer.Serialize(text));
                await DesktopInput.KeyboardText("Write-Output ('PROFILE_EDITOR_'+'TEST_OK')");await DesktopInput.Keys(0x0D);bool output=false;for(int n=0;n<160&&!output;n++){output=(await terminal.Pane.ReadScreen()).Split('\n').Any(row=>row.Trim()=="PROFILE_EDITOR_TEST_OK");if(!output)await Task.Delay(50);}if(!output)File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"local-terminal-test-failure.txt"),(await terminal.Pane.ReadScreen())+"\n"+terminal.Pane.DiagnosticState+"\nactive="+terminal.IsActive+" foreground="+DesktopInput.ForegroundIs(terminal)+"\nINPUT\n"+inputTrace);Verify(output,"unsaved custom PowerShell profile executes actual physical-key command input");await DesktopInput.Keys(0x12,0x73);await Wait(()=>!terminal.IsVisible,"test terminal closes through actual Alt+F4");
                await DesktopInput.Activate(window);await DesktopInput.Click((Button)window.FindName("saveSettings"));await Wait(()=>!window.IsVisible,"profile Save closes settings");var saved=SettingsStore.LoadFrom(SettingsStore.FilePath);Verify(saved.OptionsFor(LocalShell.WindowsPowerShell).WindowsDirectory==psDir&&saved.OptionsFor(LocalShell.CommandPrompt).WindowsDirectory==cmdDir&&saved.OptionsFor(LocalShell.Wsl).Arguments=="--cd /tmp","independent profile values persist after real Save");
                window=await Open();await Pick(window,"wsl");Verify(((TextBox)window.FindName("wslArguments")).Text=="--cd /tmp","saved custom arguments reappear after reopening");await Fill(window,"wslArguments","--cd /");await DesktopInput.Click((Button)window.FindName("cancelSettings"));await Wait(()=>!window.IsVisible,"Cancel closes edited settings");Verify(SettingsStore.LoadFrom(SettingsStore.FilePath).OptionsFor(LocalShell.Wsl).Arguments=="--cd /tmp","Cancel preserves the saved profile arguments");
                Verify(true,"local terminal settings walkthrough complete "+state);
            }
        }finally{foreach(var window in OwnedWindows.OfType<Window>().ToArray()){foreach(var child in window.OwnedWindows.OfType<Window>().ToArray())child.Close();window.Close();}SettingsStore.Save(original);Directory.Delete(cmdDir);Directory.Delete(psDir);Directory.Delete(directory);}
    }
}
