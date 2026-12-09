using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MyTerm.Windows;

internal sealed class CodexExecutionBar : Border,IDisposable
{
    private readonly CodexSshAssociation association;
    private readonly TextBlock target=new(){TextTrimming=TextTrimming.CharacterEllipsis},summary=new(),message=new(){Width=330,TextTrimming=TextTrimming.CharacterEllipsis};
    private readonly ComboBox mode=new(){Name="codexApprovalMode",Width=195,ItemsSource=new[]{"每条命令确认","本会话始终允许"}};
    private readonly Button once,always,reject,cancel,details,renewal;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(500)};
    private string? pendingId,activeId,latestId;private bool refreshing;
    public CodexExecutionBar(CodexSshAssociation association,Action settings)
    {
        this.association=association;Height=106;Padding=new Thickness(8,3,8,3);BorderThickness=new Thickness(0,0,0,1);SetResourceReference(BackgroundProperty,"PanelBrush");SetResourceReference(BorderBrushProperty,"BorderBrush");
        var rows=new Grid();Child=rows;rows.RowDefinitions.Add(new(){Height=new GridLength(24)});rows.RowDefinitions.Add(new(){Height=new GridLength(37)});rows.RowDefinitions.Add(new(){Height=new GridLength(36)});
        rows.Children.Add(target);L10n.Exclude(target);L10n.Exclude(summary);L10n.Exclude(message);
        StackPanel Row(int index){var panel=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};var scroll=new ScrollViewer{Content=panel,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};Grid.SetRow(scroll,index);rows.Children.Add(scroll);return panel;}
        var controls=Row(1);controls.Children.Add(new TextBlock{Text="SSH 执行",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0)});summary.VerticalAlignment=VerticalAlignment.Center;summary.Margin=new Thickness(0,0,10,0);controls.Children.Add(summary);controls.Children.Add(mode);
        Button Button(Panel panel,string text,string name,Action action){var b=new Button{Content=text,Name=name,Margin=new Thickness(6,0,0,0),MinHeight=28};panel.Children.Add(b);b.Click+=(_,_)=>{try{action();Refresh();}catch(Exception ex){message.Text=ex.Message;message.ToolTip=ex.Message;}};return b;}
        renewal=Button(controls,"续期并清零","codexRenew",()=>association.Renew(association.ExecutionState.Preferences));Button(controls,"执行设置…","codexExecutionSettings",settings);
        mode.SelectionChanged+=(_,_)=>{if(!refreshing)try{association.SetApprovalMode(mode.SelectedIndex==1);}catch(Exception ex){message.Text=ex.Message;}};
        var actions=Row(2);message.VerticalAlignment=VerticalAlignment.Center;actions.Children.Add(message);
        once=Button(actions,"单次允许","codexAllowOnce",()=>{if(pendingId!=null)association.Approve(pendingId);});always=Button(actions,"始终允许","codexAllowAlways",()=>association.SetApprovalMode(true));reject=Button(actions,"拒绝","codexReject",()=>{if(pendingId!=null)association.Cancel(pendingId);});cancel=Button(actions,"取消当前命令","codexCancelCommand",()=>{if(activeId!=null)association.Cancel(activeId,true);});details=Button(actions,"查看详情","codexCommandDetails",ShowDetails);
        IsVisibleChanged+=(_,_)=>{if(IsVisible){Refresh();timer.Start();}else timer.Stop();};timer.Tick+=(_,_)=>Refresh();Loaded+=(_,_)=>{Refresh();timer.Start();};Unloaded+=(_,_)=>timer.Stop();
    }
    private void Refresh()
    {
        var state=association.ExecutionState;var records=association.Commands;var pending=records.LastOrDefault(j=>j.State=="awaiting_approval");var active=records.FirstOrDefault(j=>j.State is "queued" or "running");var latest=pending??active??records.LastOrDefault();pendingId=pending?.Id;activeId=active?.Id;latestId=latest?.Id;
        target.Text=L10n.T("当前 SSH：")+association.Target+" · "+L10n.T(association.Connected?"已连接":"SSH 已断开");target.ToolTip=target.Text;
        summary.Text=!association.ExecutionEnabled?L10n.T("只读"):state.Remaining+" / "+state.Preferences.Commands+" · "+(state.Available&&state.Expires>DateTimeOffset.UtcNow?state.Expires.ToLocalTime().ToString("HH:mm:ss"):L10n.T("授权已到期"));
        renewal.IsEnabled=association.ExecutionEnabled&&association.Connected;cancel.Content=active?.Transfer==true?"取消当前传输":"取消当前命令";
        refreshing=true;try{mode.SelectedIndex=association.ApprovalMode=="always_allow"?1:0;mode.IsEnabled=state.Available&&state.Expires>DateTimeOffset.UtcNow;}finally{refreshing=false;}
        message.Text=latest==null?L10n.T("等待任务"):L10n.T(latest.State switch{"awaiting_approval"=>"命令待确认","queued"=>"命令已获准，正在排队","running"=>"命令执行中","completed"=>latest.Incomplete?"输出不完整，请调整后续期":"命令已完成","rejected"=>"已拒绝","cancelled"=>"命令已在本地取消；远端进程可能仍在运行。","timed_out"=>"命令超时","failed"=>"命令执行失败",_=>latest.State})+" · "+latest.Command;if(latest?.Transfer==true)message.Text=latest.Progress;message.ToolTip=message.Text;
        once.Visibility=always.Visibility=reject.Visibility=pending!=null?Visibility.Visible:Visibility.Collapsed;always.Visibility=pending is{Transfer:false}?Visibility.Visible:Visibility.Collapsed;cancel.Visibility=active!=null?Visibility.Visible:Visibility.Collapsed;details.IsEnabled=latest!=null;
    }
    private void ShowDetails(){var record=association.Commands.FirstOrDefault(j=>j.Id==latestId);if(record==null)return;var text=new TextBox{Text=association.Target+"\r\n\r\n"+record.Reason+"\r\n\r\n"+record.Command,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(18)};L10n.Exclude(text);var window=new Window{Title=L10n.T("命令详情"),Owner=Window.GetWindow(this),Width=700,Height=440,Content=text,WindowStartupLocation=WindowStartupLocation.CenterOwner};window.ShowDialog();}
    public void Dispose()=>timer.Stop();
}
