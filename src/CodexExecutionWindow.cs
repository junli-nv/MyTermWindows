using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace MyTerm.Windows;

internal sealed class CodexExecutionWindow : Window
{
    private sealed record Choice(CodexSshAssociation? Association,string Label){public override string ToString()=>L10n.T(Label);}
    private readonly ComboBox approvalMode=new(){ItemsSource=new[]{"每条命令确认","本会话始终允许"}};
    private readonly ComboBox targets=new();
    private readonly TextBox minutes=new(),commands=new(),timeout=new(),soft=new(),transfer=new(),output=new(),bytes=new();
    private readonly TextBlock live=new(){TextWrapping=TextWrapping.Wrap},status=new(){Name="executionStatus",TextWrapping=TextWrapping.Wrap};
    private readonly CheckBox defaults=new(){Content="同时保存为新接入默认值"};
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    public CodexExecutionWindow(Func<IReadOnlyList<CodexSshAssociation>> connections,CodexSshAssociation? current=null,bool editDefaults=false)
    {
        NameScope.SetNameScope(this,new NameScope());RegisterName(status.Name,status);Title=L10n.T("Codex 执行授权");Width=720;Height=650;MinWidth=620;MinHeight=540;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(24)};Content=root;var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);footer.Children.Add(defaults);footer.Children.Add(status);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};footer.Children.Add(actions);
        var renew=new Button{Content="续期并重置已用次数",Name="renewExecution",Margin=new Thickness(0,0,8,0)};RegisterName(renew.Name,renew);actions.Children.Add(renew);
        var done=new Button{Content="完成",Name="doneExecution",IsDefault=true,IsCancel=true,MinWidth=90};RegisterName(done.Name,done);actions.Children.Add(done);done.Click+=(_,_)=>Close();
        var body=new StackPanel();var scroll=new ScrollViewer{Content=body,Name="executionScroll",VerticalScrollBarVisibility=ScrollBarVisibility.Auto};RegisterName(scroll.Name,scroll);root.Children.Add(scroll);
        body.Children.Add(new TextBlock{Text="Codex 执行授权",FontSize=23,FontWeight=FontWeights.SemiBold});
        body.Children.Add(new TextBlock{Text="立即调整已接入 SSH 会话的执行额度和时限，无需重启 Codex。审批方式可选择逐条确认或本次接入始终允许。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,16)});
        void Field(string title,Control control,string name){body.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,10,0,5)});control.Name=name;RegisterName(name,control);body.Children.Add(control);}
        Field("授权对象",targets,"executionTargets");body.Children.Add(live);live.Margin=new Thickness(0,10,0,0);
        Field("每次授权命令额度",commands,"executionCommands");Field("授权时长（分钟）",minutes,"executionMinutes");Field("单条执行硬超时（秒）",timeout,"executionTimeout");Field("单条执行软提醒（秒）",soft,"executionSoftTimeout");Field("文件传输超时（秒）",transfer,"executionTransferTimeout");Field("单条输出容量（MiB）",output,"executionOutput");Field("单条命令长度（UTF-8 字节）",bytes,"executionBytes");Field("命令审批",approvalMode,"executionApprovalMode");defaults.Name="executionSaveDefaults";RegisterName(defaults.Name,defaults);
        body.Children.Add(new TextBlock{Text="软提醒不会结束命令。硬超时只结束本地执行，远端进程可能仍在运行；文件传输单独计时。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)});body.Children.Add(new TextBlock{Text="续期会应用当前设置、清零已用次数，并从现在重新计算有效期；旧的待审批、排队及运行任务会取消，远端后台进程可能仍在运行。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,10)});
        CodexExecutionPreferences Read(){int Number(TextBox box)=>int.TryParse(box.Text,out int value)?value:throw new ArgumentException("执行限制必须是整数。");var value=new CodexExecutionPreferences{AlwaysAllow=approvalMode.SelectedIndex==1,Minutes=Number(minutes),Commands=Number(commands),TimeoutSeconds=Number(timeout),SoftTimeoutSeconds=Number(soft),TransferTimeoutSeconds=Number(transfer),OutputMiB=Number(output),CommandBytes=Number(bytes)};value.Validate();return value;}
        void ShowLive(){if(targets.SelectedItem is not Choice choice)return;if(choice.Association is not{} association){live.Text=L10n.T("修改默认值只影响以后新建的接入。");return;}var state=association.ExecutionState;L10n.SetUserText(live,"已用 {0} / 总额度 {1}，剩余 {2}，到期 {3}",state.Used,state.Preferences.Commands,state.Remaining,state.Expires.ToLocalTime().ToString("HH:mm:ss"));if(!state.Available)live.Text+=" · "+L10n.T("接入已关闭");}
        renew.Click+=(_,_)=>{try{if(targets.SelectedItem is not Choice choice)return;var preferences=Read();if(choice.Association is{} association)association.Renew(preferences);if(defaults.IsChecked==true||choice.Association==null)SettingsStore.Save(SettingsStore.Current with{CodexExecution=preferences});status.Text=L10n.T(choice.Association==null?"新接入默认值已保存。":"已续期并重置已用次数。");ShowLive();}catch(Exception ex){status.Text=ex.Message;}};
        targets.SelectionChanged+=(_,_)=>{if(targets.SelectedItem is not Choice choice)return;var value=choice.Association?.ExecutionState.Preferences??SettingsStore.Current.CodexExecution;approvalMode.SelectedIndex=value.AlwaysAllow?1:0;commands.Text=value.Commands.ToString();minutes.Text=value.Minutes.ToString();timeout.Text=value.TimeoutSeconds.ToString();soft.Text=value.ReminderSeconds.ToString();transfer.Text=value.TransferTimeoutSeconds.ToString();output.Text=value.OutputMiB.ToString();bytes.Text=value.CommandBytes.ToString();defaults.IsChecked=choice.Association==null;defaults.IsEnabled=choice.Association!=null;renew.IsEnabled=choice.Association==null||choice.Association.ExecutionState.Available;renew.Content=choice.Association==null?"保存新接入默认值":"续期并重置已用次数";status.Text="";ShowLive();};
        var choices=new List<Choice>{new(null,"新接入默认值")};int index=0;foreach(var association in connections().Where(item=>!item.Revoked&&item.ExecutionEnabled))choices.Add(new(association,(++index)+" · "+association.Target));targets.ItemsSource=choices;targets.SelectedItem=editDefaults?choices[0]:choices.FirstOrDefault(choice=>ReferenceEquals(choice.Association,current)&&current!=null)??choices.FirstOrDefault(choice=>choice.Association!=null)??choices[0];
        timer.Tick+=(_,_)=>ShowLive();Loaded+=(_,_)=>timer.Start();Closed+=(_,_)=>timer.Stop();SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
}
