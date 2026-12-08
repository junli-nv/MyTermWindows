using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
namespace MyTerm.Windows;

internal sealed class SftpPanel : UserControl, IDisposable
{
    private readonly ServerProfile profile;
    private readonly Func<Task<string?>>? terminalDirectory;
    private readonly TextBox address=new(){Text=".",MinWidth=180};
    private readonly ListView files=new(){SelectionMode=SelectionMode.Extended,BorderThickness=new Thickness(0)};
    private readonly TextBlock status=new(){Text="点击连接 SFTP。使用与 SSH 相同的配置和已保存密码。",TextWrapping=TextWrapping.Wrap};
    private readonly ProgressBar progress=new(){Height=4,Minimum=0,Maximum=100,Margin=new Thickness(0,0,0,10)};
    private readonly Button connect=new(){Content="连接 SFTP"},cancel=new(){Content="停止",IsEnabled=false};
    private readonly List<Control> actions=[];
    private readonly ContextMenu fileMenu=new();
    private MenuItem downloadAction=null!,renameAction=null!,deleteAction=null!;
    private CancellationTokenSource? operation;
    private SftpClient? client;
    private string current=".";
    private bool closed;
    private int transferItems;
    private bool? overwriteAll;
    public SftpPanel(ServerProfile profile,string sessionTitle,Func<Task<string?>>? terminalDirectory=null)
    {
        this.profile=profile with{};this.terminalDirectory=terminalDirectory;
        SetResourceReference(BackgroundProperty,"PanelBrush");files.SetResourceReference(StyleProperty,"SftpFileList");
        SessionTitle=sessionTitle;L10n.Exclude(sessionHeading);L10n.Exclude(endpointHeading);endpointHeading.Text=profile.Endpoint;endpointHeading.ToolTip=profile.Endpoint;
        var root=new DockPanel{Margin=new Thickness(10)};Content=root;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var identity=new StackPanel{Margin=new Thickness(0,0,0,10)};top.Children.Add(identity);
        identity.Children.Add(new TextBlock{Text="SSH 标签",FontSize=11});identity.Children.Add(sessionHeading);identity.Children.Add(endpointHeading);
        var connectActions=new WrapPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,10)};top.Children.Add(connectActions);connectActions.Children.Add(connect);cancel.Margin=new Thickness(8,0,0,0);connectActions.Children.Add(cancel);
        var path=new DockPanel{Margin=new Thickness(0,0,0,12)};top.Children.Add(path);
        var up=Action("上级",()=>Navigate(ParentPath(current)));DockPanel.SetDock(up,Dock.Left);path.Children.Add(up);
        var go=Action("前往",()=>Navigate(address.Text));go.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(go,Dock.Right);path.Children.Add(go);address.Margin=new Thickness(8,0,0,0);path.Children.Add(address);
        address.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){e.Handled=true;Navigate(address.Text);}};
        Menu("上传文件…",Upload,"sftpUpload");Menu("上传文件夹…",UploadDirectory,"sftpUploadFolder");fileMenu.Items.Add(new Separator());
        downloadAction=Menu("下载 / 续传…",Download,"sftpDownload");Menu("新建文件夹…",Mkdir,"sftpNewFolder");renameAction=Menu("重命名…",Rename,"sftpRename");renameAction.InputGestureText="F2";deleteAction=Menu("删除…",Delete,"sftpDelete");deleteAction.InputGestureText="Del";fileMenu.Items.Add(new Separator());
        if(terminalDirectory!=null)Menu("转到终端目录",RequestTerminalDirectory,"terminalDirectoryButton");Menu("刷新",()=>Navigate(current),"sftpRefresh").InputGestureText="F5";
        files.ContextMenu=fileMenu;files.ContextMenuOpening+=(_,_)=>{fileMenu.PlacementTarget=files;fileMenu.Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint;};fileMenu.Opened+=(_,_)=>UpdateActions();files.SelectionChanged+=(_,_)=>UpdateActions();
        files.PreviewMouseRightButtonDown+=(_,e)=>{if(ItemsControl.ContainerFromElement(files,e.OriginalSource as DependencyObject) is ListViewItem row){if(!row.IsSelected){files.SelectedItems.Clear();row.IsSelected=true;}}else files.SelectedItems.Clear();};
        var more=new Button{Name="sftpMore",Content="更多操作…",Margin=new Thickness(8,0,0,0)};connectActions.Children.Add(more);more.Click+=(_,_)=>{UpdateActions();fileMenu.PlacementTarget=more;fileMenu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;fileMenu.IsOpen=true;};
        var footer=new StackPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);footer.Children.Add(progress);footer.Children.Add(status);
        var columns=new GridView();columns.Columns.Add(new GridViewColumn{Header="名称",Width=180,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(RemoteFile.Name))});columns.Columns.Add(new GridViewColumn{Header="类型",Width=65,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(RemoteFile.Kind))});columns.Columns.Add(new GridViewColumn{Header="大小（字节）",Width=100,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(RemoteFile.SizeText))});columns.Columns.Add(new GridViewColumn{Header="修改时间",Width=145,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(RemoteFile.ModifiedText))});files.View=columns;
        var border=new Border{Child=files,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(3)};border.SetResourceReference(Border.BorderBrushProperty,"BorderBrush");border.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");root.Children.Add(border);
        files.MouseDoubleClick+=(_,_)=>{if(files.SelectedItem is RemoteFile entry&&(entry.IsDirectory||entry.IsLink))Navigate(SftpClient.Join(current,entry.Name));};
        files.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.F5){Navigate(current);e.Handled=true;}else if(e.Key==Key.Back){Navigate(ParentPath(current));e.Handled=true;}else if(e.Key==Key.Delete){Delete();e.Handled=true;}else if(e.Key==Key.F2){Rename();e.Handled=true;}};
        connect.Name="sftpConnect";address.Name="sftpAddress";files.Name="sftpFiles";
        connect.Click+=(_,_)=>{if(client!=null){client.Dispose();client=null;status.Text="SFTP 已断开，SSH 终端保持运行。";UpdateActions();return;}Run(async ct=>{client=await SftpClient.Connect(this.profile,OwnerWindow,ct);await Load(await GetTerminalDirectory()??address.Text,ct);});};
        cancel.Click+=(_,_)=>{operation?.Cancel();client?.Dispose();client=null;};
        UpdateActions();
    }
    private readonly TextBlock sessionHeading=new(){FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)};
    private readonly TextBlock endpointHeading=new(){TextWrapping=TextWrapping.Wrap};
    private Window OwnerWindow=>Window.GetWindow(this)??throw new InvalidOperationException("SFTP panel is not attached to a window");
    internal string SessionTitle {get=>sessionHeading.Text;set{sessionHeading.Text=value;sessionHeading.ToolTip=value;}}
    internal string Endpoint=>profile.Endpoint;
    internal int? ConnectionProcessForCheck=>client?.ProcessIdForCheck;
    internal bool IsBusy=>operation!=null;
    internal bool IsDisposedForCheck=>closed;
    internal ContextMenu FileMenuForCheck=>fileMenu;
    public void Dispose(){if(closed)return;closed=true;fileMenu.IsOpen=false;operation?.Cancel();client?.Dispose();client=null;}
    private async Task<string?> GetTerminalDirectory(){var path=terminalDirectory==null?null:await terminalDirectory();return path!=null&&path.StartsWith('/')&&!path.Any(char.IsControl)?path:null;}
    public async void RequestTerminalDirectory(){
        if(operation!=null||closed)return;
        try{var path=await GetTerminalDirectory();if(path==null){status.Text="终端尚未报告目录；Shell 需支持 OSC 7，可使用路径栏手动导航。";return;}if(client==null){address.Text=path;return;}Navigate(path);}
        catch(Exception ex){status.Text=ex.Message;}
    }
    private MenuItem Menu(string title,Action action,string name){var item=new MenuItem{Header=title,Name=name};item.Click+=(_,_)=>action();actions.Add(item);fileMenu.Items.Add(item);return item;}
    private Button Action(string title,Action action){var button=new Button{Content=title};button.Click+=(_,_)=>action();actions.Add(button);return button;}
    private void UpdateActions(){bool busy=operation!=null;connect.Content=client==null?"连接 SFTP":"断开 SFTP";connect.IsEnabled=!busy;cancel.IsEnabled=busy;foreach(var action in actions)action.IsEnabled=!busy&&(client!=null||action.Name=="terminalDirectoryButton");address.IsEnabled=!busy;files.IsEnabled=client!=null;downloadAction.IsEnabled&=files.SelectedItems.Count>0;renameAction.IsEnabled&=files.SelectedItems.Count==1;deleteAction.IsEnabled&=files.SelectedItems.Count>0;}
    private async void Run(Func<CancellationToken,Task> action,bool deleting=false)
    {
        if(operation!=null||closed)return;operation=new();transferItems=0;overwriteAll=null;UpdateActions();progress.IsIndeterminate=true;status.Text="正在处理…";
        try{await action(operation.Token);if(!closed)status.Text="完成 · "+current;}
        catch(OperationCanceledException){address.Text=current;status.Text=deleting?"删除已停止；已删除的项目无法恢复。重新连接并刷新后查看剩余内容。":"已停止；可重新连接 SFTP。临时文件已保留；重新选择相同源和目标可续传。SSH 终端保持运行。";}
        catch(Exception ex){address.Text=current;if(ex is SftpDeleteException deletion)L10n.SetUserText(status,"删除未全部完成：已删除 {0} / {1} 项。{2}",deletion.Completed,deletion.Total,deletion.Message);else status.Text=ex.Message;var cause=ex is SftpDeleteException?ex.InnerException!:ex;if(cause is IOException and not SftpException and not SftpTransferException||cause is SftpException protocol&&protocol.Code is 5 or 6 or 7){client?.Dispose();client=null;}}
        finally{operation.Dispose();operation=null;progress.IsIndeterminate=false;progress.Value=0;UpdateActions();}
    }
    // Keep the last complete listing while awaiting the server. Commit the path
    // and replacement rows together on the UI thread, including empty folders.
    private async Task Load(string path,CancellationToken token){if(client==null)throw new IOException("请先连接 SFTP。");var canonical=await client.RealPath(path,token);var entries=await client.List(canonical,token);token.ThrowIfCancellationRequested();if(closed)return;current=canonical;address.Text=current;files.ItemsSource=entries;}
    private void Navigate(string path){if(client!=null)Run(ct=>Load(path,ct));}
    private static string ParentPath(string path){int slash=path.TrimEnd('/').LastIndexOf('/');return slash<=0?"/":path[..slash];}
    private bool Overwrite(string path){if(overwriteAll is bool answer)return answer;var dialog=new TransferConflictWindow(path){Owner=OwnerWindow};dialog.ShowDialog();switch(dialog.Choice){case TransferConflict.Overwrite:return true;case TransferConflict.Skip:return false;case TransferConflict.OverwriteAll:overwriteAll=true;return true;case TransferConflict.SkipAll:overwriteAll=false;return false;default:throw new OperationCanceledException();}}
    private IProgress<(ulong Done,ulong Total)> Reporter(string name){var clock=System.Diagnostics.Stopwatch.StartNew();ulong? baseline=null;return new Progress<(ulong Done,ulong Total)>(value=>{baseline??=value.Done;progress.IsIndeterminate=value.Total==0;progress.Value=value.Total>0?Math.Min(100,100d*value.Done/value.Total):0;double rate=(value.Done-baseline.Value)/Math.Max(.05,clock.Elapsed.TotalSeconds);L10n.SetUserText(status,"{0} · {1} / {2} 字节 · {3} KiB/s",name,value.Done.ToString("N0"),value.Total.ToString("N0"),(rate/1024).ToString("N1"));});}
    private void Upload()
    {
        var picker=new OpenFileDialog{Title=L10n.T("上传文件"),Multiselect=true};if(picker.ShowDialog(OwnerWindow)!=true)return;
        Run(async ct=>{foreach(var local in picker.FileNames)await UploadTree(local,SftpClient.Join(current,Path.GetFileName(local)),ct,0);await Load(current,ct);});
    }
    private void UploadDirectory(){var picker=new OpenFolderDialog{Title=L10n.T("上传文件夹")};if(picker.ShowDialog(OwnerWindow)!=true)return;var directory=picker.FolderName.TrimEnd(Path.DirectorySeparatorChar);Run(async ct=>{await UploadTree(directory,SftpClient.Join(current,Path.GetFileName(directory)),ct,0);await Load(current,ct);});}
    private void CheckDepth(int depth){if(depth>128||++transferItems>100000)throw new IOException("目录层级超过 128 或项目超过 100,000 个，请分批传输。");}
    private async Task UploadTree(string local,string remote,CancellationToken ct,int depth)
    {
        ct.ThrowIfCancellationRequested();CheckDepth(depth);var attributes=File.GetAttributes(local);if((attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("不自动上传符号链接或目录联接："+local);
        var existing=await client!.Stat(remote,ct);
        if((attributes&FileAttributes.Directory)!=0){if(existing==null)await client.Mkdir(remote,ct);else if(!existing.IsDirectory||existing.IsLink)throw new IOException("远端同名项目不是普通文件夹："+remote);foreach(var child in Directory.EnumerateFileSystemEntries(local))await UploadTree(child,SftpClient.Join(remote,Path.GetFileName(child)),ct,depth+1);}
        else{if(existing!=null&&(existing.IsDirectory||existing.IsLink))throw new IOException("不能用文件覆盖远端目录或符号链接："+remote);if(existing!=null&&!Overwrite(remote))return;await client.Upload(local,remote,Reporter(Path.GetFileName(local)),ct);}
    }
    private void Download()
    {
        var selected=files.SelectedItems.Cast<RemoteFile>().ToArray();if(selected.Length==0)return;
        if(selected.Any(entry=>entry.IsLink)){status.Text="不自动跟随符号链接下载；请先进入目标目录选择实际文件。";return;}
        string? folder=null,filename=null;
        if(selected.Length==1&&!selected[0].IsDirectory){var picker=new SaveFileDialog{Title=L10n.T("下载文件"),FileName=selected[0].Name,OverwritePrompt=false};if(picker.ShowDialog(OwnerWindow)!=true)return;filename=picker.FileName;}
        else{var picker=new OpenFolderDialog{Title=L10n.T("选择下载目录")};if(picker.ShowDialog(OwnerWindow)!=true)return;folder=picker.FolderName;}
        Run(async ct=>{foreach(var entry in selected){if(folder!=null)ValidateLocalName(entry.Name);await DownloadTree(entry,SftpClient.Join(current,entry.Name),filename??Path.Combine(folder!,entry.Name),ct,0,false);}});
    }
    internal static void ValidateLocalName(string name){if(name is "." or ".."||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.EndsWith('.')||name.EndsWith(' ')||System.Text.RegularExpressions.Regex.IsMatch(name.Split('.')[0],@"\A(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\z",System.Text.RegularExpressions.RegexOptions.IgnoreCase))throw new IOException("此远端名称不能用于 Windows 文件："+name);}
    private async Task DownloadTree(RemoteFile entry,string remote,string local,CancellationToken ct,int depth,bool overwriteApproved=false)
    {
        ct.ThrowIfCancellationRequested();CheckDepth(depth);if(entry.IsLink)throw new IOException("不自动跟随远端符号链接："+remote);
        if((File.Exists(local)||Directory.Exists(local))&&(File.GetAttributes(local)&FileAttributes.ReparsePoint)!=0)throw new IOException("下载目标不能是符号链接或目录联接："+local);
        if(entry.IsDirectory){if(File.Exists(local))throw new IOException("本地同名项目不是文件夹："+local);Directory.CreateDirectory(local);foreach(var child in await client!.List(remote,ct)){ValidateLocalName(child.Name);await DownloadTree(child,SftpClient.Join(remote,child.Name),Path.Combine(local,child.Name),ct,depth+1);}}
        else{if(!overwriteApproved&&File.Exists(local)&&!Overwrite(local))return;await client!.Download(remote,local,entry.Size??0,Reporter(entry.Name),ct);}
    }
    private void Mkdir(){var dialog=new RenameTabWindow("新建文件夹","新建文件夹","文件夹名称"){Owner=OwnerWindow};if(dialog.ShowDialog()==true)Run(async ct=>{await client!.Mkdir(SftpClient.Join(current,dialog.TabTitle),ct);await Load(current,ct);});}
    private void Rename(){if(files.SelectedItem is not RemoteFile entry)return;var dialog=new RenameTabWindow(entry.Name,"重命名远端文件","名称"){Owner=OwnerWindow};if(dialog.ShowDialog()==true)Run(async ct=>{await client!.Rename(SftpClient.Join(current,entry.Name),SftpClient.Join(current,dialog.TabTitle),ct);await Load(current,ct);});}
    private void Delete(){
        if(operation!=null||client==null||closed)return;var selected=files.SelectedItems.Cast<RemoteFile>().ToArray();if(selected.Length==0)return;
        string parent=current;var paths=selected.Select(entry=>SftpClient.Join(parent,entry.Name)).ToArray();
        var warning=string.Format(L10n.T("删除选中的 {0} 个远端项目？文件夹及其全部内容将被永久删除，无法撤销。符号链接只删除链接本身。"),selected.Length)+"\n\n"+profile.Endpoint+"\n"+string.Join("\n",selected.Take(8).Select(p=>p.Name))+(selected.Length>8?"\n…":"");
        if(AppDialog.Show(OwnerWindow,warning,"删除远端文件",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        Run(async ct=>{
            var active=client!;var reporter=new Progress<SftpDeleteProgress>(p=>{if(closed||operation==null||operation.Token!=ct)return;progress.IsIndeterminate=p.Scanning;if(!p.Scanning){progress.Value=p.Total==0?0:100d*p.Completed/p.Total;L10n.SetUserText(status,"正在删除 {0} / {1} 项…",p.Completed,p.Total);}else status.Text="正在扫描待删除项目…";});
            try{await active.DeleteTrees(paths,reporter,ct);}catch{if(!ct.IsCancellationRequested&&!closed)try{await Load(parent,ct);}catch{}throw;}
            await Load(parent,ct);
        },deleting:true);
    }
}
