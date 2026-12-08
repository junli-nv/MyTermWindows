using System.Windows;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    private double sftpWidth=380;
    private bool refreshingSftp;
    private void OpenSftp()
    {
        if(Current?.Profile==null)return;
        sftpDock.Visibility=sftpSplitter.Visibility=Visibility.Visible;
        sftpColumn.MinWidth=300;sftpColumn.Width=new GridLength(sftpWidth);
        sftpDividerColumn.Width=new GridLength(5);
        RefreshSftpDock();
    }
    private void CloseSftp()
    {
        if(sftpPanels.Values.Any(panel=>panel.IsBusy)&&AppDialog.Show(this,"关闭 SFTP 将停止所有文件操作并断开连接；已删除的内容无法恢复。SSH 终端保持运行。继续？","关闭 SFTP",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        foreach(var panel in sftpPanels.Values){sftpHost.Children.Remove(panel);panel.Dispose();}sftpPanels.Clear();
        sftpWidth=Math.Max(300,sftpColumn.ActualWidth);
        sftpDock.Visibility=sftpSplitter.Visibility=Visibility.Collapsed;
        sftpColumn.MinWidth=0;sftpColumn.Width=new GridLength(0);sftpDividerColumn.Width=new GridLength(0);
        Current?.Pane.FocusTerminal();
    }
    private void RefreshSftpDock()
    {
        if(refreshingSftp||sftpDock.Visibility!=Visibility.Visible)return;
        refreshingSftp=true;
        try{
            var info=Current;
            SftpPanel? active=null;
            if(info is{Profile:not null,PaneClosed:false}){
                if(!sftpPanels.TryGetValue(info.Id,out active)){
                    active=new SftpPanel(info.Profile,info.Title,async()=>await info.Pane.ReadDirectory());
                    sftpPanels.Add(info.Id,active);sftpHost.Children.Add(active);
                }
                active.SessionTitle=info.Title;
            }
            foreach(var panel in sftpPanels.Values)panel.Visibility=ReferenceEquals(panel,active)?Visibility.Visible:Visibility.Collapsed;
            sftpPlaceholder.Visibility=active==null?Visibility.Visible:Visibility.Collapsed;
        }finally{refreshingSftp=false;}
    }
}
