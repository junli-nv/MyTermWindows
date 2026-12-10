using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private async Task CheckSessionExitInteractions(Action<bool,string> check)
    {
        string report=Path.Combine(AppContext.BaseDirectory,"session-exit-result.txt");File.WriteAllText(report,"Actual local Bash EOF, retained output, R restart and second Ctrl+D close; isolated HOME, no user startup/logout scripts\n");var original=SettingsStore.Current;string cygwin=CygwinIntegration.ResolveRoot();string home=Path.Combine(Path.GetTempPath(),"MyTerm EOF home "+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(home);string posixHome="/cygdrive/"+char.ToLowerInvariant(home[0])+home[2..].Replace('\\','/');string script="export HOME='"+posixHome.Replace("'","'\\''")+"'; export HISTFILE=/dev/null; exec /bin/bash --noprofile --norc -i";var profiles=new LocalTerminalProfiles{Cygwin=new(){UseCustomArguments=true,Arguments="--noprofile --norc -c "+WindowsCommandLine.Quote(script)}};
        void Verify(bool ok,string text){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+text+"\n");check(ok,text);}
        async Task Wait(Func<bool> condition,string text){for(int n=0;n<200&&!condition();n++)await Task.Delay(50);Verify(condition(),text);}
        async Task Output(TerminalPane pane,string marker){bool seen=false;for(int n=0;n<200&&!seen;n++){seen=(await pane.ReadScreen()).Split('\n').Any(row=>row.Trim()==marker);if(!seen)await Task.Delay(50);}if(!seen)File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"session-exit-failure.txt"),await pane.ReadScreen());Verify(seen,"actual shell output: "+marker);}
        async Task Ready(){await Wait(()=>Current?.Pane.Running==true&&NativeTerminalInput.HasFocus(Current.Pane.NativeHandleForCheck),"new Bash terminal has actual keyboard focus");await DesktopInput.Text("unset HISTFILE; printf '\\n%s\\n' EOF_READY");await DesktopInput.Keys(0x0D);await Output(Current!.Pane,"EOF_READY");}
        IEnumerable<TextBox> Editors(DependencyObject root){if(root is TextBox box)yield return box;for(int n=0;n<VisualTreeHelper.GetChildrenCount(root);n++)foreach(var child in Editors(VisualTreeHelper.GetChild(root,n)))yield return child;}
        try{
            Verify(cygwin.Length>0,"Cygwin Bash is installed for real Ctrl+D acceptance");
            foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
                SettingsStore.Save(original with{Theme=theme,Language=language,LocalShell=LocalShell.Cygwin,CygwinRoot=cygwin,LocalDirectory="",LocalTerminals=profiles,CloseOnExit=false,ConfirmClose=false});string state=theme+"/"+language;await DesktopInput.Activate(this);int before=tabs.Items.Count;
                await DesktopInput.Menu(mainMenu,1,newCygwinMenu);await Ready();var tab=(TabItem)tabs.SelectedItem;var ended=Current!.Pane;
                await DesktopInput.HoldAndRepeat(0x11,0x44);await Wait(()=>ended.Stopped,"first actual Ctrl+D exits Bash");Verify(tabs.Items.Contains(tab)&&tabs.Items.Count==before+1,"held Ctrl+D repeats preserve the exited tab until a fresh key press");await Output(ended,"EOF_READY");
                await DesktopInput.Keys(0x11,0x10,0x46);await Wait(()=>ended.SearchVisible,"retained output Find opens through actual shortcut");await DesktopInput.Text("r");Verify(ReferenceEquals(Current?.Pane,ended)&&ended.Stopped&&Editors(ended).Any(box=>box.IsVisible&&box.Text=="r"),"typing r in a text editor does not restart the terminal");await DesktopInput.Keys(0x1B);
                await Wait(()=>NativeTerminalInput.HasFocus(ended.NativeHandleForCheck),"ended native terminal really owns keyboard focus before R");await DesktopInput.Keys(0x10,0x52);await Wait(()=>Current?.Pane!=ended&&Current?.Pane.Running==true,"uppercase R restarts while the ended native terminal owns focus");await Ready();ended=Current!.Pane;await DesktopInput.Keys(0x11,0x44);await Wait(()=>ended.Stopped,"native-key restarted Bash exits and retains its output");
                await DesktopInput.Focus(reconnectButton);await DesktopInput.Keys(0x52);await Wait(()=>Current?.Pane!=ended&&Current?.Pane.Running==true,"R restarts from ordinary button focus");await Ready();
                var reopened=Current!.Pane;await DesktopInput.Keys(0x11,0x44);await Wait(()=>reopened.Stopped,"reopened Bash receives its own first Ctrl+D");await DesktopInput.Keys(0x11,0x44);await Wait(()=>!tabs.Items.Contains(tab)&&tabs.Items.Count==before,"separate second Ctrl+D closes the exited tab");
                await DesktopInput.Menu(mainMenu,1,newCygwinMenu);await Ready();tab=(TabItem)tabs.SelectedItem;var retained=Current!.Pane;await DesktopInput.Menu(mainMenu,3,splitColumnsMenu);await Ready();var split=Current!.Pane;
                await DesktopInput.Keys(0x11,0x44);await Wait(()=>split.Stopped,"split Bash receives Ctrl+D");await DesktopInput.Keys(0x11,0x44);await Wait(()=>Current?.Pane==retained&&retained.Running&&!split.Running,"second Ctrl+D closes only the ended split and preserves its running sibling");
                await DesktopInput.Text("unset HISTFILE; exit 7");await DesktopInput.Keys(0x0D);await Wait(()=>retained.Stopped,"nonzero Bash exit is retained");Verify(tabs.Items.Contains(tab),"abnormal exit preserves the tab and diagnostic output");await DesktopInput.Keys(0x11,0x44);await Wait(()=>!tabs.Items.Contains(tab)&&tabs.Items.Count==before,"Ctrl+D closes retained abnormal exit without affecting other tabs");
                Verify(true,"session exit/restart walkthrough complete "+state);
            }
        }finally{SettingsStore.Save(original);Directory.Delete(home);}
    }
}
