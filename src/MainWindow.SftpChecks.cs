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
        var window=new MainWindow(smoke:true,autoCheck:false);var frame=new DispatcherFrame();Exception? failure=null;
        window.Closed+=(_,_)=>frame.Continue=false;
        // Fixture preparation only. All connection/navigation actions below use UIA/keyboard.
        var profile=route with{Id=Guid.NewGuid(),Name="Synthetic SFTP workspace"};window.profiles.Add(profile);
        window.Loaded+=async(_,_)=>{
            try{await window.CheckSftpInteractions(profile,fixture,check);}catch(Exception e){failure=e;}
            finally{SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});window.Close();}
        };
        window.Show();Dispatcher.PushFrame(frame);if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
    private async Task CheckSftpInteractions(ServerProfile profile,string fixture,Action<bool,string> check){
        IEnumerable<T> Find<T>(DependencyObject root)where T:DependencyObject{if(root is T value)yield return value;for(int n=0;n<VisualTreeHelper.GetChildrenCount(root);n++)foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,n)))yield return child;}
        async Task Until(Func<bool> predicate,string name){for(int n=0;n<200&&!predicate();n++)await Task.Delay(100);check(predicate(),name);}
        async Task Menu(int index,MenuItem command){await DesktopInput.Keys(0x1B);await DesktopInput.Click((MenuItem)mainMenu.Items[index]);await DesktopInput.Click(command);}
        async Task Choose(ComboBox combo,int index){await DesktopInput.Click(combo);await DesktopInput.Keys(0x24);for(int n=0;n<index;n++)await DesktopInput.Keys(0x28);await DesktopInput.Keys(0x0D);}
        DesktopInput.RequireDesktop();await DesktopInput.Activate(this);SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});
        await Until(()=>servers.ItemContainerGenerator.ContainerFromIndex(0)!=null,"fixture connection appears in real sidebar");
        await DesktopInput.Click((FrameworkElement)servers.ItemContainerGenerator.ContainerFromIndex(0));
        await DesktopInput.Click(servers,true);await DesktopInput.Click(servers.ContextMenu!.Items.OfType<MenuItem>().Single(m=>m.Name=="toggleFavoriteConnection"));
        await Choose(connectionFilter,1);check(servers.Items.Count==1&&((ServerProfile)servers.Items[0]).Favorite,"favorite context action and filter retain expected connection");
        check(ProfileStore.Load().Single(p=>p.Id==profile.Id).Favorite,"favorite persists in isolated profile store");
        await DesktopInput.Click((FrameworkElement)servers.ItemContainerGenerator.ContainerFromIndex(0));
        async Task<SessionTab> ConnectTab(){int before=tabs.Items.Count;await Menu(1,connectMenu);await Until(()=>tabs.Items.Count==before+1&&Current?.Authentication?.IsAuthenticated==true&&Current.Pane.Running,"real multi-hop SSH tab authenticates");return Current!;}
        var first=await ConnectTab();var firstTab=(TabItem)tabs.SelectedItem;
        var second=await ConnectTab();var secondTab=(TabItem)tabs.SelectedItem;
        check(ProfileStore.Load().Single(p=>p.Id==profile.Id).LastUsed!=null,"recent connection timestamp persists");
        await Choose(connectionFilter,2);check(servers.Items.Count==1,"recent filter includes actual connection");
        var folderA=Path.Combine(fixture,"workspace-a");var folderB=Path.Combine(fixture,"workspace-b");Directory.CreateDirectory(folderA);Directory.CreateDirectory(folderB);File.WriteAllText(Path.Combine(folderA,"only-a.txt"),"synthetic A");File.WriteAllText(Path.Combine(folderB,"only-b.txt"),"synthetic B");
        async Task ReportDirectory(SessionTab session,string path){
            await DesktopInput.Click(session.Pane);string uri=new Uri(path+Path.DirectorySeparatorChar).AbsoluteUri;
            string script="[Console]::Write([char]27+']7;"+uri.Replace("'","''")+"'+[char]7)";
            string encoded=Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            await DesktopInput.Text("powershell -NoProfile -EncodedCommand "+encoded);await DesktopInput.Keys(0x0D);
            for(int n=0;n<200&&await session.Pane.ReadDirectory()==null;n++)await Task.Delay(100);
            check(await session.Pane.ReadDirectory()!=null,"actual remote OSC7 directory reaches terminal session");
        }
        async Task<SftpWindow> OpenFiles(SessionTab session){await Menu(1,sftpMenu);await Until(()=>sftpWindows.ContainsKey(session.Id),"SFTP opens for active session");var result=sftpWindows[session.Id];await DesktopInput.Activate(result);await DesktopInput.Click(Find<Button>(result).Single(b=>b.Name=="sftpConnect"));await Until(()=>Find<ListView>(result).Single().Items.Count>0,"actual SFTP directory listing loads");return result;}
        await ReportDirectory(second,folderB);var filesB=await OpenFiles(second);check(Find<ListView>(filesB).Single().Items.Cast<RemoteFile>().Any(f=>f.Name=="only-b.txt"),"second session SFTP uses its reported directory over multi-hop route");
        await DesktopInput.Minimize(filesB);await DesktopInput.Activate(this);await DesktopInput.Click((FrameworkElement)firstTab.Header);await ReportDirectory(first,folderA);var filesA=await OpenFiles(first);
        check(filesA!=filesB&&sftpWindows.Count==2&&Find<ListView>(filesA).Single().Items.Cast<RemoteFile>().Any(f=>f.Name=="only-a.txt"),"same profile has separate SFTP windows and directories per session");
        await DesktopInput.Minimize(filesA);await DesktopInput.Activate(this);await DesktopInput.Click((FrameworkElement)secondTab.Header);await Menu(1,closeMenu);
        check(!filesB.IsVisible&&filesA.IsVisible&&first.Pane.Running,"closing one SSH tab closes only its linked SFTP");
        await DesktopInput.Click((FrameworkElement)firstTab.Header);await Menu(0,codexSettingsMenu);await Until(()=>OwnedWindows.OfType<CodexConnectionWindow>().Any(w=>w.IsVisible),"Codex access opens from current SSH");
        var codex=OwnedWindows.OfType<CodexConnectionWindow>().Single(w=>w.IsVisible);check(Find<ComboBox>(codex).Single(c=>c.Name=="codexSshTarget").SelectedItem is CodexSshTarget t&&t.Id==first.Id,"Codex access selects the current SSH session");await DesktopInput.Keys(0x1B);
    }
}
