using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace MyTerm.Windows;

internal sealed class CodexExecutionWindow : Window
{
    private sealed record Choice(CodexSshAssociation? Association,string Label){public override string ToString()=>L10n.T(Label);}
    private readonly ComboBox targets=new();
    private readonly TextBox minutes=new(),commands=new(),timeout=new(),output=new(),bytes=new();
    private readonly TextBlock live=new(){TextWrapping=TextWrapping.Wrap},status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly CheckBox defaults=new(){Content="同时保存为新接入默认值"};
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    public CodexExecutionWindow(Func<IReadOnlyList<CodexSshAssociation>> connections,CodexSshAssociation? current=null)
    {
        NameScope.SetNameScope(this,new NameScope());Title=L10n.T("Codex 执行授权");Width=720;Height=650;MinWidth=620;MinHeight=540;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(24)};Content=root;var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);footer.Children.Add(status);ManagementActions.AddDone(this,footer);
        var body=new StackPanel();root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        body.Children.Add(new TextBlock{Text="Codex 执行授权",FontSize=23,FontWeight=FontWeights.SemiBold});
        body.Children.Add(new TextBlock{Text="立即调整已接入 SSH 会话的执行额度和时限，无需重启 Codex。每条命令仍需确认。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,16)});
        void Field(string title,Control control,string name){body.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,10,0,5)});control.Name=name;RegisterName(name,control);body.Children.Add(control);}
        Field("授权对象",targets,"executionTargets");body.Children.Add(live);live.Margin=new Thickness(0,10,0,0);
        Field("每次授权命令额度",commands,"executionCommands");Field("授权时长（分钟）",minutes,"executionMinutes");Field("单条执行超时（秒）",timeout,"executionTimeout");Field("单条输出容量（MiB）",output,"executionOutput");Field("单条命令长度（UTF-8 字节）",bytes,"executionBytes");body.Children.Add(defaults);
        body.Children.Add(new TextBlock{Text="应用后保留已用次数，时长从现在重新计算；已接收的任务沿用原任务限制。续期重置需要单独操作。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,10)});
        var actions=new WrapPanel();body.Children.Add(actions);var apply=new Button{Content="应用到当前接入",Name="applyExecution",Margin=new Thickness(0,0,8,0)};RegisterName(apply.Name,apply);actions.Children.Add(apply);var renew=new Button{Content="续期并重置已用次数"};actions.Children.Add(renew);
        CodexExecutionPreferences Read(){int Number(TextBox box)=>int.TryParse(box.Text,out int value)?value:throw new ArgumentException("执行限制必须是整数。");var value=new CodexExecutionPreferences{Minutes=Number(minutes),Commands=Number(commands),TimeoutSeconds=Number(timeout),OutputMiB=Number(output),CommandBytes=Number(bytes)};value.Validate();return value;}
        void ShowLive(){if(targets.SelectedItem is not Choice choice)return;if(choice.Association is not{} association){live.Text=L10n.T("修改默认值只影响以后新建的接入。");return;}var state=association.ExecutionState;L10n.SetUserText(live,"已用 {0} / 总额度 {1}，剩余 {2}，到期 {3}",state.Used,state.Preferences.Commands,state.Remaining,state.Expires.ToLocalTime().ToString("HH:mm:ss"));if(!state.Available)live.Text+=" · "+L10n.T("接入已关闭");}
        void Apply(bool reset){try{if(targets.SelectedItem is not Choice choice)return;var preferences=Read();if(defaults.IsChecked==true||choice.Association==null)SettingsStore.Save(SettingsStore.Current with{CodexExecution=preferences});if(choice.Association is{} association){if(reset)association.Renew(preferences);else association.UpdateExecutionPreferences(preferences);}status.Text=L10n.T(reset?"已续期并重置已用次数。":"执行授权已立即更新。");ShowLive();}catch(Exception ex){status.Text=ex.Message;}}
        apply.Click+=(_,_)=>Apply(false);renew.Click+=(_,_)=>Apply(true);
        targets.SelectionChanged+=(_,_)=>{if(targets.SelectedItem is not Choice choice)return;var value=choice.Association?.ExecutionState.Preferences??SettingsStore.Current.CodexExecution;commands.Text=value.Commands.ToString();minutes.Text=value.Minutes.ToString();timeout.Text=value.TimeoutSeconds.ToString();output.Text=value.OutputMiB.ToString();bytes.Text=value.CommandBytes.ToString();defaults.IsChecked=choice.Association==null;defaults.IsEnabled=choice.Association!=null;renew.IsEnabled=choice.Association!=null;apply.Content=choice.Association==null?"保存新接入默认值":"应用到当前接入";status.Text="";ShowLive();};
        var choices=new List<Choice>{new(null,"新接入默认值")};int index=0;foreach(var association in connections().Where(item=>!item.Revoked&&item.ExecutionEnabled))choices.Add(new(association,(++index)+" · "+association.Target));targets.ItemsSource=choices;targets.SelectedItem=choices.FirstOrDefault(choice=>ReferenceEquals(choice.Association,current)&&current!=null)??choices.FirstOrDefault(choice=>choice.Association!=null)??choices[0];
        timer.Tick+=(_,_)=>ShowLive();Loaded+=(_,_)=>timer.Start();Closed+=(_,_)=>timer.Stop();SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
}
