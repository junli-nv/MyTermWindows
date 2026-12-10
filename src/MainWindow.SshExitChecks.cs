using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    internal static void CheckSshExitWorkspace(ServerProfile route,Action<bool,string> check,string label)
    {
        if(Application.Current==null){var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};SettingsStore.Initialize(true);L10n.Initialize(app);UiTheme.Initialize(app);}
        var window=new MainWindow(smoke:true,autoCheck:false);var profile=route with{Id=Guid.NewGuid(),Name="Synthetic SSH EOF"};window.profiles.Add(profile);var frame=new DispatcherFrame();Exception? failure=null;
        window.Closed+=(_,_)=>frame.Continue=false;
        window.Loaded+=async(_,_)=>{try{await window.CheckSshExitInteractions(profile,check,label);}catch(Exception error){failure=error;}finally{SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});window.Close();}};
        window.Show();Dispatcher.PushFrame(frame);if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
    private async Task CheckSshExitInteractions(ServerProfile profile,Action<bool,string> check,string label)
    {
        string report=Path.Combine(AppContext.BaseDirectory,"ssh-session-exit-result.txt");File.AppendAllText(report,"BEGIN isolated Windows sshd with Cygwin remote Bash "+label+"\n");var original=SettingsStore.Current;
        void Verify(bool ok,string text){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+text+"\n");check(ok,label+" "+text);}
        async Task Wait(Func<bool> condition,string text){for(int n=0;n<300&&!condition();n++)await Task.Delay(50);if(!condition()&&Current is{} current)File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"ssh-exit-failure.txt"),(await current.Pane.ReadScreen())+"\n"+current.Pane.DiagnosticState+"\nauth="+current.Authentication?.IsAuthenticated+"\nactive="+IsActive+" foreground="+DesktopInput.ForegroundIs(this)+" framework="+System.Windows.Input.Keyboard.FocusedElement?.GetType().Name+" capture="+System.Windows.Input.Mouse.Captured?.GetType().Name+"\n"+current.Status);Verify(condition(),text);}
        async Task Ready(){await Wait(()=>Current?.Authentication?.IsAuthenticated==true&&Current.Pane.Running&&NativeTerminalInput.HasFocus(Current.Pane.NativeHandleForCheck),"SSH authenticates and native input focus is ready");bool prompt=false;for(int n=0;n<200&&!prompt;n++){prompt=System.Text.RegularExpressions.Regex.IsMatch(await Current!.Pane.ReadScreen(),@"(?m)[$#] *$");if(!prompt)await Task.Delay(50);}Verify(prompt,"remote Bash prompt is rendered");await DesktopInput.Text("unset HISTFILE; printf '\\n%s\\n' SSH_EOF_READY");await DesktopInput.Keys(0x0D);bool output=false;for(int n=0;n<200&&!output;n++){output=(await Current!.Pane.ReadScreen()).Split('\n').Any(row=>row.Trim()=="SSH_EOF_READY");if(!output)await Task.Delay(50);}Verify(output,"remote Bash executes actual keyboard input");}
        try{
            DesktopInput.RequireDesktop();
            foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
                SettingsStore.Save(original with{Theme=theme,Language=language,CloseOnExit=false,ConfirmClose=false});string state=theme+"/"+language;await DesktopInput.Activate(this);using var keyboardLayout=DesktopInput.EnglishKeyboard();
                await Wait(()=>servers.ItemContainerGenerator.ContainerFromIndex(0) is FrameworkElement,"synthetic SSH sidebar row is available");await DesktopInput.DoubleClick((FrameworkElement)servers.ItemContainerGenerator.ContainerFromIndex(0));await Ready();var tab=(TabItem)tabs.SelectedItem;var stopped=Current!.Pane;
                await DesktopInput.Keys(0x11,0x44);await Wait(()=>stopped.Stopped,"first Ctrl+D really exits remote Bash and SSH");Verify(tabs.Items.Contains(tab)&&(await stopped.ReadScreen()).Contains("SSH_EOF_READY"),"SSH EOF preserves the same tab and output");
                await Wait(()=>NativeTerminalInput.HasFocus(stopped.NativeHandleForCheck),"ended SSH native terminal owns actual keyboard focus");await DesktopInput.Keys(0x10,0x52);await Wait(()=>Current?.Pane!=stopped&&Current?.Authentication?.IsAuthenticated==true&&Current.Pane.Running,"uppercase R reconnects directly from native terminal focus");await Ready();stopped=Current!.Pane;await DesktopInput.Keys(0x11,0x44);await Wait(()=>stopped.Stopped,"native-key reconnected SSH exits and preserves its tab");
                await DesktopInput.Focus(reconnectButton);await DesktopInput.KeyBurst(0x52);await Wait(()=>Current?.Pane!=stopped&&Current?.Authentication?.IsAuthenticated==true&&Current.Pane.Running,"R burst from button focus creates one authenticated replacement");Verify(tabs.Items.Count==1&&terminalHost.Children.OfType<TerminalPane>().Count()==1,"repeated reconnect input does not leave duplicate terminal panes");await Ready();
                var restarted=Current!.Pane;await DesktopInput.Keys(0x11,0x44);await Wait(()=>restarted.Stopped,"reconnected SSH accepts its first Ctrl+D");await DesktopInput.Keys(0x11,0x44);await Wait(()=>tabs.Items.Count==0&&!restarted.Running,"second Ctrl+D closes the ended SSH tab and process");
                Verify(true,"SSH Ctrl+D/R walkthrough complete "+state+" "+label);
            }
        }finally{SettingsStore.Save(original);}
    }
}
