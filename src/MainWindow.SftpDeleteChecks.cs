using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    private static IEnumerable<T> SftpVisuals<T>(DependencyObject root)where T:DependencyObject{if(root is T item)yield return item;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var child in SftpVisuals<T>(VisualTreeHelper.GetChild(root,i)))yield return child;}
    private async Task SftpMenu(SftpPanel panel,string name){await DesktopInput.Click(SftpVisuals<Button>(panel).Single(b=>b.Name=="sftpMore"));await DesktopInput.Click(panel.FileMenuForCheck.Items.OfType<MenuItem>().Single(m=>m.Name==name));}
    private async Task CheckSftpDelete(SftpPanel panel,string localRoot,Action<bool,string> check,string state)
    {
        var list=SftpVisuals<ListView>(panel).Single();var connect=SftpVisuals<Button>(panel).Single(b=>b.Name=="sftpConnect");
        string report=Path.Combine(AppContext.BaseDirectory,"sftp-delete-result.txt");
        void Verify(bool ok,string message){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+message+" "+state+"\n");check(ok,message+" "+state);}
        async Task Wait(Func<bool> p,string message){for(int i=0;i<160&&!p();i++)await Task.Delay(50);Verify(p(),message);}
        async Task Select(string name,bool context=true){await DesktopInput.Activate(this);int index=Enumerable.Range(0,list.Items.Count).Single(i=>((RemoteFile)list.Items[i]).Name==name);await Wait(()=>list.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement{IsVisible:true,ActualHeight:>0},"deletion row is visibly available");await DesktopInput.Click((FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(index),context,physical:true);Verify(list.SelectedItems.Count==1&&list.SelectedItem is RemoteFile selected&&selected.Name==name,"right-click unselected row replaces earlier selection instead of adding deletion targets");}
        async Task Answer(MessageBoxResult answer){await Wait(()=>OwnedWindows.OfType<ThemedMessageWindow>().Any(w=>w.IsVisible),"recursive deletion confirmation opens");var dialog=OwnedWindows.OfType<ThemedMessageWindow>().Single(w=>w.IsVisible);Verify(SftpVisuals<TextBlock>(dialog).Any(t=>t.Text.Contains(L10n.T("文件夹及其全部内容将被永久删除，无法撤销。"))),"confirmation explicitly warns about recursive permanent deletion");await DesktopInput.Click(SftpVisuals<Button>(dialog).Single(b=>Equals(b.Tag,answer)));}
        string name="00-delete fixture "+Guid.NewGuid().ToString("N")[..6],target=Path.Combine(localRoot,name);Directory.CreateDirectory(Path.Combine(target,"nested","deep"));File.WriteAllText(Path.Combine(target,"top.txt"),"synthetic top");File.WriteAllText(Path.Combine(target,"nested","deep","内容 😀.txt"),"synthetic nested");Directory.CreateDirectory(Path.Combine(target,"empty"));
        await SftpMenu(panel,"sftpRefresh");await Wait(()=>connect.IsEnabled&&list.Items.Cast<RemoteFile>().Any(f=>f.Name==name),"nonempty deletion fixture listed by real SFTP");
        await Select(name);await DesktopInput.Click(panel.FileMenuForCheck.Items.OfType<MenuItem>().Single(m=>m.Name=="sftpDelete"));await Answer(MessageBoxResult.No);Verify(Directory.Exists(target)&&File.Exists(Path.Combine(target,"nested","deep","内容 😀.txt")),"declining recursive deletion preserves all descendants");
        await Select(name);await DesktopInput.Click(panel.FileMenuForCheck.Items.OfType<MenuItem>().Single(m=>m.Name=="sftpDelete"));await Answer(MessageBoxResult.Yes);await Wait(()=>connect.IsEnabled&&!Directory.Exists(target),"confirmed context deletion removes nested Unicode files and directories");Verify(File.Exists(Path.Combine(localRoot,"only-a.txt")),"recursive deletion preserves unselected sibling file");
        // Cancellation occurs during actual deletion, not merely during confirmation.
        Directory.CreateDirectory(target);for(int i=0;i<3;i++)File.WriteAllText(Path.Combine(target,$"part-{i}.txt"),"synthetic cancellation");await SftpMenu(panel,"sftpRefresh");await Wait(()=>connect.IsEnabled&&list.Items.Cast<RemoteFile>().Any(f=>f.Name==name),"cancellation fixture appears");
        int previous=SftpClient.RequestDelayForCheck;SftpClient.RequestDelayForCheck=100;
        try{
            await Select(name);await DesktopInput.Click(panel.FileMenuForCheck.Items.OfType<MenuItem>().Single(m=>m.Name=="sftpDelete"));await Answer(MessageBoxResult.Yes);
            await Wait(()=>Directory.Exists(target)&&Directory.GetFiles(target).Length<3,"actual deletion begins before cancellation");await DesktopInput.Click(SftpVisuals<Button>(panel).Single(b=>Equals(b.Content,L10n.T("停止"))));await Wait(()=>connect.IsEnabled,"cancelled deletion releases busy state");Verify(Directory.Exists(target)&&Directory.GetFiles(target).Length>0,"cancellation retains remaining contents without claiming rollback");
        }finally{SftpClient.RequestDelayForCheck=previous;}
        await DesktopInput.Click(connect);await Wait(()=>connect.IsEnabled&&list.Items.Cast<RemoteFile>().Any(f=>f.Name==name),"SFTP reconnect after cancellation lists remaining directory");
        await Select(name);await DesktopInput.Click(panel.FileMenuForCheck.Items.OfType<MenuItem>().Single(m=>m.Name=="sftpDelete"));await Answer(MessageBoxResult.Yes);await Wait(()=>connect.IsEnabled&&!Directory.Exists(target),"retry deletes remaining directory after partial cancellation");
        File.AppendAllText(report,"PASS SFTP recursive deletion walkthrough complete "+state+"\n");
    }
}
