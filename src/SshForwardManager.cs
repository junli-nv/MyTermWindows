using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace MyTerm.Windows;

internal sealed class SshForwardManager : IDisposable
{
    private readonly Window owner;
    private readonly ServerProfile profile;
    private readonly CancellationTokenSource lifetime=new();
    public IReadOnlyList<ForwardRuntime> Rules{get;}
    public SshForwardManager(Window owner,ServerProfile profile){this.owner=owner;this.profile=profile with{Forwards=[]};Rules=profile.Forwards.Distinct().Select(rule=>new ForwardRuntime(owner,this.profile,rule,lifetime.Token)).ToArray();}
    public async Task StartAfterLogin(SshAuthentication main)
    {
        try{while(!main.IsAuthenticated){await Task.Delay(100,lifetime.Token);}foreach(var rule in Rules){lifetime.Token.ThrowIfCancellationRequested();_=rule.Enable();}}
        catch(OperationCanceledException){}
    }
    public void Show(){new ForwardManagerWindow(Rules){Owner=owner}.Show();}
    public void Dispose(){if(lifetime.IsCancellationRequested)return;lifetime.Cancel();foreach(var rule in Rules)rule.Disable();}
}

internal sealed class ForwardRuntime : INotifyPropertyChanged
{
    private readonly Window owner;
    private readonly ServerProfile profile;
    private readonly CancellationToken lifetime;
    private CancellationTokenSource? operation;
    private Process? process;
    private string state="未启用",diagnostic="";
    public PortForward Rule{get;}
    public string Description=>string.Join(' ',Rule.Arguments());
    public string State=>L10n.T(state);
    public string Diagnostic=>diagnostic;
    public event PropertyChangedEventHandler? PropertyChanged;
    public ForwardRuntime(Window owner,ServerProfile profile,PortForward rule,CancellationToken lifetime){this.owner=owner;this.profile=profile with{Forwards=[]};Rule=rule with{};this.lifetime=lifetime;}
    private void Update(string value,string? error=null){state=value;if(error!=null)diagnostic=error;PropertyChanged?.Invoke(this,new(nameof(State)));PropertyChanged?.Invoke(this,new(nameof(Diagnostic)));}
    public async Task Enable()
    {
        if(operation!=null||lifetime.IsCancellationRequested)return;
        var running=CancellationTokenSource.CreateLinkedTokenSource(lifetime);operation=running;SshAuthentication? authentication=null;
        Update("正在启用…","");
        try{
            authentication=await SshAuthentication.Create(profile,owner);running.Token.ThrowIfCancellationRequested();
            var info=new ProcessStartInfo(SshTools.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardErrorEncoding=Encoding.UTF8};
            foreach(var arg in new[]{"-v","-N","-o","ExitOnForwardFailure=yes"}.Concat(Rule.Arguments()).Concat(authentication.OptionsFor(false)).Concat(["--",profile.Host.Trim('[',']')]))info.ArgumentList.Add(arg);
            foreach(var pair in authentication.Environment)info.Environment[pair.Key]=pair.Value;
            using var child=Process.Start(info)??throw new IOException("无法启动端口转发。");using var job=new ChildProcessJob(child);process=child;child.StandardInput.Close();
            using var registration=running.Token.Register(()=>{try{if(!child.HasExited)child.Kill(true);}catch(InvalidOperationException){}catch(Win32Exception){}});
            var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var errors=new StringBuilder();
            async Task Drain(){string? line;while((line=await child.StandardError.ReadLineAsync())!=null){if(errors.Length>8192)errors.Remove(0,errors.Length-4096);errors.AppendLine(line);if(line.Contains("Local forwarding listening on",StringComparison.Ordinal)||line.Contains("remote forward success",StringComparison.Ordinal))ready.TrySetResult();}}
            var drain=Drain();var stdout=child.StandardOutput.ReadToEndAsync();var exit=child.WaitForExitAsync(running.Token);
            var settled=await Task.WhenAny(ready.Task,exit,Task.Delay(TimeSpan.FromSeconds(30),running.Token));running.Token.ThrowIfCancellationRequested();
            if(settled!=ready.Task){if(settled==exit)await drain;throw new IOException(errors.Length>0?errors.ToString():"端口转发启动超时。");}
            Update("已启用",L10n.T("监听已建立，不代表目标服务可达。"));await exit;await Task.WhenAll(drain,stdout);
            Update("转发已停止",errors.ToString());
        }catch(OperationCanceledException){Update(lifetime.IsCancellationRequested?"连接已关闭":"已禁用");}
        catch(Exception ex){Update("启用失败",ex.Message);}
        finally{if(process!=null){try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}catch(Win32Exception){}}process=null;authentication?.Dispose();operation=null;running.Dispose();}
    }
    public void Disable(){operation?.Cancel();}
}

internal sealed class ForwardManagerWindow : Window
{
    public ForwardManagerWindow(IReadOnlyList<ForwardRuntime> rules)
    {
        Title=L10n.T("端口转发管理");Width=920;Height=510;MinWidth=650;MinHeight=360;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(20)};Content=root;
        var header=new TextBlock{Text="当前 SSH 的端口转发",FontSize=21,Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        var note=new TextBlock{Text="独立通道复用此连接的认证配置与跳板/代理。禁用只关闭该规则的通道；主终端保持运行。关闭 SSH 会停止全部规则。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(note,Dock.Top);root.Children.Add(note);
        var list=new ListView{ItemsSource=rules};var columns=new GridView();columns.Columns.Add(new GridViewColumn{Header="规则",Width=470,DisplayMemberBinding=new Binding(nameof(ForwardRuntime.Description))});columns.Columns.Add(new GridViewColumn{Header="状态",Width=160,DisplayMemberBinding=new Binding(nameof(ForwardRuntime.State))});list.View=columns;
        var footer=new StackPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);var actions=new WrapPanel();footer.Children.Add(actions);
        foreach(var item in new[]{("启用 / 重试",(Action)(()=>{if(list.SelectedItem is ForwardRuntime entry)_=entry.Enable();})),("禁用",(Action)(()=>{if(list.SelectedItem is ForwardRuntime entry)entry.Disable();}))}){var button=new Button{Content=item.Item1,Margin=new Thickness(0,0,8,0)};button.Click+=(_,_)=>item.Item2();actions.Children.Add(button);}
        var detail=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MaxHeight=110,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,10,0,0)};footer.Children.Add(detail);ManagementActions.AddDone(this,footer);
        list.SelectionChanged+=(_,_)=>{detail.SetBinding(TextBox.TextProperty,new Binding(nameof(ForwardRuntime.Diagnostic)){Source=list.SelectedItem,Mode=BindingMode.OneWay});};root.Children.Add(list);if(rules.Count>0)list.SelectedIndex=0;else detail.Text=L10n.T("此连接尚未配置端口转发，请编辑连接后重新连接。");SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
}
