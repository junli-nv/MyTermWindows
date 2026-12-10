using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private async Task CheckWslInteractions()
    {
        string report=Path.Combine(AppContext.BaseDirectory,"wsl-ui-result.txt");
        File.WriteAllText(report,"Visible WSL menu/keyboard/ConPTY/native-terminal acceptance; isolated application settings\n");
        var original=SettingsStore.Current;
        string directory=Path.Combine(Path.GetTempPath(),"MyTerm WSL space "+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        void Verify(bool ok,string text){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+text+"\n");if(!ok)throw new Exception(text);}
        async Task Wait(Func<bool> condition,string text){for(int n=0;n<600&&!condition();n++)await Task.Delay(50);Verify(condition(),text);}
        async Task Command(string command,string marker,TerminalPane? target=null){
            await Wait(()=>target?.Running==true||target==null&&Current?.Pane.Running==true,"WSL terminal process runs");
            var pane=target??Current!.Pane;
            await Wait(()=>pane.NativeHandleForCheck!=IntPtr.Zero&&NativeTerminalInput.HasFocus(pane.NativeHandleForCheck),"WSL terminal acquires actual native focus");
            int middle=marker.Length/2;await DesktopInput.Text("unset HISTFILE; "+command+" && printf '\\n%s%s\\n' '"+marker[..middle]+"' '"+marker[middle..]+"'");
            await DesktopInput.Keys(0x0D);
            bool observed=false;
            for(int n=0;n<600&&!observed;n++){
                observed=(await pane.ReadScreen()).Split('\n').Any(row=>row.Trim()==marker);
                if(!observed)await Task.Delay(50);
            }
            Verify(observed,"real typed shell command reaches rendered native output: "+marker);
        }
        async Task CloseCurrent(){
            var tab=(TabItem)tabs.SelectedItem;
            var pane=Current!.Pane;
            await DesktopInput.Click(((StackPanel)tab.Header).Children.OfType<Button>().Single());
            await Wait(()=>!tabs.Items.Contains(tab)&&!pane.Running,"real close ends only the WSL terminal client");
        }
        try{
            Verify(Environment.GetCommandLineArgs().Contains("--smoke-test")&&Environment.GetCommandLineArgs().Contains("--interactive-ui"),"WSL acceptance requires the isolated visible desktop mode");
            var distributions=await WslIntegration.Distributions();
            Verify(distributions.Length>0,"installed WSL distribution is detected");
            foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
                string state=theme+"/"+language;
                SettingsStore.Save(original with{Theme=theme,Language=language,ConfirmClose=false,CloseOnExit=false,LocalTerminals=null,LocalShell=LocalShell.CommandPrompt,LocalDirectory="",WslDistribution=""});
                await DesktopInput.Activate(this);
                using var keyboardLayout=DesktopInput.EnglishKeyboard();
                await DesktopInput.Menu(mainMenu,1,newWslMenu);
                await Command("test \"$PWD\" = \"$HOME\"","WSL_DEFAULT_HOME_OK");
                await CloseCurrent();
                SettingsStore.Save(SettingsStore.Current with{WslDistribution=distributions[0],LocalDirectory=directory});
                await DesktopInput.Menu(mainMenu,1,newWslMenu);
                string linuxPathCommand="test \"$PWD\" = \"$(wslpath -u '"+directory.Replace("'","'\\''")+"')\"";
                await Command(linuxPathCommand,"WSL_EXPLICIT_DIRECTORY_OK");
                await CloseCurrent();
                SettingsStore.Save(SettingsStore.Current with{LocalShell=LocalShell.Wsl,LocalDirectory=""});
                await DesktopInput.Keys(0x11,0x54);
                await Command("test \"$(uname -s)\" = Linux && test \"$PWD\" = \"$HOME\"","WSL_DEFAULT_SHELL_OK");
                await CloseCurrent();
                await CheckWslCustomSettings(distributions[0],directory,Command,Wait,Verify);
                Verify(true,"WSL actual menu/default-shell/directory walkthrough complete "+state);
            }
            Verify(true,"WSL visible native acceptance complete");
            Application.Current.Shutdown(0);
        }catch(Exception error){File.AppendAllText(report,"FAIL "+error+"\n");Application.Current.Shutdown(1);}
        finally{SettingsStore.Save(original);Directory.Delete(directory);}
    }

    private async Task CheckWslCustomSettings(string distribution,string directory,Func<string,string,TerminalPane?,Task> command,Func<Func<bool>,string,Task> wait,Action<bool,string> verify)
    {
        await DesktopInput.Menu(mainMenu,0,settingsButton);await wait(()=>OwnedWindows.OfType<SettingsWindow>().Any(w=>w.IsVisible),"WSL settings opens through the actual menu");var window=OwnedWindows.OfType<SettingsWindow>().Single(w=>w.IsVisible);await DesktopInput.Activate(window);var categories=(ListBox)window.FindName("settingsCategories");await DesktopInput.Click((FrameworkElement)categories.ItemContainerGenerator.ContainerFromIndex(3));
        var tab=(TabItem)window.FindName("wslProfile");await DesktopInput.Reveal(window,tab,"settingsPage_5");await DesktopInput.Click(tab);
        async Task Fill(string name,string value){var field=(TextBox)window.FindName(name);await DesktopInput.Reveal(window,field,"settingsPage_5");await DesktopInput.Click(field);await DesktopInput.Keys(0x11,0x41);await DesktopInput.Text(value);await wait(()=>field.Text==value,"WSL profile receives actual text input: "+name);}
        var packaged=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WSL","wsl.exe");string executable=File.Exists(packaged)?packaged:WslIntegration.Executable;
        await Fill("wslExecutable",executable);await Fill("wslDistribution","missing-distribution-must-not-be-appended");await Fill("wslLinuxDirectory","/missing-directory-must-not-be-appended");await Fill("wslWindowsDirectory",directory);
        var custom=(CheckBox)window.FindName("wslCustomArguments");await DesktopInput.Reveal(window,custom,"settingsPage_5");if(custom.IsChecked!=true)await DesktopInput.Click(custom);
        string arguments=WslIntegration.ArgumentText(["--distribution",distribution,"--cd","/tmp"]);await Fill("wslArguments",arguments);verify(!((TextBox)window.FindName("wslDistribution")).IsEnabled&&!((TextBox)window.FindName("wslLinuxDirectory")).IsEnabled,"custom mode visibly disables generated WSL options");verify(((TextBox)window.FindName("wslCommandPreview")).Text==WindowsCommandLine.Quote(executable)+" "+arguments,"visible WSL command preview preserves the executable and exact raw arguments");
        var test=(Button)window.FindName("wslTestTerminal");await DesktopInput.Reveal(window,test,"settingsPage_5");await DesktopInput.Click(test);await wait(()=>window.OwnedWindows.OfType<LocalTerminalTestWindow>().Any(w=>w.IsVisible),"unsaved custom WSL profile starts the actual native test window");var terminal=window.OwnedWindows.OfType<LocalTerminalTestWindow>().Single(w=>w.IsVisible);await command("test \"$PWD\" = /tmp","WSL_UNSAVED_CUSTOM_TEST_OK",terminal.Pane);
        await DesktopInput.Keys(0x11,0x44);await wait(()=>terminal.Pane.Stopped&&terminal.IsVisible,"first Ctrl+D preserves the ended WSL test window");await DesktopInput.Keys(0x11,0x44);await wait(()=>!terminal.IsVisible,"second Ctrl+D closes only the WSL test window");
        await DesktopInput.Activate(window);await DesktopInput.Click((Button)window.FindName("saveSettings"));await wait(()=>!window.IsVisible,"custom WSL settings save through the real footer button");
        await DesktopInput.Menu(mainMenu,1,newWslMenu);await command("test \"$PWD\" = /tmp","WSL_SAVED_CUSTOM_LAUNCH_OK",null);var session=(TabItem)tabs.SelectedItem;var ended=Current!.Pane;await DesktopInput.Keys(0x11,0x44);await wait(()=>ended.Stopped&&tabs.Items.Contains(session),"first Ctrl+D retains the custom WSL tab");await DesktopInput.Focus(reconnectButton);await DesktopInput.Keys(0x52);await wait(()=>Current?.Pane!=ended&&Current?.Pane.Running==true,"R reopens the selected WSL session from button focus");await command("test \"$PWD\" = /tmp","WSL_CUSTOM_REOPEN_OK",null);var reopened=Current!.Pane;await DesktopInput.Keys(0x11,0x44);await wait(()=>reopened.Stopped,"reopened WSL receives its first Ctrl+D");await DesktopInput.Keys(0x11,0x44);await wait(()=>!tabs.Items.Contains(session),"second Ctrl+D closes the ended WSL tab");
    }
}
