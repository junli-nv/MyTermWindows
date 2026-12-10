using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private IEnumerable<SessionTab> AllSessions=>sessions.Values.SelectMany(root=>new[]{root}.Concat(root.Splits)).Where(s=>!s.PaneClosed);
    private IEnumerable<SessionTab> GroupSessions(SessionTab root)=>new[]{root}.Concat(root.Splits);
    private readonly List<GridSplitter> paneDividers=[];
    private readonly HashSet<Guid> broadcastTargets=[];
    private bool arrangingPanes;
    private SessionTab? arrangedRoot;
    private void InitializePanes()
    {
        splitColumnsMenu.Click+=(_,_)=>SplitCurrent(true);splitRowsMenu.Click+=(_,_)=>SplitCurrent(false);
        closePaneMenu.Click+=(_,_)=>CloseCurrentPane();broadcastMenu.Click+=(_,_)=>ConfigureBroadcast();stopBroadcastButton.Click+=(_,_)=>{StopBroadcast();Current?.Pane.FocusTerminal();};
    }
    private void ArrangePanes()
    {
        if(arrangingPanes)return;arrangingPanes=true;
        try{
            if(arrangedRoot!=null){var lengths=arrangedRoot.SplitColumns?terminalHost.ColumnDefinitions.Where((_,i)=>i%2==0).Select(d=>d.ActualWidth).ToArray():terminalHost.RowDefinitions.Where((_,i)=>i%2==0).Select(d=>d.ActualHeight).ToArray();if(lengths.All(d=>d>0))arrangedRoot.SplitWeights=lengths;}
            foreach(var divider in paneDividers)terminalHost.Children.Remove(divider);paneDividers.Clear();
            terminalHost.RowDefinitions.Clear();terminalHost.ColumnDefinitions.Clear();
            SessionTab? selected=tabs.SelectedItem is TabItem tab?sessions.GetValueOrDefault(tab):null;
            var visible=selected==null?[]:GroupSessions(selected).Where(s=>!s.PaneClosed).ToArray();
            var desiredActive=selected?.ActiveSplit;int count=Math.Max(1,visible.Length);arrangedRoot=selected;
            double Weight(int index)=>selected?.SplitWeights is{} weights&&weights.Length==count?weights[index]:1;
            for(int i=0;i<count;i++){
                if(selected?.SplitColumns!=false){terminalHost.ColumnDefinitions.Add(new(){Width=new GridLength(Weight(i),GridUnitType.Star)});if(i<count-1)terminalHost.ColumnDefinitions.Add(new(){Width=new GridLength(5)});}
                else{terminalHost.RowDefinitions.Add(new(){Height=new GridLength(Weight(i),GridUnitType.Star)});if(i<count-1)terminalHost.RowDefinitions.Add(new(){Height=new GridLength(5)});}
            }
            // Show the target controls first: hiding every HWND first can reveal
            // the cached welcome page even while its WPF Visibility is collapsed.
            foreach(var info in visible){int index=Array.IndexOf(visible,info);Grid.SetRow(info.Pane,selected?.SplitColumns==false?index*2:0);Grid.SetColumn(info.Pane,selected?.SplitColumns!=false?index*2:0);info.Pane.Visibility=Visibility.Visible;}
            foreach(var info in AllSessions.Except(visible))info.Pane.Visibility=Visibility.Hidden;
            for(int i=0;i<count-1;i++){
                var divider=new GridSplitter{HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,ResizeDirection=selected?.SplitColumns!=false?GridResizeDirection.Columns:GridResizeDirection.Rows,ResizeBehavior=GridResizeBehavior.PreviousAndNext};
                divider.SetResourceReference(BackgroundProperty,"BorderBrush");if(selected?.SplitColumns!=false)Grid.SetColumn(divider,i*2+1);else Grid.SetRow(divider,i*2+1);terminalHost.Children.Add(divider);paneDividers.Add(divider);
            }
            if(selected!=null)selected.ActiveSplit=desiredActive;UpdatePaneChrome();
            splitColumnsMenu.IsEnabled=splitRowsMenu.IsEnabled=Current!=null;closePaneMenu.IsEnabled=visible.Length>1;
        }finally{arrangingPanes=false;}
    }
    private async void SplitCurrent(bool columns)
    {
        if(tabs.SelectedItem is not TabItem tab||!sessions.TryGetValue(tab,out var root)||Current is not{} source)return;
        if(GroupSessions(root).Count(s=>!s.PaneClosed)>=4){AppDialog.Show(this,"每个标签最多支持四个窗格。","分屏");return;}
        if(source.Association!=null){AppDialog.Show(this,"请从 Codex 接入创建独立关联，不能复制现有授权。","分屏");return;}
        SshAuthentication? authentication=null;CodexLaunchEnvironment? environment=null;
        try{
            var executable=source.Executable;var arguments=source.Arguments.ToArray();
            if(source.Profile!=null){authentication=await SshAuthentication.Create(source.Profile,this);arguments=authentication.Arguments(false);}
            else if(source.CodexEnvironment!=null){environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,source.WorkingDirectory!);}
            if(!sessions.ContainsKey(tab)){authentication?.Dispose();environment?.Dispose();return;}
            var child=new SessionTab{Pane=null!,Title=source.Title+" · "+(root.Splits.Count+2),Profile=source.Profile is null?null:source.Profile with{},Dot=new(),Label=new(),Executable=executable,Arguments=arguments,RawArguments=source.RawArguments,WorkingDirectory=source.WorkingDirectory,LocalEnvironment=source.LocalEnvironment,Authentication=authentication,CodexEnvironment=environment,CodexAction=source.CodexAction};
            child.Pane=CreatePane(tab,executable,arguments,child);root.Splits.Add(child);root.ActiveSplit=child;root.SplitWeights=null;root.SplitColumns=columns;terminalHost.Children.Add(child.Pane);
            if(child.Profile!=null&&authentication!=null){child.Forwarding=new SshForwardManager(this,child.Profile);_=child.Forwarding.StartAfterLogin(authentication);}
            ArrangePanes();UpdateWorkspace();child.Pane.FocusTerminal();
        }catch(Exception ex){authentication?.Dispose();environment?.Dispose();AppDialog.Show(this,ex.Message,"无法创建窗格");}
    }
    private void ActivatePane(TabItem tab,SessionTab info)
    {
        if(!sessions.TryGetValue(tab,out var root)||info.PaneClosed)return;
        // WPF can restore HWND focus to a previously active, hidden terminal
        // after a dialog/resize. Only the selected workspace may claim input.
        if(arrangingPanes||tabs.SelectedItem!=tab||!info.Pane.IsVisible){
            if(!arrangingPanes)Dispatcher.BeginInvoke(()=>Current?.Pane.FocusTerminal());
            return;
        }
        root.ActiveSplit=info==root?null:info;
        UpdatePaneChrome();UpdateWorkspace();
    }
    private void UpdatePaneChrome(){if(tabs.SelectedItem is not TabItem tab||!sessions.TryGetValue(tab,out var root))return;var members=GroupSessions(root).Where(s=>!s.PaneClosed).ToArray();for(int i=0;i<members.Length;i++)members[i].Pane.SetPaneChrome((i+1)+" · "+members[i].Title,ReferenceEquals(Current,members[i]),members.Length>1);}
    private void CloseCurrentPane()
    {
        if(tabs.SelectedItem is not TabItem tab||!sessions.TryGetValue(tab,out var root)||Current is not{} current)return;
        var group=GroupSessions(root).Where(s=>!s.PaneClosed).ToArray();if(group.Length<=1){CloseTab(tab);return;}
        if(current.Pane.Running&&SettingsStore.Current.ConfirmClose&&AppDialog.Show(this,"关闭当前窗格将结束其中的会话。继续？","关闭窗格",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        ClosePane(tab,current);
    }
    private void ClosePane(TabItem tab,SessionTab current){
        if(!sessions.TryGetValue(tab,out var root)||current.PaneClosed)return;
        var group=GroupSessions(root).Where(s=>!s.PaneClosed).ToArray();if(group.Length<=1){CloseTab(tab,false);return;}
        var next=group.First(s=>s!=current);bool active=root.ActiveSplit==current||Current==current;
        current.PaneClosed=true;if(current!=root)root.Splits.Remove(current);if(active)root.ActiveSplit=next==root?null:next;
        root.SplitWeights=null;ArrangePanes();terminalHost.UpdateLayout();DisposePane(current);UpdateWorkspace();Current?.Pane.FocusTerminal();
    }
    private void DisposePane(SessionTab info)
    {
        if(sftpPanels.Remove(info.Id,out var files)){sftpHost.Children.Remove(files);files.Dispose();}
        info.Pane.Dispose();terminalHost.Children.Remove(info.Pane);info.CodexEnvironment?.Dispose();info.Authentication?.Dispose();info.Forwarding?.Dispose();info.Association?.Dispose();
        foreach(var association in codexAssociations.Where(a=>a.Target.Id==info.Id).ToArray())association.Dispose();
        broadcastTargets.Remove(info.Id);if(broadcastTargets.Count<2)StopBroadcast();
    }
    private void ConfigureBroadcast()
    {
        var candidates=AllSessions.Where(s=>!s.PaneClosed&&s.Pane.Running&&s.CodexEnvironment==null&&s.Association==null).ToArray();
        var dialog=new BroadcastWindow(candidates.Select(s=>(s.Id,s.Title,s.Profile?.Endpoint??s.Executable)).ToArray(),broadcastTargets){Owner=this};
        if(dialog.ShowDialog()!=true)return;
        broadcastTargets.Clear();foreach(var id in dialog.Selected)broadcastTargets.Add(id);
        if(broadcastTargets.Count<2){StopBroadcast();return;}
        broadcastBanner.Visibility=Visibility.Visible;L10n.SetUserText(broadcastLabel,"广播输入已开启 · {0} 个会话",broadcastTargets.Count);broadcastMenu.IsChecked=true;Current?.Pane.FocusTerminal();
    }
    private void BroadcastInput(SessionTab source,string text,bool paste)
    {
        if(!broadcastTargets.Contains(source.Id))return;
        foreach(var target in AllSessions.Where(s=>s!=source&&!s.PaneClosed&&s.Pane.Running&&broadcastTargets.Contains(s.Id)).ToArray()){
            if(paste)target.Pane.PasteFromBroadcast(text);else target.Pane.SendInput(text);
        }
    }
    private void StopBroadcast(){broadcastTargets.Clear();broadcastBanner.Visibility=Visibility.Collapsed;broadcastMenu.IsChecked=false;}
}
