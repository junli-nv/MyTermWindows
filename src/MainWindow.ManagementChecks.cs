using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    private async Task CheckManagementInteractions(Action<bool,string> check,string state)
    {
        IEnumerable<T> Find<T>(DependencyObject root)where T:DependencyObject{if(root is T item)yield return item;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return child;}
        async Task Wait(Func<bool> condition,string reason){for(int i=0;i<60&&!condition();i++)await Task.Delay(100);check(condition(),reason+" "+state);}
        T WindowOf<T>()where T:Window=>Application.Current.Windows.OfType<T>().Single(w=>w.IsVisible);
        Button Button(Window w,string name)=>Find<Button>(w).Single(b=>b.Name==name);
        async Task Close(Window w){await DesktopInput.Keys(0x12,0x73);await Wait(()=>!w.IsVisible,"caption closes "+w.GetType().Name);}
        async Task Rename(string value){await Wait(()=>Application.Current.Windows.OfType<RenameTabWindow>().Any(w=>w.IsVisible),"group naming dialog opens");await DesktopInput.Text(value);await DesktopInput.Keys(0x0D);await Wait(()=>!Application.Current.Windows.OfType<RenameTabWindow>().Any(w=>w.IsVisible),"group naming confirms");}
        async Task Menu(MenuItem item){await DesktopInput.Menu(mainMenu,0,item);}
        var originalProfiles=profiles.ToArray();var originalGroups=connectionGroups;var fixture=new ServerProfile{Name="Synthetic grouped connection",Host="127.0.0.1",Group="",Favorite=true};
        string account="ui-fixture-"+Guid.NewGuid().ToString("N"),secret=Guid.NewGuid().ToString("N");
        var key=Path.Combine(ProfileStore.DirectoryPath,"Keys","UI synthetic key");Directory.CreateDirectory(Path.GetDirectoryName(key)!);
        if(!File.Exists(key)){var generated=await SshTools.Run(SshTools.KeygenExecutable,["-q","-t","ed25519","-N","","-f",key]);check(generated.Code==0,"synthetic management key generated");}
        SshCredentialStore.Default.Save(account,fixture.Id,"Synthetic credential","127.0.0.1",secret);
        try{
            foreach(var menu in new[]{credentialsMenu,keysMenu}){
                await Menu(menu);var w=Application.Current.Windows.OfType<Window>().Single(w=>w!=this&&w.IsVisible);var list=Find<ListView>(w).Single();await Wait(()=>list.Items.Count>0,"synthetic manager rows populated");
                int index=Enumerable.Range(0,list.Items.Count).Single(i=>menu==credentialsMenu?list.Items[i] is StoredSshCredential c&&c.Account==account:list.Items[i] is ManagedSshKey k&&k.Path==key);await DesktopInput.Click((FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(index));check(list.SelectedIndex==index,"actual manager row selected "+state);
                var selected=list.SelectedItem;var row=(ListViewItem)list.ItemContainerGenerator.ContainerFromIndex(index);
                void CheckRow(){var background=row.Template.FindName("row",row) as Border;var expected=(SolidColorBrush)FindResource("SelectionBrush");check(background?.Background is SolidColorBrush brush&&brush.Color==expected.Color,"selected row uses owned current-theme template "+state);check(Find<TextBlock>(row).Where(t=>t.IsVisible).All(t=>t.Foreground is SolidColorBrush b&&b.Color==((SolidColorBrush)FindResource("TextBrush")).Color),"selected row actual cell text uses theme foreground "+state);}
                CheckRow();var rendered=Find<TextBlock>(row).Where(t=>t.IsVisible).Select(t=>t.Text).ToArray();check(rendered.Any(t=>t.Contains(menu==credentialsMenu?"Synthetic credential":"UI synthetic key")),"selected row exposes rendered label "+state);
                if(menu==credentialsMenu){await DesktopInput.Click(Button(w,"revealStoredPassword"));check(Find<TextBox>(w).Any(t=>t.IsVisible&&t.Text==secret),"selected credential reveal displays correct synthetic value "+state);await DesktopInput.Click(Button(w,"revealStoredPassword"));check(!Find<TextBox>(w).Any(t=>t.IsVisible&&t.Text==secret),"hide password clears visible value "+state);}
                else{var publicButton=Button(w,"viewPublicKey");await Wait(()=>Equals(publicButton.Content,L10n.T("查看公钥")),"public key action localized ("+publicButton.Content+")");await DesktopInput.Click(publicButton);await Wait(()=>Application.Current.Windows.OfType<Window>().Any(x=>x.Owner==w&&x.IsVisible),"selected key opens public key window");var publicWindow=Application.Current.Windows.OfType<Window>().Single(x=>x.Owner==w&&x.IsVisible);check(Find<TextBox>(publicWindow).Any(t=>t.Text.Contains("ssh-ed25519")),"selected key public content available "+state);await Close(publicWindow);await DesktopInput.Click(Button(w,"keyPermissions"));await Wait(()=>Application.Current.Windows.OfType<SshKeyPermissionWindow>().Any(x=>x.IsVisible),"key manager opens permission repair for selected key");await Close(WindowOf<SshKeyPermissionWindow>());}
                CheckRow();var beforeRefresh=list.ItemsSource;await DesktopInput.Click(Find<Button>(w).Single(b=>Equals(b.Content,L10n.T("刷新"))),physical:true);check(list.Items.Count>0&&!ReferenceEquals(beforeRefresh,list.ItemsSource),"manager remains usable after selected unfocused state "+state);await Close(w);
            }
            profiles.Clear();profiles.Add(fixture);connectionGroups=[];RefreshConnectionView();ProfileStore.Save(profiles);
            await DesktopInput.Click(groupsButton);await Wait(()=>Application.Current.Windows.OfType<ConnectionGroupWindow>().Any(w=>w.IsVisible),"sidebar opens group manager");var groups=WindowOf<ConnectionGroupWindow>();
            await DesktopInput.Click(Button(groups,"createConnectionGroup"));await Rename("Fixture group");check(ConnectionGroupStore.Load().Contains("Fixture group"),"empty group persists "+state);
            await DesktopInput.Click(Button(groups,"moveGroupConnection"));check(ProfileStore.Load().Single().Group=="Fixture group","move connection persists its group "+state);
            await DesktopInput.Click(Button(groups,"renameConnectionGroup"));await Rename("Renamed fixture");check(ProfileStore.Load().Single().Group=="Renamed fixture","rename updates existing members "+state);await Close(groups);
            await Wait(()=>Find<Expander>(servers).Any(e=>e.IsVisible&&Find<TextBlock>(e).Any(t=>t.Text=="Renamed fixture")),"sidebar displays group heading");var expander=Find<Expander>(servers).Single(e=>Find<TextBlock>(e).Any(t=>t.Text=="Renamed fixture"));var toggle=(ToggleButton)expander.Template.FindName("HeaderSite",expander);await DesktopInput.Click(toggle);check(!expander.IsExpanded,"group collapses through header "+state);await DesktopInput.Click(toggle);check(expander.IsExpanded,"group expands through header "+state);
            await Wait(()=>servers.ItemContainerGenerator.ContainerFromIndex(0) is FrameworkElement,"drag source is visible");
            await DesktopInput.Activate(this);await DesktopInput.Drag((FrameworkElement)servers.ItemContainerGenerator.ContainerFromIndex(0),ungroupDropTarget);
            await Wait(()=>ProfileStore.Load().Single().Group=="","actual mouse drag removes connection from group");
            var heading=Find<Expander>(servers).Single(e=>Find<TextBlock>(e).Any(t=>t.Text=="Renamed fixture"));
            await DesktopInput.Activate(this);await DesktopInput.Drag((FrameworkElement)servers.ItemContainerGenerator.ContainerFromIndex(0),(ToggleButton)heading.Template.FindName("HeaderSite",heading));
            await Wait(()=>ProfileStore.Load().Single().Group=="Renamed fixture","actual mouse drag moves connection into empty group");
            check(ProfileStore.Load().Single().Id==fixture.Id&&SshCredentialStore.Default.Get(account)==secret,"drag preserves connection identity and credentials "+state);
            await DesktopInput.Click(groupsButton);groups=WindowOf<ConnectionGroupWindow>();var groupList=Find<ListBox>(groups).Single();await DesktopInput.Click((FrameworkElement)groupList.ItemContainerGenerator.ContainerFromIndex(1));await DesktopInput.Click(Button(groups,"dissolveConnectionGroup"));await Wait(()=>Application.Current.Windows.OfType<ThemedMessageWindow>().Any(w=>w.IsVisible),"dissolve confirmation opens");var confirmation=WindowOf<ThemedMessageWindow>();await DesktopInput.Click(Find<Button>(confirmation).Single(b=>Equals(b.Tag,MessageBoxResult.Yes)));check(ProfileStore.Load().Single().Id==fixture.Id&&ProfileStore.Load().Single().Group==""&&SshCredentialStore.Default.Get(account)==secret,"dissolving preserves connection identity and credential "+state);await Close(groups);
            var target=new CodexSshTarget(fixture.Id,"Synthetic SSH","127.0.0.1");bool started=false;
            var codex=new CodexConnectionWindow(_=>false,()=>[target],(id,history,execute,limits)=>{started=id==fixture.Id&&execute;return Task.FromResult(true);},initialTarget:fixture.Id){Owner=this,Height=620,Width=860};codex.Show();await DesktopInput.Activate(codex);
            check(!Find<Button>(codex).Any(b=>new[]{"停止全部 Codex SSH 接入","Stop all Codex SSH access","继续授权当前 Codex 标签","Renew current Codex tab"}.Contains(b.Content?.ToString())),"initial Codex access has no global stop or renewal action "+state);
            var start=Button(codex,"startCodexSsh");var save=Button(codex,"saveCodexSettings");var close=Button(codex,"closeCodexSettings");check(new[]{save,start,close}.All(b=>b.IsVisible&&b.ActualWidth>0),"Codex footer commands visible at minimum size "+state);
            await DesktopInput.Click(save);check(codex.IsVisible&&File.Exists(SettingsStore.FilePath),"Codex saves draft without closing or requiring CLI installation "+state);await DesktopInput.Click(start);await Wait(()=>started&&!codex.IsVisible,"Codex start uses selected synthetic target and closes after success");
            codex=new CodexConnectionWindow(_=>false){Owner=this};codex.Show();await DesktopInput.Activate(codex);await DesktopInput.Click(Button(codex,"closeCodexSettings"));check(!codex.IsVisible,"Codex Close button closes window "+state);
            await CheckCodexLaunchIsolation(check);
        }finally{SshCredentialStore.Default.Delete(account);profiles.Clear();foreach(var p in originalProfiles)profiles.Add(p);connectionGroups=originalGroups;ConnectionGroupStore.Save(originalGroups);ProfileStore.Save(profiles);RefreshConnectionView();servers.SelectedIndex=-1;await DesktopInput.Activate(this);}
    }
}
