using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    internal static void CheckAuthenticationWorkspace(ServerProfile fallback,ServerProfile rotation,LoopbackPasswordAccount account,Action<bool,string> check){
        if(Application.Current==null){var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};SettingsStore.Initialize(true);L10n.Initialize(app);UiTheme.Initialize(app);}
        var window=new MainWindow(smoke:true,autoCheck:false);var frame=new DispatcherFrame();Exception? failure=null;window.Closed+=(_,_)=>frame.Continue=false;
        window.Loaded+=async(_,_)=>{try{await window.CheckAuthenticationInteractions(fallback,rotation,account,check);}catch(Exception ex){failure=ex;}finally{SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});foreach(Window child in window.OwnedWindows.OfType<Window>().ToArray())child.Close();window.Close();}};
        window.Show();Dispatcher.PushFrame(frame);if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
    private async Task CheckAuthenticationInteractions(ServerProfile fallback,ServerProfile rotation,LoopbackPasswordAccount account,Action<bool,string> check){
        string report=Path.Combine(AppContext.BaseDirectory,"ssh-authentication-result.txt");File.WriteAllText(report,"Actual visible Windows OpenSSH authentication regression\n");var original=SettingsStore.Current;var saved=new HashSet<Guid>();
        void Verify(bool ok,string message){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+message+"\n");check(ok,message);}
        async Task Wait(Func<bool> condition,string message){for(int n=0;n<200&&!condition();n++)await Task.Delay(100);if(!condition()&&Current is{} failed)File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"ssh-authentication-failure.txt"),message+"\n"+failed.Pane.DiagnosticState+"\n"+await failed.Pane.ReadScreen());Verify(condition(),message);}
        IEnumerable<T> Find<T>(DependencyObject root)where T:DependencyObject{if(root is T value)yield return value;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return child;}
        async Task Open(ServerProfile profile){await DesktopInput.Activate(this);profiles.Clear();profiles.Add(profile);RefreshConnectionView();await Wait(()=>servers.ItemContainerGenerator.ContainerFromIndex(0) is FrameworkElement,"authentication fixture sidebar is visible");await DesktopInput.Click((FrameworkElement)servers.ItemContainerGenerator.ContainerFromIndex(0));await DesktopInput.Keys(0x0D);await Wait(()=>Current?.Profile?.Id==profile.Id,"actual input opens the requested synthetic session");}
        async Task Echo(string marker){await DesktopInput.Activate(this);await Wait(()=>Current?.Authentication?.IsAuthenticated==true&&Current.Pane.Running,"Windows sshd confirms actual password authentication");await DesktopInput.Click(Current!.Pane);await DesktopInput.Text("echo "+marker);await DesktopInput.Keys(0x0D);bool seen=false;for(int n=0;n<150;n++){if((await Current.Pane.ReadScreen()).Split('\n').Any(row=>row.Trim()==marker)){seen=true;break;}await Task.Delay(100);}Verify(seen,"native ConPTY/trzsz terminal executes "+marker);}
        async Task CloseSession(){await DesktopInput.Activate(this);if(Current is{Authentication.IsAuthenticated:true,Pane.Running:true}){await DesktopInput.Click(Current.Pane);await DesktopInput.Text("exit");await DesktopInput.Keys(0x0D);await Wait(()=>Current?.Pane.Stopped==true,"synthetic SSH shell exits before closing its tab");}await DesktopInput.Keys(0x11,0x10,0x57);await Wait(()=>tabs.Items.Count==0,"actual shortcut closes synthetic authentication tab");}
        async Task<string> Save(ServerProfile profile,string password){var identity=await SshIdentity.Resolve(profile);string key=identity.Scope(profile)+":password";SshCredentialStore.Default.Save(key,profile.Id,profile.DisplayName,profile.Endpoint,password);saved.Add(profile.Id);return key;}
        try{
            DesktopInput.RequireDesktop();
            foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
                string state=theme+"/"+language;SettingsStore.Save(original with{Theme=theme,Language=language,ConfirmClose=false});
                foreach(bool hops in new[]{false,true}){var profile=fallback with{Id=Guid.NewGuid(),Name="Synthetic key fallback",DebugLogging=true,JumpHost=hops?"gate-a,gate-b,gate-c":""};await Save(profile,account.Password);await Open(profile);await Echo("MYTERM_PASSWORD_FALLBACK_OK");Verify(Current!.Authentication!.PasswordRetryForCheck,"key exhaustion retries password exactly once "+state+" hops="+hops);await CloseSession();}
                var rotated=rotation with{Id=Guid.NewGuid(),Name="Synthetic password rotation",Authentication=AuthenticationMode.Password};string old=account.Password;string key=await Save(rotated,old);account.Rotate();
                await Open(rotated);await Wait(()=>OwnedWindows.OfType<SshPasswordWindow>().Any(w=>w.IsVisible),"rejected cached password opens a visible prompt "+state);var prompt=OwnedWindows.OfType<SshPasswordWindow>().Single(w=>w.IsVisible);await DesktopInput.Activate(prompt);await DesktopInput.Keys(0x1B);await Wait(()=>Current?.Pane.Stopped==true,"cancelling password entry ends authentication "+state);Verify(SshCredentialStore.Default.Get(key)==old,"cancelled authentication preserves the original saved password "+state);await CloseSession();
                await Open(rotated);await Wait(()=>OwnedWindows.OfType<SshPasswordWindow>().Any(w=>w.IsVisible),"rotation prompts again without losing the saved record "+state);prompt=OwnedWindows.OfType<SshPasswordWindow>().Single(w=>w.IsVisible);await DesktopInput.Activate(prompt);await DesktopInput.Click(Find<PasswordBox>(prompt).Single(b=>b.IsVisible));await DesktopInput.Text(account.Password);var remember=Find<CheckBox>(prompt).Single(b=>b.Content?.ToString()==L10n.T("记住此密码（登录成功后保存到 MyTerm）"));if(remember.IsChecked==true)await DesktopInput.Click(remember);await DesktopInput.Click(remember);await DesktopInput.Keys(0x0D);await Echo("MYTERM_PASSWORD_ROTATED_OK");Verify(SshCredentialStore.Default.Get(key)==account.Password&&SshCredentialStore.Default.List().Count(entry=>entry.ProfileId==rotated.Id)==1,"successful remembered password updates the same stored entry "+state);await CloseSession();await Open(rotated);await Echo("MYTERM_PASSWORD_REUSED_OK");Verify(!OwnedWindows.OfType<SshPasswordWindow>().Any(w=>w.IsVisible),"updated password is reused without another dialog "+state);await CloseSession();Verify(true,"SSH authentication walkthrough complete "+state);
            }
        }finally{foreach(var id in saved)SshCredentialStore.Default.DeleteProfile(id);SettingsStore.Save(original);}
    }
}
