using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace MyTerm.Windows;

internal sealed class CodexConnectionWindow : Window
{
    private readonly TextBox executable=new(),directory=new(),host=new(),port=new(),username=new();
    private readonly PasswordBox password=new();
    private readonly ComboBox mode=new(){ItemsSource=new[]{"继承启动环境","HTTP","SOCKS5"}};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,14,0,0)};
    private readonly CancellationTokenSource lifetime=new();
    private bool clearPassword;
    public CodexConnectionWindow(Func<string,bool> launch)
    {
        Title="Codex 配置";Width=620;Height=730;MinHeight=550;MinWidth=500;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new StackPanel{Margin=new Thickness(24)};
        Content=new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        root.Children.Add(new TextBlock{Text="Codex CLI 与代理",FontSize=21,FontWeight=FontWeights.SemiBold});
        Field(root,"Codex 可执行文件路径（留空自动检测）",executable);
        Button(root,"选择 codex.exe…",()=>{var picker=new OpenFileDialog{Filter="Codex CLI|codex.exe|可执行文件|*.exe"};if(picker.ShowDialog(this)==true)executable.Text=picker.FileName;});
        Field(root,"本地工作目录",directory);
        Button(root,"选择目录…",()=>{var picker=new OpenFolderDialog();if(picker.ShowDialog(this)==true)directory.Text=picker.FolderName;});
        Field(root,"代理方式",mode);var proxyFields=new StackPanel();root.Children.Add(proxyFields);
        Field(proxyFields,"代理地址",host);Field(proxyFields,"代理端口",port);Field(proxyFields,"代理用户名（可选）",username);Field(proxyFields,"代理密码（留空沿用已保存密码）",password);
        mode.SelectionChanged+=(_,_)=>proxyFields.IsEnabled=mode.SelectedIndex!=0;
        var test=Button(root,"测试代理 HTTPS 连接",()=>{});
        test.Click+=async(_,_)=>{
            test.IsEnabled=false;
            try{status.Text="正在测试代理 HTTPS 连接…";await CodexProxy.TestHttps(ReadDraft(),lifetime.Token);status.Text="代理 HTTPS 连接成功；Codex 登录和模型请求请在 Codex 标签中验证。";}
            catch(OperationCanceledException){status.Text="代理测试已取消。";}
            catch(Exception ex){status.Text="代理测试失败："+CodexProxy.SafeDiagnostic(ex.Message);}
            finally{test.IsEnabled=true;}
        };
        Button(root,"清除代理密码",()=>{clearPassword=true;password.Clear();status.Text="密码将在保存连接设置时清除。";});
        root.Children.Add(new TextBlock{Text="代理仅用于 MyTerm 启动的 Codex，与 SSH 代理独立。自定义代理替换该进程的代理环境变量，不主动回退直连。密码由 Windows 当前用户加密保存。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,4)});
        Button(root,"保存连接设置",()=>Save());
        var login=Button(root,"检查登录状态",()=>{});
        login.Click+=async(_,_)=>{
            login.IsEnabled=false;
            try{
                var path=CodexIntegration.ResolveExecutable(executable.Text.Trim());
                using var process=new Process{StartInfo=new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}};
                foreach(var arg in new[]{"-c","cli_auth_credentials_store=\"file\"","login","status"})process.StartInfo.ArgumentList.Add(arg);
                process.Start();var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);deadline.CancelAfter(TimeSpan.FromSeconds(10));
                try{await process.WaitForExitAsync(deadline.Token);}catch{if(!process.HasExited)process.Kill(true);throw;}
                await Task.WhenAll(output,error);
                status.Text=process.ExitCode==0?"已登录（检测到本地登录凭据；未验证服务端状态）":"未找到可用登录信息，请在 Codex 标签中登录。";
            }catch(Exception ex){status.Text="无法检查登录状态："+ex.Message;}
            finally{login.IsEnabled=true;}
        };
        Button(root,"登录 Codex",()=>{if(Save()&&launch("login"))Close();});
        Button(root,"启动本地 Codex",()=>{if(Save()&&launch("new"))Close();});
        Button(root,"恢复已有 Codex 对话",()=>{if(Save()&&launch("resume"))Close();});
        root.Children.Add(status);
        var settings=SettingsStore.Current;
        executable.Text=settings.CodexExecutable;directory.Text=CodexIntegration.WorkingDirectory;host.Text=settings.CodexProxyHost;port.Text=settings.CodexProxyPort==0?"":settings.CodexProxyPort.ToString();username.Text=settings.CodexProxyUsername;mode.SelectedIndex=(int)settings.CodexProxyMode;
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
        Closed+=(_,_)=>{lifetime.Cancel();password.Clear();};
    }
    private static void Field(Panel parent,string label,Control control){parent.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,13,0,5)});parent.Children.Add(control);}
    private static Button Button(Panel parent,string text,Action action){var button=new Button{Content=text,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,8,0,0)};button.Click+=(_,_)=>action();parent.Children.Add(button);return button;}
    private AppSettings ReadDraft()
    {
        int.TryParse(port.Text,out var number);
        var current=SettingsStore.Current;
        var encrypted=password.Password.Length>0?CodexProxy.Protect(password.Password):clearPassword?"":current.CodexProxyPasswordProtected;
        var value=current with{CodexExecutable=executable.Text.Trim(),CodexDirectory=directory.Text.Trim(),CodexProxyMode=(CodexProxyMode)mode.SelectedIndex,CodexProxyHost=host.Text.Trim(),CodexProxyPort=number,CodexProxyUsername=username.Text,CodexProxyPasswordProtected=encrypted};
        value.Validate();return value;
    }
    private bool Save(){try{var draft=ReadDraft();CodexIntegration.ResolveExecutable(draft.CodexExecutable);SettingsStore.Save(draft);password.Clear();clearPassword=false;status.Text="连接设置已保存，下次启动 Codex 或发送侧栏消息时生效。";return true;}catch(Exception ex){status.Text=ex.Message;return false;}}
}
