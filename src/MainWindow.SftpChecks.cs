using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    internal static void CheckSftpWorkspace(ServerProfile route,string fixture,Action<bool,string> check){
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"sftp-navigation-result.txt"),"SFTP real navigation regression\n");File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"sftp-delete-result.txt"),"SFTP recursive deletion regression\n");
        var window=new MainWindow(smoke:true,autoCheck:false);var frame=new DispatcherFrame();Exception? failure=null;
        window.Closed+=(_,_)=>frame.Continue=false;
        // Fixture preparation only. All connection/navigation actions below use UIA/keyboard.
        var profile=route with{Id=Guid.NewGuid(),Name="Synthetic SFTP workspace",HistoryLogging=SessionLogging.Always};window.profiles.Add(profile);
        window.Loaded+=async(_,_)=>{
            try{if(!Environment.GetCommandLineArgs().Contains("--sftp-ui-only")){profile=await window.CheckInlineHopEditor(profile,check);window.profiles[0]=profile;}await window.CheckSftpInteractions(profile,fixture,check);}catch(Exception e){failure=e;File.AppendAllText(Path.Combine(AppContext.BaseDirectory,"session-access-result.txt"),"FAIL "+e+"\n");}
            finally{SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});foreach(Window child in window.OwnedWindows.OfType<Window>().ToArray())child.Close();window.Close();}
        };
        window.Show();Dispatcher.PushFrame(frame);if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
    private async Task CheckSftpInteractions(ServerProfile profile,string fixture,Action<bool,string> check){
        IEnumerable<T> Find<T>(DependencyObject root)where T:DependencyObject{if(root is T value)yield return value;for(int n=0;n<VisualTreeHelper.GetChildrenCount(root);n++)foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,n)))yield return child;}
        async Task Until(Func<bool> predicate,string name){for(int n=0;n<200&&!predicate();n++)await Task.Delay(100);if(!predicate())File.AppendAllText(Path.Combine(AppContext.BaseDirectory,"ssh-integration-result.txt"),"STATE tabs="+tabs.Items.Count+" running="+Current?.Pane.Running+" authenticated="+Current?.Authentication?.IsAuthenticated+" status="+Current?.Status+"\n");check(predicate(),name);}
        async Task Menu(int index,MenuItem command){await DesktopInput.Menu(mainMenu,index,command);}
        DesktopInput.RequireDesktop();await DesktopInput.Activate(this);SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});
        await Until(()=>servers.ItemContainerGenerator.ContainerFromIndex(0) is FrameworkElement{IsVisible:true,ActualWidth:>0,ActualHeight:>0},"fixture connection appears in real sidebar");
        async Task<SessionTab> ConnectTab(){int before=tabs.Items.Count;if(before==0)await DesktopInput.DoubleClick((FrameworkElement)servers.ItemContainerGenerator.ContainerFromIndex(0));else{await DesktopInput.Click((FrameworkElement)servers.ItemContainerGenerator.ContainerFromIndex(0));await DesktopInput.Keys(0x0D);}await Until(()=>tabs.Items.Count==before+1&&Current?.Authentication?.IsAuthenticated==true&&Current.Pane.Running,"real multi-hop SSH tab authenticates from sidebar double-click/Enter");return Current!;}
        var first=await ConnectTab();var firstTab=(TabItem)tabs.SelectedItem;
        var second=await ConnectTab();var secondTab=(TabItem)tabs.SelectedItem;
        var folderA=Path.Combine(fixture,"workspace-a");var folderB=Path.Combine(fixture,"workspace-b");Directory.CreateDirectory(folderA);Directory.CreateDirectory(folderB);File.WriteAllText(Path.Combine(folderA,"only-a.txt"),"synthetic A");File.WriteAllText(Path.Combine(folderB,"only-b.txt"),"synthetic B");
        async Task ReportDirectory(SessionTab session,string path){
            await Until(()=>NativeTerminalInput.HasFocus(session.Pane.NativeHandleForCheck),"selected SSH terminal focuses without click");string uri=new Uri(path+Path.DirectorySeparatorChar).AbsoluteUri;
            string script="[Console]::Write([char]27+']7;"+uri.Replace("'","''")+"'+[char]7)";
            string encoded=Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            await DesktopInput.Text("powershell -NoProfile -EncodedCommand "+encoded);await DesktopInput.Keys(0x0D);
            for(int n=0;n<200&&await session.Pane.ReadDirectory()==null;n++)await Task.Delay(100);
            check(await session.Pane.ReadDirectory()!=null,"actual remote OSC7 directory reaches terminal session");
        }
        async Task<SftpPanel> OpenFiles(SessionTab session){await Menu(1,sftpMenu);await Until(()=>sftpPanels.ContainsKey(session.Id),"docked SFTP opens for active session");var result=sftpPanels[session.Id];check(Window.GetWindow(result)==this&&result.SessionTitle==session.Title&&result.Endpoint==session.Profile!.Endpoint,"SFTP is embedded and visibly identifies exact session title and endpoint");await DesktopInput.Click(Find<Button>(result).Single(b=>b.Name=="sftpConnect"));await Until(()=>Find<ListView>(result).Single().Items.Count>0,"actual docked SFTP directory listing loads");await DesktopInput.Activate(this);return result;}
        await ReportDirectory(second,folderB);var filesB=await OpenFiles(second);check(Find<ListView>(filesB).Single().Items.Cast<RemoteFile>().Any(f=>f.Name=="only-b.txt"),"second session SFTP uses its reported directory over multi-hop route");
        await DesktopInput.Activate(this);await DesktopInput.Click((FrameworkElement)firstTab.Header);await ReportDirectory(first,folderA);var filesA=await OpenFiles(first);
        check(filesA!=filesB&&sftpPanels.Count==2&&filesA.IsVisible&&!filesB.IsVisible&&Find<ListView>(filesA).Single().Items.Cast<RemoteFile>().Any(f=>f.Name=="only-a.txt"),"same profile has separate SFTP panels and directories per session");
        var originalSettings=SettingsStore.Current;
        foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
            SettingsStore.Save(SettingsStore.Current with{Theme=theme,Language=language});L10n.Refresh();await Task.Delay(180);await DesktopInput.Activate(this);
            var list=Find<ListView>(filesA).Single();await DesktopInput.Click((FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(0));
            check(list.SelectedIndex==0&&Find<TextBlock>(filesA).Any(t=>t.IsVisible&&t.Text==first.Title)&&Find<TextBlock>(filesA).Any(t=>t.IsVisible&&t.Text==first.Profile!.Endpoint),"docked SFTP selected row and visible session identity "+theme+"/"+language);
            await CheckSftpNavigation(filesA,folderA,check,theme+"/"+language);
            await CheckSftpDelete(filesA,folderA,check,theme+"/"+language);
            await CheckTabSessionAccess(firstTab,first,secondTab,second,check,theme+"/"+language);await DesktopInput.Click((FrameworkElement)firstTab.Header);
            var refresh=filesA.FileMenuForCheck.Items.OfType<MenuItem>().Single(m=>m.Name=="sftpRefresh");await SftpMenu(filesA,"sftpRefresh");await Until(()=>refresh.IsEnabled,"docked SFTP real refresh remains usable "+theme+"/"+language);
        }
        SettingsStore.Save(originalSettings);
        await DesktopInput.Activate(this);await DesktopInput.Click((FrameworkElement)secondTab.Header);check(filesB.IsVisible&&!filesA.IsVisible,"switching SSH tab switches linked SFTP without another window");
        var sftpProcesses=sftpPanels.Values.Select(p=>System.Diagnostics.Process.GetProcessById(p.ConnectionProcessForCheck!.Value)).ToArray();
        int delayBeforeClose=SftpClient.RequestDelayForCheck;SftpClient.RequestDelayForCheck=1000;
        try{
            await SftpMenu(filesB,"sftpRefresh");await Until(()=>filesB.IsBusy,"actual SFTP operation is pending before Close");
            await DesktopInput.Click(closeSftpButton);await Until(()=>OwnedWindows.OfType<ThemedMessageWindow>().Any(w=>w.IsVisible),"closing busy SFTP asks before cancelling operations");var no=OwnedWindows.OfType<ThemedMessageWindow>().Single(w=>w.IsVisible);await DesktopInput.Click(Find<Button>(no).Single(b=>Equals(b.Tag,MessageBoxResult.No)));check(sftpDock.IsVisible&&sftpPanels.Count==2&&!filesB.IsDisposedForCheck,"declining close preserves SFTP connections");
            await DesktopInput.Click(closeSftpButton);await Until(()=>OwnedWindows.OfType<ThemedMessageWindow>().Any(w=>w.IsVisible),"busy close can be confirmed");var yes=OwnedWindows.OfType<ThemedMessageWindow>().Single(w=>w.IsVisible);await DesktopInput.Click(Find<Button>(yes).Single(b=>Equals(b.Tag,MessageBoxResult.Yes)));
        }finally{SftpClient.RequestDelayForCheck=delayBeforeClose;}
        try{await Until(()=>sftpProcesses.All(p=>p.HasExited),"confirmed SFTP close actually terminates both independent subsystem processes");}finally{foreach(var process in sftpProcesses)process.Dispose();}
        check(!sftpDock.IsVisible&&second.Pane.Running&&first.Pane.Running&&sftpPanels.Count==0&&filesA.IsDisposedForCheck&&filesB.IsDisposedForCheck,"closing SFTP disconnects every cached panel and preserves SSH sessions");
        await Until(()=>NativeTerminalInput.HasFocus(second.Pane.NativeHandleForCheck),"SFTP close restores native SSH focus without terminal click");await DesktopInput.Text("echo MYTERM_SFTP_CLOSE_FOCUS_OK");await DesktopInput.Keys(0x0D);bool focusedOutput=false;for(int n=0;n<100&&!focusedOutput;n++){focusedOutput=(await second.Pane.ReadScreen()).Split('\n').Any(line=>line.Trim()=="MYTERM_SFTP_CLOSE_FOCUS_OK");if(!focusedOutput)await Task.Delay(50);}check(focusedOutput,"actual SSH input executes after closing SFTP without terminal click");
        await Menu(1,sftpMenu);var disconnected=sftpPanels[second.Id];check(!ReferenceEquals(disconnected,filesB)&&Find<ListView>(disconnected).Single().Items.Count==0,"reopening SFTP creates a disconnected panel instead of reusing a hidden connection");
        await DesktopInput.Click(Find<Button>(disconnected).Single(b=>b.Name=="sftpConnect"));await Until(()=>Find<ListView>(disconnected).Single().Items.Count>0,"explicit reconnect restores actual SFTP listing");filesB=disconnected;
        await DesktopInput.Activate(this);await DesktopInput.Click((FrameworkElement)firstTab.Header);filesA=await OpenFiles(first);await DesktopInput.Click((FrameworkElement)secondTab.Header);
        await Menu(1,closeMenu);check(!sftpPanels.ContainsKey(second.Id)&&sftpPanels.ContainsKey(first.Id)&&filesA.IsVisible&&first.Pane.Running,"closing one SSH tab disposes only its linked SFTP and returns to remaining panel");
        await Menu(1,newLocalMenu);await Until(()=>Current?.Profile==null&&Current?.Pane.Running==true,"local tab opens beside docked SFTP");check(sftpPlaceholder.IsVisible&&!filesA.IsVisible&&!sftpButton.IsEnabled,"local tab cannot accidentally display or target another SSH session's SFTP");await Menu(1,closeMenu);
        await DesktopInput.Activate(this);await DesktopInput.Click((FrameworkElement)firstTab.Header);await Menu(0,codexSettingsMenu);await Until(()=>OwnedWindows.OfType<CodexConnectionWindow>().Any(w=>w.IsVisible),"Codex access opens from current SSH");
        var codex=OwnedWindows.OfType<CodexConnectionWindow>().Single(w=>w.IsVisible);check(Find<ComboBox>(codex).Single(c=>c.Name=="codexSshTarget").SelectedItem is CodexSshTarget t&&t.Id==first.Id,"Codex access selects the current SSH session");await DesktopInput.Keys(0x1B);
    }
}
