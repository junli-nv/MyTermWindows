using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MyTerm.Windows;

internal sealed class CodexExecutionBar : Border,IDisposable
{
    private readonly CodexSshAssociation association;
    private readonly Action restoreFocus;
    private readonly Grid rows=new();
    private readonly StackPanel body=new();
    private readonly TextBlock target=new(){TextTrimming=TextTrimming.CharacterEllipsis},summary=new(),message=new(){TextTrimming=TextTrimming.CharacterEllipsis},brief=new(){TextTrimming=TextTrimming.CharacterEllipsis};
    private readonly ComboBox mode=new(){Name="codexApprovalMode",Width=185,ItemsSource=new[]{"每条命令确认","本会话始终允许"}};
    private readonly Button tasks,questions,once,always,reject,cancel,details,renewal,expand,hide,resume;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private string? pendingId,activeId,latestId;
    private bool refreshing,disposed;
    private int refreshQueued;

    public CodexExecutionBar(CodexSshAssociation association,Action settings,Action restoreFocus)
    {
        this.association=association;this.restoreFocus=restoreFocus;Name="codexExecutionBar";
        SetResourceReference(BackgroundProperty,"PanelBrush");SetResourceReference(BorderBrushProperty,"BorderBrush");Child=rows;
        rows.RowDefinitions.Add(new(){Height=GridLength.Auto});rows.RowDefinitions.Add(new(){Height=GridLength.Auto});
        var compact=new Grid{MinHeight=30};rows.Children.Add(compact);
        foreach(var width in new[]{GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto,GridLength.Auto})compact.ColumnDefinitions.Add(new(){Width=width});
        void Compact(UIElement element,int column){Grid.SetColumn(element,column);compact.Children.Add(element);}
        Compact(mode,0);summary.VerticalAlignment=brief.VerticalAlignment=VerticalAlignment.Center;summary.Margin=brief.Margin=new Thickness(8,0,0,0);Compact(summary,1);Compact(brief,2);
        var compactActions=new StackPanel{Orientation=Orientation.Horizontal};Compact(compactActions,3);
        tasks=MakeButton("任务","codexShowJobs",()=>new CodexJobsWindow(association){Owner=Window.GetWindow(this)}.ShowDialog());compactActions.Children.Add(tasks);
        questions=MakeButton("问题","codexShowQuestions",()=>new CodexJobsWindow(association,true){Owner=Window.GetWindow(this)}.ShowDialog());compactActions.Children.Add(questions);
        expand=MakeButton("展开","codexExpandBar",()=>SetPresentation(SettingsStore.Current.CodexBarPresentation==CodexBarPresentation.Expanded?CodexBarPresentation.Compact:CodexBarPresentation.Expanded));compactActions.Children.Add(expand);
        hide=MakeButton("×","codexHideBar",()=>SetPresentation(CodexBarPresentation.Hidden));hide.ToolTip="隐藏授权栏；可从视图菜单重新打开";Compact(hide,4);
        Grid.SetRow(body,1);rows.Children.Add(body);target.Margin=new Thickness(0,4,0,2);message.Margin=new Thickness(0,2,0,5);body.Children.Add(target);body.Children.Add(message);
        foreach(var text in new[]{target,summary,message,brief})L10n.Exclude(text);
        var actions=new WrapPanel{Margin=new Thickness(-6,0,0,2)};body.Children.Add(actions);
        Button Button(string text,string name,Action action){var button=MakeButton(text,name,action);button.Margin=new Thickness(6,2,0,2);actions.Children.Add(button);return button;}
        once=Button("单次允许","codexAllowOnce",()=>{if(pendingId!=null)association.Approve(pendingId);});
        always=Button("始终允许","codexAllowAlways",()=>association.SetApprovalMode(true));
        reject=Button("拒绝","codexReject",()=>{if(pendingId!=null)association.Cancel(pendingId);});
        cancel=Button("取消当前命令","codexCancelCommand",()=>{if(activeId!=null)association.StopByUser(activeId);});
        Button("暂停执行","codexPauseExecution",association.PauseExecution);
        resume=Button("恢复执行权限","codexResumeExecution",()=>association.ResumeAfterUserStop());
        details=Button("查看详情","codexCommandDetails",ShowDetails);
        renewal=Button("续期并清零","codexRenew",()=>association.Renew(association.ExecutionState.Preferences));
        Button("执行设置…","codexExecutionSettings",settings);
        mode.SelectionChanged+=(_,_)=>{if(!refreshing)try{association.SetApprovalMode(mode.SelectedIndex==1);}catch(Exception ex){message.Text=ex.Message;}};
        association.Changed+=ScheduleRefresh;SettingsStore.Changed+=ScheduleRefresh;
        IsVisibleChanged+=(_,_)=>{if(IsVisible)Refresh();else timer.Stop();};
        timer.Tick+=(_,_)=>Refresh();Loaded+=(_,_)=>Refresh();Unloaded+=(_,_)=>timer.Stop();Refresh();
    }
    private Button MakeButton(string text,string name,Action action)
    {
        var button=new Button{Content=text,Name=name,Margin=new Thickness(6,0,0,0),MinHeight=26,Padding=new Thickness(8,2,8,2)};
        button.Click+=(_,_)=>{try{action();Refresh();restoreFocus();}catch(Exception ex){message.Text=ex.Message;message.ToolTip=ex.Message;}};
        return button;
    }
    private void SetPresentation(CodexBarPresentation presentation)=>SettingsStore.Save(SettingsStore.Current with{CodexBarPresentation=presentation});
    private void ScheduleRefresh()
    {
        if(disposed||Interlocked.Exchange(ref refreshQueued,1)!=0)return;
        _=Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>{Interlocked.Exchange(ref refreshQueued,0);if(!disposed)Refresh();});
    }
    private void Refresh()
    {
        if(disposed)return;
        tasks.Content=L10n.T("任务")+(SettingsStore.Current.CodexAgents.Badge?" ("+association.Commands.Count(j=>j.State is "running" or "queued" or "awaiting_approval")+")":"");questions.Content=L10n.T("问题")+" ("+association.Questions.Count(q=>q.Answer==null)+")";
        var state=association.ExecutionState;var records=association.Commands;var pending=records.LastOrDefault(j=>j.State=="awaiting_approval");var active=records.FirstOrDefault(j=>j.State is "queued" or "running");var latest=pending??active??records.LastOrDefault();pendingId=pending?.Id;activeId=active?.Id;latestId=latest?.Id;
        target.Text=L10n.T("当前 SSH：")+association.Target+" · "+L10n.T(association.Connected?"已连接":"SSH 已断开");target.ToolTip=target.Text+" · "+association.Agent+" · "+L10n.T(association.BackgroundConnected?"后台结果回传已连接":"使用状态查询");ToolTip=target.ToolTip;
        summary.Text=!association.ExecutionEnabled?L10n.T("只读"):state.Remaining+" / "+state.Preferences.Commands+" · "+(state.Available&&state.Expires>DateTimeOffset.UtcNow?state.Expires.ToLocalTime().ToString("HH:mm:ss"):L10n.T("授权已到期"));summary.ToolTip=L10n.T("剩余额度 / 总额度 · 到期时间");
        renewal.IsEnabled=association.ExecutionEnabled&&association.Connected;cancel.Content=active?.Transfer==true?"取消当前传输":"取消当前命令";
        refreshing=true;try{mode.SelectedIndex=association.ApprovalMode=="always_allow"?1:0;mode.IsEnabled=state.Available&&state.Expires>DateTimeOffset.UtcNow;}finally{refreshing=false;}
        resume.Visibility=association.UserPaused?Visibility.Visible:Visibility.Collapsed;
        brief.Text=association.UserPaused?L10n.T("用户已暂停执行，请在 MyTerm 中恢复。"):latest?.SoftTimeoutReached==true?L10n.T("已达软提醒，命令仍在运行，无需续期。"):latest==null?L10n.T("等待任务"):L10n.T(latest.State switch{"awaiting_approval"=>"命令待确认","queued"=>"命令已获准，正在排队","running"=>"命令执行中","completed"=>latest.Incomplete?"输出不完整，请读完保留内容并缩小查询范围。":"命令已完成","rejected"=>"已拒绝","cancelled"=>"命令已在本地取消；远端进程可能仍在运行。","timed_out"=>"命令超时","failed"=>"命令执行失败",_=>latest.State});brief.ToolTip=brief.Text;
        message.Text=latest==null?brief.Text:brief.Text+" · "+latest.Command;if(latest?.Transfer==true)message.Text=latest.Progress;message.ToolTip=message.Text;
        once.Visibility=reject.Visibility=pending!=null?Visibility.Visible:Visibility.Collapsed;always.Visibility=pending is{Transfer:false}?Visibility.Visible:Visibility.Collapsed;cancel.Visibility=active!=null?Visibility.Visible:Visibility.Collapsed;details.IsEnabled=latest!=null;
        bool decision=pending!=null||association.UserPaused;
        var presentation=decision?CodexBarPresentation.Expanded:SettingsStore.Current.CodexBarPresentation;
        bool hidden=presentation==CodexBarPresentation.Hidden,expanded=presentation==CodexBarPresentation.Expanded;
        // Keep the zero-height host subscribed so a pending request can reveal it.
        Height=hidden?0:double.NaN;Padding=hidden?new Thickness(0):new Thickness(8,2,8,2);BorderThickness=hidden?new Thickness(0):new Thickness(0,1,0,0);rows.Visibility=hidden?Visibility.Collapsed:Visibility.Visible;
        bool returningFocus=body.IsKeyboardFocusWithin&&!expanded;body.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;
        expand.Content=expanded?"收起":"展开";expand.IsEnabled=hide.IsEnabled=!decision;expand.ToolTip=association.UserPaused?L10n.T("执行暂停时保持展开，恢复后返回原显示方式"):pending==null?null:L10n.T("待审批时保持展开，处理后恢复原显示方式");
        timer.IsEnabled=IsLoaded&&IsVisible&&!hidden;
        if(returningFocus)restoreFocus();
    }
    private void ShowDetails(){var record=association.Commands.FirstOrDefault(j=>j.Id==latestId);if(record==null)return;var text=new TextBox{Text=association.Target+"\r\n\r\n"+record.Reason+"\r\n\r\n"+record.Command,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(18)};L10n.Exclude(text);var window=new Window{Title=L10n.T("命令详情"),Owner=Window.GetWindow(this),Width=700,Height=440,Content=text,WindowStartupLocation=WindowStartupLocation.CenterOwner};window.ShowDialog();}
    public void Dispose(){if(disposed)return;disposed=true;timer.Stop();association.Changed-=ScheduleRefresh;SettingsStore.Changed-=ScheduleRefresh;}
}
