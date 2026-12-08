using System.Collections.ObjectModel;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace MyTerm.Windows;

public sealed class ValueList<T> : List<T>,IEquatable<ValueList<T>>
{
    public ValueList(){}
    public ValueList(IEnumerable<T> items):base(items){}
    public bool Equals(ValueList<T>? other)=>other!=null&&this.SequenceEqual(other);
    public override bool Equals(object? other)=>other is ValueList<T> values&&Equals(values);
    public override int GetHashCode(){var hash=new HashCode();foreach(var item in this)hash.Add(item);return hash.ToHashCode();}
}
public sealed record JumpServer
{
    public Guid Id{get;init;}=Guid.NewGuid();
    public string Name{get;init;}="";
    public string Host{get;init;}="";
    public string User{get;init;}="";
    public int Port{get;init;}
    public string KeyFile{get;init;}="";
    public string ConfigFile{get;init;}="";
    public AuthenticationMode Authentication{get;init;}
    public ServerProfile ToProfile()=>new(){Id=Id,Name=Name,Host=Host,User=User,Port=Port,KeyFile=KeyFile,ConfigFile=ConfigFile,Authentication=Authentication};
    public static JumpServer From(ServerProfile profile)=>new(){Id=profile.Id,Name=profile.Name,Host=profile.Host,User=profile.User,Port=profile.Port,KeyFile=profile.KeyFile,ConfigFile=profile.ConfigFile,Authentication=profile.Authentication};
    public override string ToString()=>(Name.Length>0?Name+" · ":"")+(User.Length>0?User+"@":"")+Host+(Port>0?":"+Port:"");
}
internal static class JumpLibrary
{
    public static string PathName=>Path.Combine(ProfileStore.DirectoryPath,"jumps.json");
    public static List<ServerProfile> Load()=>ProfileStore.Load(PathName);
    public static void Save(IEnumerable<ServerProfile> profiles){var values=profiles.ToList();if(values.Any(profile=>profile.DetailedJumps.Count>0||profile.JumpHost.Length>0))throw new ArgumentException("跳板机库保存单台主机；连接顺序请在目标连接中配置。");ProfileStore.Save(values,PathName);}
}
internal sealed class JumpManagerWindow : Window
{
    private readonly ListBox list=new();
    private readonly ObservableCollection<ServerProfile> items=[];
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};
    public JumpManagerWindow()
    {
        Title=L10n.T("跳板机管理");Width=740;Height=540;MinWidth=620;MinHeight=420;WindowStartupLocation=WindowStartupLocation.CenterOwner;var root=new DockPanel{Margin=new Thickness(24)};Content=root;
        var heading=new StackPanel{Margin=new Thickness(0,0,0,18)};DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);heading.Children.Add(new TextBlock{Text="跳板机管理",FontSize=23,FontWeight=FontWeights.SemiBold});heading.Children.Add(new TextBlock{Text="集中保存跳板机的主机、账号、认证方式和密钥路径。在目标连接中添加并排列跳板机。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
        var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);var buttons=new WrapPanel{Margin=new Thickness(0,16,0,12)};bottom.Children.Add(buttons);bottom.Children.Add(status);ManagementActions.AddDone(this,bottom);
        Add(buttons,"新建跳板机…",()=>Edit(null));Add(buttons,"编辑…",()=>{if(list.SelectedItem is ServerProfile profile)Edit(profile);});Add(buttons,"删除…",()=>{if(list.SelectedItem is ServerProfile profile&&AppDialog.Show(this,"删除跳板机库记录？已保存的目标连接保留其配置快照。","跳板机管理",MessageBoxButton.YesNo)==MessageBoxResult.Yes){JumpLibrary.Save(items.Where(item=>item.Id!=profile.Id));SshCredentialStore.Default.DeleteProfile(profile.Id);Refresh();}});Add(buttons,"刷新",Refresh);Add(buttons,"测试连接…",()=>{if(list.SelectedItem is ServerProfile selected)new SshConnectionTestWindow(selected){Owner=this}.ShowDialog();});
        list.ItemsSource=items;list.DisplayMemberPath=nameof(ServerProfile.DisplayName);list.MouseDoubleClick+=(_,_)=>{if(list.SelectedItem is ServerProfile profile)Edit(profile);};root.Children.Add(list);SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);Refresh();
    }
    private void Add(Panel panel,string title,Action action){var button=new Button{Content=title,Margin=new Thickness(0,0,8,0)};button.Click+=(_,_)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};panel.Children.Add(button);}
    private void Refresh(){try{items.Clear();foreach(var profile in JumpLibrary.Load())items.Add(profile);status.Text=items.Count+" 台跳板机";}catch(Exception ex){status.Text=ex.Message;}}
    private async void Edit(ServerProfile? original)
    {
        var dialog=new ProfileDialog(original,false,hopOnly:true){Owner=this};if(dialog.ShowDialog()!=true)return;
        try{var profile=dialog.Result!;var candidate=items.Where(item=>item.Id!=profile.Id).Append(profile).ToList();JumpLibrary.Save(candidate);await dialog.SaveHopCredentials();if(dialog.ClearSavedPassword)SshCredentialStore.Default.DeleteProfile(profile.Id);if(dialog.PasswordToSave.Length>0){var identity=await SshIdentity.Resolve(profile);SshCredentialStore.Default.Save(identity.Scope(profile)+":password",profile.Id,profile.DisplayName,profile.Endpoint,dialog.PasswordToSave);}Refresh();status.Text="跳板机已保存。点击完成返回连接配置。";}catch(Exception ex){status.Text=ex.Message;}
    }
}

internal sealed record ManagedSshKey(string Name,string Path,string References);
internal sealed class SshKeyWindow : Window
{
    private readonly ListView keys=new();private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};
    private static string DirectoryPath=>Path.Combine(ProfileStore.DirectoryPath,"Keys");
    public SshKeyWindow()
    {
        Title=L10n.T("SSH 密钥管理");Width=860;Height=560;MinWidth=700;MinHeight=420;WindowStartupLocation=WindowStartupLocation.CenterOwner;var root=new DockPanel{Margin=new Thickness(24)};Content=root;
        var top=new StackPanel{Margin=new Thickness(0,0,0,18)};DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);top.Children.Add(new TextBlock{Text="SSH 密钥管理",FontSize=23,FontWeight=FontWeights.SemiBold});top.Children.Add(new TextBlock{Text="导入会复制 OpenSSH / PEM 私钥及同名 .pub 文件，保留原文件和原有口令。也可直接在连接中选择 ~/.ssh 的原文件。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);var buttons=new WrapPanel{Margin=new Thickness(0,16,0,12)};footer.Children.Add(buttons);footer.Children.Add(status);ManagementActions.AddDone(this,footer);
        void Add(string title,Action action){var button=new Button{Content=title,Name=title switch{"查看公钥"=>"viewPublicKey","检查 / 修复权限…"=>"keyPermissions",_=>""},Margin=new Thickness(0,0,8,0)};button.Click+=(_,_)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};buttons.Children.Add(button);}
        Add("导入私钥…",Import);Add("查看公钥",()=>{if(keys.SelectedItem is ManagedSshKey key){var text=File.ReadAllText(key.Path+".pub");ManagementActions.Text(this,key.Name+" · "+L10n.T("公钥"),text,700,350).ShowDialog();}});
        Add("检查 / 修复权限…",()=>new SshKeyPermissionWindow((keys.SelectedItem as ManagedSshKey)?.Path){Owner=this}.ShowDialog());Add("复制公钥",async()=>{try{if(keys.SelectedItem is ManagedSshKey key){await ClipboardAccess.SetText(File.ReadAllText(key.Path+".pub"));status.Text="公钥已复制。";}}catch(Exception ex){status.Text=ex.Message;}});Add("删除…",Delete);Add("刷新",Refresh);
        var columns=new GridView();columns.Columns.Add(new GridViewColumn{Header="名称",Width=190,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(ManagedSshKey.Name))});columns.Columns.Add(new GridViewColumn{Header="路径",Width=380,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(ManagedSshKey.Path))});columns.Columns.Add(new GridViewColumn{Header="关联会话",Width=190,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(ManagedSshKey.References))});keys.View=columns;root.Children.Add(keys);SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);Refresh();
    }
    private static IReadOnlyList<ServerProfile> Profiles()=>ProfileStore.Load().Concat(JumpLibrary.Load()).Concat(Application.Current?.MainWindow is MainWindow main?main.OpenProfiles:[]).ToArray();
    private static string References(string path)=>string.Join(", ",Profiles().Where(profile=>Same(profile.KeyFile,path)||profile.DetailedJumps.Any(jump=>Same(jump.KeyFile,path))).Select(profile=>profile.DisplayName));
    private static bool Same(string candidate,string path)=>candidate.Length>0&&Path.GetFullPath(ServerProfile.ExpandPath(candidate)).Equals(path,StringComparison.OrdinalIgnoreCase);
    private void Refresh(){try{keys.ItemsSource=Directory.Exists(DirectoryPath)?Directory.GetFiles(DirectoryPath).Where(path=>!path.EndsWith(".pub",StringComparison.OrdinalIgnoreCase)).Select(path=>new ManagedSshKey(Path.GetFileName(path),path,References(path))).ToArray():[];status.Text="私钥正文不会在界面显示，也不会包含在连接导出中。";}catch(Exception ex){status.Text=ex.Message;}}
    private void Import()
    {
        var picker=new OpenFileDialog{Title=L10n.T("导入 SSH 私钥")};if(picker.ShowDialog(this)!=true)return;if(new FileInfo(picker.FileName).Length>1048576)throw new IOException("密钥文件不能超过 1 MiB。");if((File.GetAttributes(picker.FileName)&FileAttributes.ReparsePoint)!=0)throw new IOException("不导入符号链接密钥。");
        using(var input=File.OpenRead(picker.FileName)){var header=new byte[Math.Min(512,(int)input.Length)];input.ReadExactly(header);var line=Encoding.UTF8.GetString(header).TrimStart('\uFEFF').Split('\n')[0].Trim();if(!line.StartsWith("-----BEGIN ",StringComparison.Ordinal)||!line.EndsWith("PRIVATE KEY-----",StringComparison.Ordinal))throw new IOException("请选择 OpenSSH 或 PEM 格式的私钥文件。");}
        Directory.CreateDirectory(DirectoryPath);if((File.GetAttributes(DirectoryPath)&FileAttributes.ReparsePoint)!=0)throw new IOException("密钥目录不能是符号链接。");var sid=WindowsIdentity.GetCurrent().User!;var acl=new DirectorySecurity();acl.SetOwner(sid);acl.SetAccessRuleProtection(true,false);acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));new DirectoryInfo(DirectoryPath).SetAccessControl(acl);
        var target=Path.Combine(DirectoryPath,Guid.NewGuid().ToString("N")[..8]+"-"+Path.GetFileName(picker.FileName));using(var input=File.OpenRead(picker.FileName))using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);SshKeyPermissions.ProtectImportedFile(target);if(File.Exists(picker.FileName+".pub"))File.Copy(picker.FileName+".pub",target+".pub",false);Refresh();status.Text="已导入并保护私钥权限。原文件保持不变；点击完成返回。";
    }
    private void Delete(){if(keys.SelectedItem is not ManagedSshKey key)return;var references=References(key.Path);var message="删除应用内密钥副本？原始文件不受影响。"+(references.Length>0?"\n\n"+L10n.T("关联会话")+": "+references:"");if(AppDialog.Show(this,message,"SSH 密钥管理",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;if(References(key.Path)!=references)throw new IOException("密钥关联已变化，请刷新后重试。");if(!Path.GetFullPath(key.Path).StartsWith(Path.GetFullPath(DirectoryPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("密钥路径越出应用目录。");File.Delete(key.Path);if(File.Exists(key.Path+".pub"))File.Delete(key.Path+".pub");Refresh();}
}
