using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    private async Task CheckSftpNavigation(SftpPanel panel,string localRoot,Action<bool,string> check,string state)
    {
        IEnumerable<T> Find<T>(DependencyObject root)where T:DependencyObject{if(root is T value)yield return value;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return child;}
        string report=Path.Combine(AppContext.BaseDirectory,"sftp-navigation-result.txt");
        File.AppendAllText(report,"BEGIN "+state+" "+GetType().Assembly.GetName().Version+"\n");
        void Verify(bool ok,string name){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+name+" "+state+"\n");check(ok,name+" "+state);}
        var list=Find<ListView>(panel).Single();var address=Find<TextBox>(panel).Single();string root=address.Text.TrimEnd('/');
        var up=Find<Button>(panel).Single(b=>Equals(b.Content,L10n.T("上级")));var go=Find<Button>(panel).Single(b=>Equals(b.Content,L10n.T("前往")));
        async Task Wait(Func<bool> test,string name){for(int i=0;i<100&&!test();i++)await Task.Delay(50);if(!test())File.AppendAllText(report,"STATE enabled="+go.IsEnabled+" address="+address.Text.Split('/').Last()+" expected="+root.Split('/').Last()+" rows="+list.Items.Count+" visible="+panel.IsVisible+"\n");Verify(test(),name);}
        async Task<FrameworkElement> Row(int index){await Wait(()=>list.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement{IsVisible:true,ActualWidth:>0,ActualHeight:>0},"requested SFTP row is visible and laid out");return (FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(index);}
        Directory.CreateDirectory(Path.Combine(localRoot,"nested"));Directory.CreateDirectory(Path.Combine(localRoot,"empty"));File.WriteAllText(Path.Combine(localRoot,"nested","inside.txt"),"synthetic navigation");
        bool disabled=false;DependencyPropertyChangedEventHandler enabled=(_,e)=>{if(Equals(e.NewValue,false))disabled=true;};list.IsEnabledChanged+=enabled;
        int oldDelay=SftpClient.RequestDelayForCheck;SftpClient.RequestDelayForCheck=120;
        try{
            await DesktopInput.Click(Find<Button>(panel).Single(b=>Equals(b.Content,L10n.T("刷新"))));await Wait(()=>go.IsEnabled&&list.Items.Cast<RemoteFile>().Any(f=>f.Name=="nested"),"fresh SFTP fixture directory appears");disabled=false;
            for(int repeat=0;repeat<2;repeat++){
                int index=Enumerable.Range(0,list.Items.Count).Single(i=>((RemoteFile)list.Items[i]).Name=="nested");var previous=list.ItemsSource;
                await DesktopInput.DoubleClick(await Row(index));await Wait(()=>!go.IsEnabled,"real directory navigation has an in-flight request");
                var chrome=Find<FrameworkElement>(list).FirstOrDefault(e=>e.GetType().Name=="ListBoxChrome");var overlay=chrome?.GetType().GetProperty("BackgroundOverlay",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(chrome);
                File.AppendAllText(report,"DIAGNOSTIC disabled="+(!list.IsEnabled)+" chrome="+chrome?.GetType().Name+" overlay="+overlay+"\n");
                Verify(list.IsEnabled&&!disabled,"directory navigation keeps file list enabled without disabled-theme transition");Verify(ReferenceEquals(previous,list.ItemsSource)&&list.Items.Count>0,"old directory remains visible until complete replacement arrives");
                await DesktopInput.Click(await Row(0));Verify(list.SelectedIndex==0,"actual row selection remains usable during slow navigation");
                await Wait(()=>go.IsEnabled&&address.Text.EndsWith("/nested")&&list.Items.Cast<RemoteFile>().Any(f=>f.Name=="inside.txt"),"double-click loads actual child directory");
                if(repeat==0)await DesktopInput.Click(up);else{await DesktopInput.DoubleClick(await Row(0));await DesktopInput.Keys(0x08);}await Wait(()=>go.IsEnabled&&address.Text.TrimEnd('/')==root&&list.Items.Cast<RemoteFile>().Any(f=>f.Name=="only-a.txt"),"Up/Backspace returns to actual parent listing");
            }
            async Task Go(string path,bool enter=false){await DesktopInput.Click(address);await DesktopInput.Keys(0x11,0x41);await DesktopInput.Text(path);await Wait(()=>address.Text==path,"path bar receives complete queued keyboard text");if(enter)await DesktopInput.Keys(0x0D);else await DesktopInput.Click(go);await Wait(()=>go.IsEnabled,"path navigation completes");File.AppendAllText(report,"GO requested="+path.Split('/').Last()+" actual="+address.Text.Split('/').Last()+" rows="+list.Items.Count+"\n");}
            await Go(root+"/empty");Verify(list.Items.Count==0&&address.Text.EndsWith("/empty"),"path bar opens real empty directory");string empty=address.Text;
            await Go(root+"/missing-"+Guid.NewGuid().ToString("N"));Verify(list.Items.Count==0&&address.Text==empty,"failed navigation retains current directory and matching address");
            await Go(root,true);int fileIndex=Enumerable.Range(0,list.Items.Count).Single(i=>((RemoteFile)list.Items[i]).Name=="only-a.txt");await DesktopInput.DoubleClick(await Row(fileIndex));await DesktopInput.Keys(0x74);await Wait(()=>!go.IsEnabled,"F5 begins a real SFTP request");await Wait(()=>go.IsEnabled&&address.Text.TrimEnd('/')==root&&list.Items.Cast<RemoteFile>().Any(f=>f.Name=="only-a.txt"),"F5 refresh keeps actual current listing");
            Verify(!disabled,"all directory routes avoid disabling the list");File.AppendAllText(report,"PASS SFTP navigation walkthrough complete "+state+"\n");
        }finally{SftpClient.RequestDelayForCheck=oldDelay;list.IsEnabledChanged-=enabled;}
    }
}
