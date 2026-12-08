using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;

internal sealed class SshConnectionTestWindow : Window
{
    private readonly ServerProfile profile;
    private readonly TextBox output=new(){IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    private readonly Button start=new(){Content="开始连接测试"},cancel=new(){Content="停止测试",IsEnabled=false};
    private CancellationTokenSource? operation;
    private string? initialPassword;
    private readonly Dictionary<Guid,string> initialHopPasswords=[];
    private readonly bool automated;
    private bool closePending;
    public SshConnectionTestWindow(ServerProfile profile,string? password=null,bool automated=false,bool startOnOpen=false,IReadOnlyDictionary<Guid,string>? hopPasswords=null)
    {
        this.profile=profile with{};initialPassword=password;if(hopPasswords!=null)foreach(var entry in hopPasswords)initialHopPasswords[entry.Key]=entry.Value;this.automated=automated;Title=L10n.T("SSH 连接测试")+" · "+profile.DisplayName;Width=850;Height=580;MinWidth=650;MinHeight=420;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(22)};Content=root;var heading=new StackPanel{Margin=new Thickness(0,0,0,14)};DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);heading.Children.Add(new TextBlock{Text="真实 SSH 连通性测试",FontSize=22});heading.Children.Add(new TextBlock{Text="验证 SSH 登录和已选跳板链。存在跳板时，先验证首跳登录及向下一台 SSH 服务器转发的能力，再验证目标登录。不执行远端命令。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)});
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);var actions=new WrapPanel{Margin=new Thickness(0,12,0,0)};footer.Children.Add(actions);start.Margin=new Thickness(0,0,8,0);actions.Children.Add(start);actions.Children.Add(cancel);ManagementActions.AddDone(this,footer);root.Children.Add(output);start.Click+=async(_,_)=>await Run();cancel.Click+=(_,_)=>operation?.Cancel();Closing+=(_,e)=>{if(operation!=null){closePending=true;e.Cancel=true;operation.Cancel();}};Closed+=(_,_)=>{initialPassword=null;initialHopPasswords.Clear();};SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);if(automated||startOnOpen)Loaded+=async(_,_)=>await Run();
    }
    private async Task Run()
    {
        if(operation!=null)return;if(automated){Topmost=true;WindowState=WindowState.Normal;Activate();}operation=new();start.IsEnabled=false;cancel.IsEnabled=true;output.Clear();bool success=false;string diagnostic="";string stage="starting";var stages=new List<object>();
        void Line(string text){output.AppendText(text+Environment.NewLine);output.ScrollToEnd();if(automated){var folder=Path.Combine(ProfileStore.DirectoryPath,"Diagnostics");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"connection-probe-progress.txt"),output.Text);}}
        try{
            Line(L10n.T("正在测试：")+profile.DisplayName+" · "+profile.Endpoint);
            var hops=profile.DetailedJumps.Select(snapshot=>snapshot.ToProfile()).ToArray();
            if(hops.Length>0){var next=hops.Length>1?hops[1]:profile;var identity=await SshIdentity.Resolve(next);stage="first_hop_and_forwarding";Line(L10n.T("检查首跳登录与转发：")+hops[0].DisplayName+" → "+identity.Host+":"+identity.Port);var hop=await SshConnectionProbe.Run(hops[0],this,operation.Token,identity.Host,identity.Port,password:initialHopPasswords.GetValueOrDefault(hops[0].Id));if(!hop.Success)throw new IOException(L10n.T("首跳登录或转发失败。")+"\n"+hop.Diagnostic);stages.Add(new{stage="first_hop_and_forwarding",success=true});Line(L10n.T("首跳认证成功，已收到下一台服务器的 SSH 握手。"));}
            stage="target_authentication";Line(L10n.T("检查完整跳板链与目标认证…"));var result=await SshConnectionProbe.Run(profile,this,operation.Token,password:initialPassword,hopPasswords:initialHopPasswords);if(!result.Success)throw new IOException(result.Diagnostic);success=true;stages.Add(new{stage="target_authentication",success=true});Line(L10n.T("连接测试通过：已成功认证到目标服务器。"));
        }catch(OperationCanceledException){diagnostic=L10n.T("连接测试已取消。");Line(diagnostic);}catch(Exception ex){diagnostic=ex.Message;Line(L10n.T("连接测试失败：")+diagnostic);}finally{
            initialPassword=null;initialHopPasswords.Clear();operation.Dispose();operation=null;start.IsEnabled=true;cancel.IsEnabled=false;
            if(automated){var directory=Path.Combine(ProfileStore.DirectoryPath,"Diagnostics");Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"connection-probe-result.json"),JsonSerializer.Serialize(new{profile_id=profile.Id,success,stage,stages,diagnostic,finished=DateTimeOffset.UtcNow},new JsonSerializerOptions{WriteIndented=true}));Topmost=false;}else if(closePending)Close();
        }
    }
}
