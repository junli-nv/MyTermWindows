using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace MyTerm.Windows;

internal sealed class SshKeyPermissionWindow : Window
{
    private readonly TextBox path=new(),details=new(){IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)};
    private readonly Button repair=new(){Content="修复为仅当前账户可访问",IsEnabled=false};
    private string? inspected;
    public SshKeyPermissionWindow(string? initialPath=null)
    {
        Title=L10n.T("SSH 私钥权限");Width=850;Height=590;MinWidth=650;MinHeight=420;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(22)};Content=root;
        var header=new StackPanel{Margin=new Thickness(0,0,0,15)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);header.Children.Add(new TextBlock{Text="检查与修复私钥权限",FontSize=22});header.Children.Add(new TextBlock{Text="用于处理 OpenSSH 的 UNPROTECTED PRIVATE KEY FILE / bad permissions。检查不会修改权限，也不会显示私钥正文。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,12)});
        var row=new DockPanel();header.Children.Add(row);var browse=new Button{Content="选择私钥…",Margin=new Thickness(8,0,0,0)};DockPanel.SetDock(browse,Dock.Right);row.Children.Add(browse);row.Children.Add(path);
        var footer=new StackPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);footer.Children.Add(status);var actions=new WrapPanel{Margin=new Thickness(0,12,0,0)};footer.Children.Add(actions);var inspect=new Button{Content="检查权限",Margin=new Thickness(0,0,8,0)};actions.Children.Add(inspect);actions.Children.Add(repair);var close=new Button{Content="关闭窗口",IsCancel=true,Margin=new Thickness(8,0,0,0)};actions.Children.Add(close);root.Children.Add(details);
        path.TextChanged+=(_,_)=>{repair.IsEnabled=false;inspected=null;};inspect.Click+=(_,_)=>Inspect();browse.Click+=(_,_)=>{var picker=new OpenFileDialog{Title=L10n.T("选择 SSH 私钥"),InitialDirectory=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh")};if(picker.ShowDialog(this)==true){path.Text=picker.FileName;Inspect();}};
        repair.Click+=(_,_)=>{
            if(inspected==null)return;
            if(AppDialog.Show(this,L10n.T("将关闭所选私钥的权限继承，并将所有者和访问权限设为当前 Windows 账户。不会修改私钥内容；原 ACL 会先备份。")+"\n\n"+inspected,"修复私钥权限",MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
            try{var backup=SshKeyPermissions.Repair(inspected);Inspect();status.Text=L10n.T("权限已修复，原 ACL 备份：")+backup;}catch(Exception ex){ShowError(ex);}
        };
        if(!Environment.GetCommandLineArgs().Contains("--smoke-test"))initialPath??=new[]{"id_ecdsa","id_ed25519","id_rsa"}.Select(name=>System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh",name)).FirstOrDefault(File.Exists);
        if(initialPath!=null)path.Text=initialPath;
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);Loaded+=(_,_)=>{if(path.Text.Length>0)Inspect();};
    }
    private void Inspect(){try{var result=SshKeyPermissions.Inspect(path.Text);inspected=result.Path;details.Text=result.Details;repair.IsEnabled=!result.Recommended;status.Text=result.Recommended?L10n.T("符合推荐权限：仅当前账户可访问。"):L10n.T("建议收紧权限。修复前可先查看上方所有者和访问规则。");}catch(Exception ex){inspected=null;repair.IsEnabled=false;ShowError(ex);}}
    private void ShowError(Exception ex){status.Text=ex is UnauthorizedAccessException?L10n.T("权限不足。请使用文件所有者账户运行，或由管理员修复此私钥。"):ex.Message;}
}
