using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Ellipse = System.Windows.Shapes.Ellipse;
namespace MyTerm.Windows;
public sealed partial class MainWindow : Window
{
    private readonly ObservableCollection<ServerProfile> profiles=[];
    private readonly Dictionary<TabItem,SessionTab> sessions=[];
    private readonly bool smoke;
    private int sequence;
    private string? profileLoadError;
    private readonly Dictionary<Guid,SftpPanel> sftpPanels=[];
    private readonly List<CodexSshAssociation> codexAssociations=[];
    private CodexExternalBridge? externalCodex;
    private sealed class SessionTab { public Guid Id=Guid.NewGuid();public required TerminalPane Pane;public ServerProfile? Profile;public required string Title;public required Ellipse Dot;public required TextBlock Label;public required string Executable;public required string[] Arguments;public string? WorkingDirectory;public string? RawArguments;public IReadOnlyDictionary<string,string>? LocalEnvironment;public CodexLaunchEnvironment? CodexEnvironment;public SshAuthentication? Authentication;public SshForwardManager? Forwarding;public CodexSshAssociation? Association;public string? CodexAction;public string? CodexThreadId;public string Status="正在启动";public List<SessionTab> Splits=[];public SessionTab? ActiveSplit;public bool SplitColumns=true;public bool PaneClosed;public HashSet<string> SavedHistoryIds=[];public double[]? SplitWeights; }
    private SessionTab? Current=>tabs.SelectedItem is TabItem tab&&sessions.TryGetValue(tab,out var s)?s.ActiveSplit??s:null;
    public MainWindow(bool smoke=false,bool autoCheck=true)
    {
        this.smoke=smoke;InitializeComponent();InitializeTabNavigation();InitializePanes();L10n.Exclude(reconnectButton);L10n.Exclude(reconnectMenu);L10n.Exclude(toolbarReconnectLabel);L10n.Exclude(quickReconnectButton);
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
        var view=CollectionViewSource.GetDefaultView(profiles);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ServerProfile.GroupName)));
        view.SortDescriptions.Add(new SortDescription(nameof(ServerProfile.GroupName),ListSortDirection.Ascending));
        servers.ItemsSource=profiles;
        Title="MyTerm "+System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
        newWslMenu.Click+=(_,_)=>OpenLocal(SettingsStore.Current with{LocalShell=LocalShell.Wsl});
        newCygwinMenu.Click+=(_,_)=>OpenCygwin();
        if(!smoke){externalCodex=new CodexExternalBridge(async()=>await Dispatcher.InvokeAsync(()=>codexAssociations.ToArray()));Closed+=(_,_)=>externalCodex?.Dispose();}
        settingsButton.Click+=(_,_)=>OpenSettings();
        codexExecutionMenu.Click+=(_,_)=>OpenCodexExecution();codexExecutionButton.Click+=(_,_)=>OpenCodexExecution();closeSftpButton.Click+=(_,_)=>CloseSftp();
        codexSettingsMenu.Click+=(_,_)=>OpenCodexSettings();
        toggleToolbarMenu.Click+=(_,_)=>{try{SettingsStore.Save(SettingsStore.Current with{ShowToolbar=toggleToolbarMenu.IsChecked});}catch(Exception ex){ApplyChromePreferences();AppDialog.Show(this,ex.Message,"无法保存工具栏设置");}};
        toggleStatusbarMenu.Click+=(_,_)=>statusbar.Visibility=toggleStatusbarMenu.IsChecked?Visibility.Visible:Visibility.Collapsed;
        quickLocalButton.Click+=(_,_)=>OpenLocal();quickSshButton.Click+=(_,_)=>EditProfile(null);quickReconnectButton.Click+=(_,_)=>Reconnect();
        reconnectMenu.Click+=(_,_)=>Reconnect();copyMenu.Click+=(_,_)=>Current?.Pane.Copy();pasteMenu.Click+=(_,_)=>Current?.Pane.Paste();
        findMenu.Click+=(_,_)=>Current?.Pane.Find();
        editConnectionMenu.Click+=(_,_)=>{if(servers.SelectedItem is ServerProfile selected)EditProfile(selected);};closeMenu.Click+=(_,_)=>{if(tabs.SelectedItem is TabItem selected)CloseTab(selected);};exitMenu.Click+=(_,_)=>Close();
        toggleSidebarMenu.Click+=(_,_)=>ToggleSidebar();fullscreenMenu.Click+=(_,_)=>ToggleFullscreen();forwardMenu.Click+=(_,_)=>OpenForwarding();quickForwardButton.Click+=(_,_)=>OpenForwarding();
        connectionTestMenu.Click+=(_,_)=>{var profile=Current?.Profile??servers.SelectedItem as ServerProfile;if(profile!=null)new SshConnectionTestWindow(profile){Owner=this}.ShowDialog();};
        keysMenu.Click+=(_,_)=>new SshKeyWindow{Owner=this}.ShowDialog();jumpsMenu.Click+=(_,_)=>new JumpManagerWindow{Owner=this}.ShowDialog();diagnosticsMenu.Click+=(_,_)=>ShowDiagnostics();
        aboutMenu.Click+=(_,_)=>new AboutWindow{Owner=this}.ShowDialog();

        codexButton.Click+=(_,_)=>OpenCodexSettings();
        sftpButton.Click+=(_,_)=>OpenSftp();sftpMenu.Click+=(_,_)=>OpenSftp();credentialsMenu.Click+=(_,_)=>new CredentialWindow{Owner=this}.ShowDialog();newLocalMenu.Click+=(_,_)=>OpenLocal();newSshMenu.Click+=(_,_)=>EditProfile(null);
        addButton.Click+=(_,_)=>EditProfile(null);startSshButton.Click+=(_,_)=>EditProfile(null);
        localButton.Click+=(_,_)=>OpenLocal();startLocalButton.Click+=(_,_)=>OpenLocal();
        importButton.Click+=(_,_)=>Import();exportButton.Click+=(_,_)=>Export();
        importSshButton.Click+=(_,_)=>ImportSsh();
        sidebarButton.Click+=(_,_)=>ToggleSidebar();reconnectButton.Click+=(_,_)=>Reconnect();
        var menu=new ContextMenu();
        AddMenu(menu,"新建 SSH 连接…",()=>EditProfile(null));AddMenu(menu,"打开本地终端",OpenLocal);
        AddMenu(menu,"新建 Cygwin 终端",OpenCygwin);AddMenu(menu,"新建 WSL 终端",()=>OpenLocal(SettingsStore.Current with{LocalShell=LocalShell.Wsl}));
        newButton.Click+=(_,_)=>{menu.PlacementTarget=newButton;menu.IsOpen=true;};
        var context=new ContextMenu();AddMenu(context,"连接",Connect);AddMenu(context,"编辑连接…",()=>EditProfile(servers.SelectedItem as ServerProfile));AddMenu(context,"复制连接",Duplicate).Name="duplicateConnectionContext";context.Items.Add(new Separator());AddMenu(context,"删除连接",Delete).Name="deleteConnectionContext";
        servers.ContextMenu=context;InitializeConnectionNavigation();
        servers.PreviewMouseRightButtonDown+=(_,e)=>{if(ItemsControl.ContainerFromElement(servers,e.OriginalSource as DependencyObject) is ListBoxItem item)item.IsSelected=true;};
        servers.MouseDoubleClick+=(_,e)=>{if(ItemsControl.ContainerFromElement(servers,e.OriginalSource as DependencyObject) is ListBoxItem)Connect();};
        servers.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){Connect();e.Handled=true;}};
        servers.SelectionChanged+=(_,_)=>UpdateWorkspace();
        toggleCodexBarMenu.Click+=(_,_)=>SettingsStore.Save(SettingsStore.Current with{CodexBarPresentation=toggleCodexBarMenu.IsChecked?CodexBarPresentation.Compact:CodexBarPresentation.Hidden});
        toggleCodexBarMenu.AddHandler(MenuItem.ClickEvent,new RoutedEventHandler((_,_)=>Dispatcher.BeginInvoke(()=>Current?.Pane.FocusTerminal())),true);
        mainMenu.AddHandler(MenuItem.SubmenuClosedEvent,new RoutedEventHandler((_,_)=>Current?.Pane.RestoreTerminalFocus()),true);
        ApplyChromePreferences();SettingsStore.Changed+=ApplyChromePreferences;Closed+=(_,_)=>SettingsStore.Changed-=ApplyChromePreferences;
        tabs.SelectionChanged+=(_,e)=>{if(e.Source==tabs&&!movingTabs){ArrangePanes();UpdateWorkspace();Current?.Pane.FocusTerminal();}};
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.R&&Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Shift&&CanRestart(Current)&&EndedSessionShortcutAllowed()){e.Handled=true;if(!e.IsRepeat)Reconnect();return;}
            if(e.Key==Key.D&&Keyboard.Modifiers==ModifierKeys.Control&&Current is{Pane:{Stopped:true}} ended&&EndedSessionShortcutAllowed()){e.Handled=true;if(!e.IsRepeat&&tabs.SelectedItem is TabItem endedTab)ClosePane(endedTab,ended);return;}
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.OemComma||Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.P){OpenSettings();e.Handled=true;}
            else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.S){ToggleSidebar();e.Handled=true;}
            else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.F){Current?.Pane.Find();e.Handled=true;}
            else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.N){EditProfile(null);e.Handled=true;}
            else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key is Key.PageUp or Key.PageDown){MoveCurrentTab(e.Key==Key.PageUp?-1:1);e.Handled=true;}
            else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.T){OpenLocal();e.Handled=true;}
            else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.W){if(tabs.SelectedItem is TabItem tab)CloseTab(tab);e.Handled=true;}
            else if((Keyboard.Modifiers==ModifierKeys.Control||Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift))&&e.Key==Key.Tab){SwitchTab(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?-1:1);e.Handled=true;}
        };
        Closing+=(_,e)=>{
            if((!smoke||Environment.GetCommandLineArgs().Contains("--interactive-ui"))&&SettingsStore.Current.ConfirmClose&&AllSessions.Any(s=>!s.PaneClosed&&s.Pane.Running)&&AppDialog.Show(this,"关闭窗口将结束所有会话。继续？","MyTerm",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes){e.Cancel=true;return;}
            RevokeCodex();foreach(var panel in sftpPanels.Values.ToArray())panel.Dispose();foreach(var s in AllSessions.Where(s=>!s.PaneClosed).ToArray())DisposePane(s);
        };
        if(!smoke)try{foreach(var p in ProfileStore.Load())profiles.Add(p);}catch(Exception ex){profileLoadError="配置读取失败，原文件保留："+ex.Message;}
        UpdateWorkspace();
        Loaded+=async(_,_)=>{if(smoke&&autoCheck){if(Environment.GetCommandLineArgs().Contains("--wsl-ui-test"))await CheckWslInteractions();else if(Environment.GetCommandLineArgs().Contains("--performance-test"))await CheckPerformance();else if(Environment.GetCommandLineArgs().Contains("--interactive-ui"))await InteractiveWalkthrough();else await Smoke();}};
    }
    private static MenuItem AddMenu(ContextMenu menu,string title,Action action){var item=new MenuItem{Header=title};item.Click+=(_,_)=>action();menu.Items.Add(item);return item;}
    private void ApplyChromePreferences(){toggleCodexBarMenu.IsChecked=SettingsStore.Current.CodexBarPresentation!=CodexBarPresentation.Hidden;toggleToolbarMenu.IsChecked=SettingsStore.Current.ShowToolbar;commandToolbar.Visibility=SettingsStore.Current.ShowToolbar?Visibility.Visible:Visibility.Collapsed;}
    private void ToggleSidebar(){bool visible=sidebar.Visibility==Visibility.Visible;sidebar.Visibility=visible?Visibility.Collapsed:Visibility.Visible;sideColumn.Width=new GridLength(visible?0:240);}
    private void SetStatus(string text){status.Text=text;status.ToolTip=text;}
    private void UpdateWorkspace()
    {
        startPage.Visibility=tabs.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
        reconnectButton.Visibility=CanRestart(Current)?Visibility.Visible:Visibility.Collapsed;
        quickReconnectButton.IsEnabled=reconnectMenu.IsEnabled=CanRestart(Current);
        string restartText=L10n.T(Current?.Profile==null?"重新打开终端":"重新连接");reconnectButton.Content=reconnectMenu.Header=quickReconnectButton.ToolTip=restartText;toolbarReconnectLabel.Text=restartText;
        sftpButton.IsEnabled=sftpMenu.IsEnabled=Current is{Profile:not null,PaneClosed:false};
        RefreshSftpDock();
        quickForwardButton.IsEnabled=forwardMenu.IsEnabled=Current?.Forwarding!=null;
        copyMenu.IsEnabled=pasteMenu.IsEnabled=findMenu.IsEnabled=closeMenu.IsEnabled=Current!=null;
        editConnectionMenu.IsEnabled=servers.SelectedItem is ServerProfile;
        connectionTestMenu.IsEnabled=Current?.Profile!=null||servers.SelectedItem is ServerProfile;
        SetStatus(Current?.Status??profileLoadError??"就绪");
    }
    private TerminalPane Open(string title,string executable,string[] args,ServerProfile? profile=null,string? workingDirectory=null,CodexLaunchEnvironment? codexEnvironment=null,string? codexAction=null,SshAuthentication? authentication=null,CodexSshAssociation? association=null,IReadOnlyDictionary<string,string>? localEnvironment=null,string? rawArguments=null)
    {
        var tab=new TabItem();var dot=new Ellipse{Width=6,Height=6,Fill=Brushes.Gray,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,7,0)};
        L10n.Exclude(tab);
        var header=new StackPanel{Orientation=Orientation.Horizontal};
        var label=new TextBlock{Text=title,MaxWidth=180,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        L10n.Exclude(label);
        header.Children.Add(dot);header.Children.Add(label);
        var close=new Button{Content="×",Padding=new Thickness(5,0,5,0),MinHeight=21,Margin=new Thickness(10,0,0,0),Style=(Style)FindResource("GhostButton"),ToolTip="关闭会话"};close.Click+=(_,_)=>CloseTab(tab);
        header.Children.Add(close);tab.Header=header;
        var info=new SessionTab{Pane=null!,Profile=profile,Title=title,Dot=dot,Label=label,Executable=executable,Arguments=args.ToArray(),RawArguments=rawArguments,WorkingDirectory=workingDirectory??(profile==null?SettingsStore.Current.WorkingDirectory:null),CodexEnvironment=codexEnvironment,CodexAction=codexAction,Authentication=authentication,Association=association,LocalEnvironment=localEnvironment};sessions[tab]=info;
        var tabMenu=new ContextMenu();
        AddMenu(tabMenu,"重命名标签页…",()=>RenameTab(tab));
        AddMenu(tabMenu,"复制会话",()=>DuplicateSession(tab));
        var restartTab=AddMenu(tabMenu,"重新打开会话",()=>{if(sessions.TryGetValue(tab,out var root)&&CanRestart(root.ActiveSplit??root)){tabs.SelectedItem=tab;Reconnect();}});restartTab.Name="tabRestartSession";
        AddMenu(tabMenu,"会话历史…",()=>OpenSessionHistory(tab)).Name="tabSessionHistory";
        AddMenu(tabMenu,"会话配置…",()=>OpenSessionConfiguration(tab)).Name="tabSessionConfiguration";
        AddMenu(tabMenu,"标签左移",()=>MoveTab(tab,tabs.Items.IndexOf(tab)-1));AddMenu(tabMenu,"标签右移",()=>MoveTab(tab,tabs.Items.IndexOf(tab)+1));
        tabMenu.Items.Add(new Separator());AddMenu(tabMenu,"关闭标签页 · Ctrl+Shift+W",()=>CloseTab(tab));
        var closeOthers=new MenuItem{Header="关闭其他标签页"};closeOthers.Click+=(_,_)=>CloseOtherTabs(tab);tabMenu.Items.Add(closeOthers);
        var closeRight=new MenuItem{Header="关闭右侧标签页"};closeRight.Click+=(_,_)=>CloseTabsToRight(tab);tabMenu.Items.Add(closeRight);
        tabMenu.Opened+=(_,_)=>{restartTab.IsEnabled=sessions.TryGetValue(tab,out var root)&&CanRestart(root.ActiveSplit??root);closeOthers.IsEnabled=tabs.Items.Count>1;closeRight.IsEnabled=tabs.Items.IndexOf(tab)<tabs.Items.Count-1;};
        header.ContextMenu=tabMenu;tab.ContextMenu=tabMenu; // Also expose the same actions to keyboard context-menu users.
        header.MouseDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle){CloseTab(tab);e.Handled=true;}};
        var pane=CreatePane(tab,executable,args);info.Pane=pane;if(association!=null)pane.AttachCodex(association,()=>new CodexExecutionWindow(()=>codexAssociations.ToArray(),association){Owner=this}.ShowDialog());terminalHost.Children.Add(pane);
        tabs.Items.Add(tab);tabs.SelectedItem=tab;if(profile!=null&&authentication!=null){info.Forwarding=new SshForwardManager(this,profile);_=info.Forwarding.StartAfterLogin(authentication);}UpdateWorkspace();pane.FocusTerminal();return pane;
    }
    private TerminalPane CreatePane(TabItem tab,string exe,string[] args,SessionTab? specific=null)
    {
        var info=specific??sessions[tab];
        var pane=new TerminalPane(exe,args,s=>{info.Status=s;tab.ToolTip=info.Title+"\n"+(info.Profile?.Endpoint is string endpoint?endpoint+"\n":"")+s;if(tabs.SelectedItem==tab&&ReferenceEquals(Current,info))UpdateWorkspace();},info.WorkingDirectory,info.Authentication?.Environment??info.CodexEnvironment?.Variables??info.LocalEnvironment,info.Profile!=null,info.CodexEnvironment!=null,info.Profile?.HistoryLogging??SessionLogging.FollowGlobal,info.Profile,rawArguments:info.RawArguments);
        pane.IsActivePane=()=>!info.PaneClosed&&ReferenceEquals(Current,info)&&ReferenceEquals(info.Pane,pane);
        pane.SettingsRequested+=OpenSettings;pane.Activated+=()=>ActivatePane(tab,info);pane.UserInputSubmitted+=(text,paste)=>BroadcastInput(info,text,paste);
        pane.WindowActionRequested+=action=>{if(action=="sidebar")ToggleSidebar();else if(action=="fullscreen")ToggleFullscreen();else if(action=="newLocal")OpenLocal();else if(action=="newSsh")EditProfile(null);else if(action=="nextTab")SwitchTab(1);else if(action=="previousTab")SwitchTab(-1);else if(action=="closeTab")CloseTab(tab);else if(action=="moveTabLeft")MoveCurrentTab(-1);else if(action=="moveTabRight")MoveCurrentTab(1);else if(action=="splitColumns")SplitCurrent(true);else if(action=="splitRows")SplitCurrent(false);else if(action=="closePane")CloseCurrentPane();else if(action=="closeEndedPane"){if(ReferenceEquals(info.Pane,pane)&&pane.Stopped&&!info.PaneClosed)ClosePane(tab,info);}else if(action=="broadcast")ConfigureBroadcast();};
        if(info.Authentication is{} paneAuthentication)paneAuthentication.DiagnosticOutput+=pane.AppendClientDiagnostics;
        pane.Started+=()=>{info.Dot.Fill=new SolidColorBrush(Color.FromRgb(72,180,132));};
        pane.ReconnectRequested+=()=>{tabs.SelectedItem=tab;Reconnect();};
        pane.ProcessExited+=code=>{
            bool retry=ReferenceEquals(info.Pane,pane)&&!info.PaneClosed&&info.Authentication?.CanRetryPassword(code)==true;
            info.CodexEnvironment?.Dispose();
            info.Forwarding?.Dispose();info.Authentication?.Dispose();
            info.Association?.Dispose();
            if(info.Profile!=null)foreach(var association in codexAssociations.Where(association=>association.Target.Id==info.Id).ToArray())association.Dispose();
            info.Dot.Fill=code==0?Brushes.Gray:Brushes.DarkOrange;
            if(retry){Dispatcher.BeginInvoke(async()=>await RestartSession(tab,info,true));return;}
            if(code==0&&(!smoke||Environment.GetCommandLineArgs().Contains("--session-exit-ui-test"))&&SettingsStore.Current.CloseOnExit)Dispatcher.BeginInvoke(()=>{if(ReferenceEquals(info.Pane,pane))ClosePane(tab,info);});else UpdateWorkspace();
        };
        return pane;
    }
    private void SwitchTab(int direction){if(tabs.Items.Count>0)tabs.SelectedIndex=(tabs.SelectedIndex+direction+tabs.Items.Count)%tabs.Items.Count;}
    private void DuplicateSession(TabItem tab)
    {
        if(!sessions.TryGetValue(tab,out var info))return;
        if(info.CodexAction!=null){OpenCodex(info.CodexAction,info.WorkingDirectory);return;}
        if(info.Association!=null){AppDialog.Show(this,"请从 Codex 接入选择 SSH 目标以创建新的关联。","Codex SSH 接入");return;}
        if(info.Profile!=null){Connect(info.Profile);return;}
        try{Open(info.Title,info.Executable,info.Arguments,info.Profile is null?null:info.Profile with{},info.WorkingDirectory,localEnvironment:info.LocalEnvironment,rawArguments:info.RawArguments);}
        catch(Exception ex){AppDialog.Show(this,ex.Message,"无法复制会话",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    private void RenameTab(TabItem tab)
    {
        if(!sessions.TryGetValue(tab,out var info))return;
        var dialog=new RenameTabWindow(info.Title){Owner=this};
        if(dialog.ShowDialog()!=true)return;
        info.Title=dialog.TabTitle;info.Label.Text=info.Title;
        tab.ToolTip=info.Title+"\n"+info.Status;RefreshSftpDock();
    }
    private void CloseOtherTabs(TabItem keep)
    {
        var others=tabs.Items.Cast<TabItem>().Where(tab=>tab!=keep).ToArray();
        if((!smoke||Environment.GetCommandLineArgs().Contains("--interactive-ui"))&&SettingsStore.Current.ConfirmClose&&others.Any(tab=>GroupSessions(sessions[tab]).Any(s=>!s.PaneClosed&&s.Pane.Running))&&AppDialog.Show(this,"结束其他标签页中的所有会话？","关闭其他标签页",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        foreach(var tab in others)CloseTab(tab,false);
        tabs.SelectedItem=keep;
    }
    private void CloseTabsToRight(TabItem keep)
    {
        int index=tabs.Items.IndexOf(keep);if(index<0)return;
        var targets=tabs.Items.Cast<TabItem>().Skip(index+1).ToArray();
        if((!smoke||Environment.GetCommandLineArgs().Contains("--interactive-ui"))&&SettingsStore.Current.ConfirmClose&&targets.Any(tab=>GroupSessions(sessions[tab]).Any(s=>!s.PaneClosed&&s.Pane.Running))&&AppDialog.Show(this,"结束右侧标签页中的所有会话？","关闭右侧标签页",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        foreach(var tab in targets)CloseTab(tab,false);
        tabs.SelectedItem=keep;
    }
    private bool fullscreen;private WindowState previousState;
    private void ToggleFullscreen(){if(!fullscreen){previousState=WindowState;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;WindowState=WindowState.Maximized;}else{WindowState=WindowState.Normal;WindowStyle=WindowStyle.SingleBorderWindow;WindowState=previousState;}fullscreen=!fullscreen;}
    private void OpenSessionHistory(TabItem tab){if(!sessions.TryGetValue(tab,out var root))return;var info=root.ActiveSplit??root;var ids=info.SavedHistoryIds.Concat(info.Pane.HistoryIds).ToHashSet();new SessionHistoryWindow(info.Title,info.Pane.ReadScreen,ids){Owner=this}.ShowDialog();}
    private void OpenSessionConfiguration(TabItem tab){if(!sessions.TryGetValue(tab,out var root))return;var info=root.ActiveSplit??root;if(info.Profile!=null)EditProfile(profiles.FirstOrDefault(p=>p.Id==info.Profile.Id)??info.Profile,sessionEdit:true);else{tabs.SelectedItem=tab;if(info.CodexAction!=null||info.Association!=null)OpenCodexSettings();else OpenSettings();}}
    private void OpenSettings()=>new SettingsWindow{Owner=this}.ShowDialog();
    private void OpenForwarding(){if(Current?.Forwarding is {} forwarding)forwarding.Show();else AppDialog.Show(this,"请先打开 SSH 标签。","端口转发管理");}
    private DiagnosticReport CaptureDiagnostics()=>new(1,System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)??"unknown",System.Runtime.InteropServices.RuntimeInformation.OSDescription,Environment.Version.ToString(),NativeTerminalExtensions.Available,System.Diagnostics.Process.GetCurrentProcess().WorkingSet64,AllSessions.Count(),sftpPanels.Count,AllSessions.Select(s=>new DiagnosticTerminal(s.Pane.DiagnosticId,s.Association!=null||s.CodexAction!=null?"codex":s.Profile!=null?"ssh":"local",s.Pane.DiagnosticSnapshot())).ToArray(),DiagnosticLog.Current.Snapshot());
    private void ShowDiagnostics()=>new DiagnosticsWindow(CaptureDiagnostics){Owner=this}.Show();
    internal IEnumerable<ServerProfile> OpenProfiles=>AllSessions.Where(info=>!info.PaneClosed&&info.Profile!=null).Select(info=>info.Profile! with{}).ToArray();
    internal void OpenCodexExecution(Window? owner=null)=>new CodexExecutionWindow(()=>codexAssociations.ToArray(),Current?.Association){Owner=owner??this}.ShowDialog();
    private void OpenCodexSettings()=>new CodexConnectionWindow(action=>OpenCodex(action),()=>AllSessions.Where(info=>!info.PaneClosed&&info.Profile!=null&&info.Pane.Running).Select(info=>new CodexSshTarget(info.Id,info.Title,info.Profile!.Endpoint,info.Profile.Id)).ToArray(),(id,history,execution,preferences)=>OpenSshCodex(id,history,execution,preferences),initialTarget:Current?.Profile!=null?Current.Id:Current?.Association?.Target.Id,ensureLogin:EnsureCodexLogin,launchAgentSsh:(id,history,execution,preferences,selection)=>OpenSshCodex(id,history,execution,preferences,selection)){Owner=this}.ShowDialog();
    private async Task<bool> EnsureCodexLogin(Window owner,CancellationToken token)
    {
        if(await CodexServices.LoggedIn(token))return true;token.ThrowIfCancellationRequested();var executable=CodexIntegration.ResolveExecutable();var directory=CodexIntegration.WorkingDirectory;using var environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,directory);int? exit=null;
        var login=new Window{Owner=owner,Title=L10n.T("Codex 登录"),Width=900,Height=640,WindowStartupLocation=WindowStartupLocation.CenterOwner};using var pane=new TerminalPane(executable,CodexIntegration.TerminalArguments(executable,directory,"login"),_=>{},directory,environment.Variables,false,true);login.Content=pane;pane.ProcessExited+=code=>{exit=code;login.Dispatcher.BeginInvoke(()=>login.Close());};login.ShowDialog();return exit==0&&await CodexServices.LoggedIn(token);
    }
    private void RevokeCodex(){foreach(var association in codexAssociations)association.Dispose();codexAssociations.Clear();}
    private Task<bool> OpenSshCodex(Guid id,bool history,bool execution,CodexExecutionPreferences? preferences=null,CodexAgentSelection? selection=null)
    {
        var info=AllSessions.FirstOrDefault(s=>s.Id==id&&s.Profile!=null&&!s.PaneClosed&&s.Pane.Running)??throw new InvalidOperationException("SSH 会话已关闭，请刷新列表。");
        var chooser=new CodexConversationWindow(info.Profile!.Id,info.Title,()=>AllSessions.Where(s=>s.CodexThreadId!=null).Select(s=>s.CodexThreadId!).ToHashSet(),record=>LaunchSshConversation(id,history,execution,record,preferences,selection),record=>{foreach(var s in AllSessions.Where(s=>s.CodexThreadId==record.Id)){s.Title=record.Title;s.Label.Text=record.Title;}}){Owner=OwnedWindows.OfType<CodexConnectionWindow>().FirstOrDefault(w=>w.IsActive)??(Window)this};chooser.ShowDialog();return Task.FromResult(chooser.Started);
    }
    private async Task<bool> LaunchSshConversation(Guid id,bool history,bool execution,CodexConversation record,CodexExecutionPreferences? preferences=null,CodexAgentSelection? selection=null)

    {
        var info=AllSessions.FirstOrDefault(info=>!info.PaneClosed&&info.Id==id&&info.Profile!=null&&info.Pane.Running);if(info==null)throw new InvalidOperationException("SSH 会话已关闭，请刷新列表。");
        if(AllSessions.Any(s=>s.CodexThreadId==record.Id))throw new InvalidOperationException("该对话已在其他标签中打开。");
        var executable=CodexIntegration.ResolveExecutable();var directory=record.Directory;var baseline=await info.Pane.ReadScreen();
        var association=new CodexSshAssociation(this,info.Profile!,new(id,info.Title,info.Profile!.Endpoint),async()=>await (await Dispatcher.InvokeAsync(()=>info.Pane.ReadScreen())),()=>!info.Pane.Stopped,baseline,history,execution,preferences:preferences,agent:selection?.Agent);
        CodexLaunchEnvironment? environment=null;
        try{environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,directory);environment.Variables["MYTERM_CODEX_PIPE"]=association.PipeName;environment.Variables["MYTERM_CODEX_TOKEN"]=association.Token;codexAssociations.Add(association);var arguments=association.Arguments(directory).ToList();var prompt=arguments[^1];arguments.RemoveAt(arguments.Count-1);arguments.AddRange(["resume",record.Id,prompt]);
            if(selection?.Background==true&&execution){CodexBackgroundServer? backend=new();try{await backend.Start(executable,environment.Variables,association.Arguments(directory),record,CancellationToken.None);association.AttachBackground(backend);arguments=backend.TerminalArguments(arguments.ToArray(),environment.Variables).ToList();backend=null;}catch(Exception ex)when(ex is System.IO.IOException or OperationCanceledException or System.Net.WebSockets.WebSocketException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception or KeyNotFoundException or InvalidOperationException){backend?.Dispose();/* Older CLIs retain the ordinary status-query route and its original grant. */}}
            var launched=Open(record.Title,executable,arguments.ToArray(),workingDirectory:directory,codexEnvironment:environment,association:association);var launchedSession=AllSessions.Single(s=>ReferenceEquals(s.Pane,launched));launchedSession.CodexThreadId=record.Id;_=Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,()=>{if(launchedSession.PaneClosed)return;var tab=sessions.Single(p=>GroupSessions(p.Value).Contains(launchedSession)).Key;tabs.SelectedItem=tab;launched.FocusTerminal();});CodexConversations.Upsert(record with{LastOpened=DateTimeOffset.UtcNow,Servers=record.Servers.Where(s=>s!=info.Profile!.Id).Append(info.Profile!.Id).ToArray()});return true;}
        catch{association.Dispose();environment?.Dispose();throw;}
    }
    private bool OpenCodex(string action="new",string? directory=null)
    {
        CodexLaunchEnvironment? environment=null;
        try{
            var executable=CodexIntegration.ResolveExecutable();directory??=CodexIntegration.WorkingDirectory;
            var arguments=CodexIntegration.TerminalArguments(executable,directory,action);
            environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,directory);
            Open(action=="login"?"Codex 登录":"Codex · "+new DirectoryInfo(directory).Name,executable,arguments,workingDirectory:directory,codexEnvironment:environment,codexAction:action);
            return true;
        }catch(Exception ex){environment?.Dispose();AppDialog.Show(this,ex.Message,"无法启动 Codex",MessageBoxButton.OK,MessageBoxImage.Warning);return false;}
    }

    private void OpenLocal()=>OpenLocal(SettingsStore.Current);
    private void OpenCygwin()=>OpenLocal(SettingsStore.Current with{LocalShell=LocalShell.Cygwin});
    private async void OpenLocal(AppSettings settings){try{settings.Validate();if(settings.LocalShell==LocalShell.Wsl)await WslIntegration.EnsureAvailable(settings);Open((settings.LocalShell switch{LocalShell.Cygwin=>"Cygwin ",LocalShell.Wsl=>"WSL ",_=>"本地终端 "})+(++sequence),settings.ShellPath,settings.ShellArguments,workingDirectory:settings.WorkingDirectory,localEnvironment:settings.LocalShell==LocalShell.Cygwin?CygwinIntegration.EnvironmentFor(settings):null,rawArguments:settings.RawShellArguments);}catch(Exception ex){AppDialog.Show(this,ex.Message,"无法打开本地终端");}}
    private void Connect(){if(servers.SelectedItem is ServerProfile p)Connect(p);}
    private async void Connect(ServerProfile profile,string? suppliedPassword=null)
    {
        SshAuthentication? authentication=null;
        try{var snapshot=profile with{};authentication=await SshAuthentication.Create(snapshot,this,string.IsNullOrEmpty(suppliedPassword)?null:suppliedPassword);Open(snapshot.DisplayName,SshTools.Executable,authentication.Arguments(false),snapshot,authentication:authentication);}
        catch(Exception ex){authentication?.Dispose();AppDialog.Show(this,ex.Message,"无法连接",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    private async void Reconnect()
    {
        if(tabs.SelectedItem is not TabItem tab||Current is not{} info)return;await RestartSession(tab,info);
    }
    private async Task RestartSession(TabItem tab,SessionTab info,bool passwordRetry=false)
    {
        if(!sessions.ContainsKey(tab)||!AllSessions.Contains(info)||!CanRestart(info))return;
        var previous=info.Pane;restarting.Add(info.Id);UpdateWorkspace();
        try{
            if(info.Profile==null){info.SavedHistoryIds.UnionWith(previous.HistoryIds);previous.Dispose();terminalHost.Children.Remove(previous);info.Dot.Fill=Brushes.Gray;info.Pane=CreatePane(tab,info.Executable,info.Arguments,info);terminalHost.Children.Add(info.Pane);ArrangePanes();UpdateWorkspace();info.Pane.FocusTerminal();return;}
            var next=passwordRetry?info.Profile:profiles.FirstOrDefault(p=>p.Id==info.Profile.Id)??info.Profile;var authentication=await SshAuthentication.Create(next,this,passwordRetry:passwordRetry);if(!sessions.ContainsKey(tab)||!AllSessions.Contains(info)||!ReferenceEquals(info.Pane,previous)){authentication.Dispose();return;}info.SavedHistoryIds.UnionWith(previous.HistoryIds);if(sftpPanels.Remove(info.Id,out var oldFiles)){sftpHost.Children.Remove(oldFiles);oldFiles.Dispose();}foreach(var association in codexAssociations.Where(a=>a.Target.Id==info.Id).ToArray())association.Dispose();info.Profile=next with{};previous.Dispose();terminalHost.Children.Remove(previous);info.Forwarding?.Dispose();info.Authentication?.Dispose();info.Authentication=authentication;var args=authentication.Arguments(false);info.Dot.Fill=Brushes.Gray;info.Pane=CreatePane(tab,SshTools.Executable,args,info);terminalHost.Children.Add(info.Pane);ArrangePanes();info.Forwarding=new SshForwardManager(this,info.Profile);_=info.Forwarding.StartAfterLogin(authentication);UpdateWorkspace();info.Pane.FocusTerminal();}
        catch(Exception ex){AppDialog.Show(this,ex.Message,"无法重新连接");}
        finally{restarting.Remove(info.Id);UpdateWorkspace();}
    }
    private void CloseTab(TabItem tab,bool confirm=true)
    {
        if(!sessions.TryGetValue(tab,out var info))return;
        if(confirm&&(!smoke||Environment.GetCommandLineArgs().Contains("--interactive-ui"))&&SettingsStore.Current.ConfirmClose&&GroupSessions(info).Any(s=>!s.PaneClosed&&s.Pane.Running)&&AppDialog.Show(this,"结束“"+info.Title+"”中的会话？","关闭会话",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        // Expose the surviving native HWND before destroying the old one. A
        // DestroyWindow-first handoff exposes WPF's stale backing surface.
        bool selected=ReferenceEquals(tabs.SelectedItem,tab);
        if(selected&&tabs.Items.Count>1){int index=tabs.Items.IndexOf(tab);var next=(TabItem)tabs.Items[index+1<tabs.Items.Count?index+1:index-1];SelectTab(next);terminalHost.UpdateLayout();}
        foreach(var member in GroupSessions(info).Where(s=>!s.PaneClosed).ToArray()){DisposePane(member);member.PaneClosed=true;}
        sessions.Remove(tab);tabs.Items.Remove(tab);if(tabs.Items.Count==0)ArrangePanes();UpdateWorkspace();Current?.Pane.RestoreTerminalFocus();
    }
    private async void EditProfile(ServerProfile? original,bool sessionEdit=false)
    {
        var dialog=new ProfileDialog(original,allowConnect:!sessionEdit,sessionEdit:sessionEdit){Owner=this};
        if(dialog.ShowDialog()!=true)return;
        var candidate=profiles.ToList();
        int index=original==null?-1:candidate.FindIndex(p=>p.Id==original.Id);if(index<0)candidate.Add(dialog.Result!);else candidate[index]=dialog.Result!;
        if(!Commit(candidate))return;
        foreach(var info in AllSessions.Where(info=>!info.PaneClosed&&info.Profile?.Id==dialog.Result!.Id))info.Pane.ApplyAppearance(dialog.Result!);
        try{await dialog.SaveHopCredentials();if(dialog.ClearSavedPassword)SshCredentialStore.Default.DeleteProfile(dialog.Result!.Id);if(dialog.PasswordToSave.Length>0){var identity=await SshIdentity.Resolve(dialog.Result!);SshCredentialStore.Default.Save(identity.Scope(dialog.Result!)+":password",dialog.Result!.Id,dialog.Result.DisplayName,identity.User+"@"+identity.Host+":"+identity.Port,dialog.PasswordToSave);}}
        catch(Exception ex){AppDialog.Show(this,"连接已保存，但密码保存失败："+ex.Message,"SSH 密码");}
        servers.SelectedItem=dialog.Result;if(dialog.ConnectRequested)Connect(dialog.Result!,dialog.SuppliedPassword);
    }
    private void Duplicate(){if(servers.SelectedItem is not ServerProfile p)return;var copy=p with{Id=Guid.NewGuid(),Name=p.DisplayName+" 副本"};if(Commit(profiles.Append(copy).ToList()))servers.SelectedItem=copy;}
    private void Delete()
    {
        if(servers.SelectedItem is not ServerProfile p)return;
        if(AppDialog.Show(this,"删除“"+p.DisplayName+"”？已打开的会话不受影响。","删除连接",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        if(Commit(profiles.Where(x=>x.Id!=p.Id).ToList()))try{SshCredentialStore.Default.DeleteProfile(p.Id);}catch(Exception ex){SetStatus("连接已删除，密码清理失败："+ex.Message);}
    }
    private bool Commit(List<ServerProfile> candidate)
    {
        if(!CanWriteProfiles())return false;
        try{ProfileStore.Save(candidate);profiles.Clear();foreach(var p in candidate)profiles.Add(p);SetStatus("配置已保存");return true;}
        catch(Exception ex){AppDialog.Show(this,ex.Message,"保存失败");return false;}
    }
    private bool CanWriteProfiles()
    {
        if(profileLoadError==null)return true;
        AppDialog.Show(this,profileLoadError+"\n\n为保护现有连接，已暂停保存和导出。请修复或备份后移走以下文件，再重新启动应用：\n"+ProfileStore.DefaultPath,"连接配置需要修复",MessageBoxButton.OK,MessageBoxImage.Warning);
        return false;
    }
    private void Import()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Filter=L10n.T("MyTerm Windows 配置 (*.json)|*.json")};
        if(picker.ShowDialog(this)!=true)return;
        try{var imported=ProfileStore.Load(picker.FileName);foreach(var p in imported)p.Validate();if(imported.Select(p=>p.Id).Distinct().Count()!=imported.Count)throw new InvalidDataException("包含重复的连接 ID。");
            Commit(profiles.Concat(imported.Where(p=>profiles.All(x=>x.Id!=p.Id))).ToList());
        }catch(Exception ex){AppDialog.Show(this,ex.Message,"导入失败");}
    }
    private void Export()
    {
        if(!CanWriteProfiles())return;
        var picker=new Microsoft.Win32.SaveFileDialog{Filter=L10n.T("MyTerm Windows 配置 (*.json)|*.json"),FileName="myterm-windows-servers.json"};
        if(picker.ShowDialog(this)!=true)return;
        try{ProfileStore.Save(profiles,picker.FileName);SetStatus("配置已导出，不包含密码和私钥内容。");}catch(Exception ex){AppDialog.Show(this,ex.Message,"导出失败");}
    }
    private void ImportSsh()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Title=L10n.T("选择 OpenSSH 配置文件"),FileName=File.Exists(SshTools.DefaultConfig)?SshTools.DefaultConfig:"",Filter=L10n.T("SSH 配置|*.*")};
        if(picker.ShowDialog(this)!=true)return;
        try{
            var aliases=SshTools.Aliases(picker.FileName);
            if(aliases.Count==0){AppDialog.Show(this,"未找到可导入的命名 Host 别名；通配规则仍由 OpenSSH 在连接时读取。","SSH 配置");return;}
            var dialog=new AliasPicker(aliases){Owner=this};if(dialog.ShowDialog()!=true)return;
            var config=Path.GetFullPath(picker.FileName).Equals(Path.GetFullPath(SshTools.DefaultConfig),StringComparison.OrdinalIgnoreCase)?"":picker.FileName;
            var candidate=profiles.ToList();
            foreach(var host in dialog.Selected)if(candidate.All(p=>p.Host!=host||p.ConfigFile!=config))candidate.Add(new ServerProfile{Name=host,Host=host,ConfigFile=config,Group="SSH 配置"});
            Commit(candidate);
        }catch(Exception ex){AppDialog.Show(this,ex.Message,"导入失败");}
    }
    private async Task Smoke()
    {
        var report=Path.Combine(AppContext.BaseDirectory,"smoke-result.txt");
        try{
            if(tabs.Items.Count!=0||startPage.Visibility!=Visibility.Visible)throw new Exception("Startup must show the start page without spawning a process.");
            var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var text=new System.Text.StringBuilder();var pane=Open("界面验证",Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);
            pane.ObservedOutput+=s=>{text.Append(s);if(text.ToString().Contains("MYTERM_NATIVE_OK"))done.TrySetResult(true);};
            pane.Started+=()=>pane.SendInput("echo MYTERM_NATIVE_OK\r");
            if(await Task.WhenAny(done.Task,Task.Delay(30000))!=done.Task){
                string renderer=pane.DiagnosticState;
                throw new Exception((pane.InitializationError??"No terminal output")+"; "+pane.DiagnosticState+"; status="+Current?.Status+"; renderer="+renderer);
            }
            await Task.Delay(300);if(!(await pane.ReadScreen()).Contains("MYTERM_NATIVE_OK"))throw new Exception("Terminal display buffer is missing output.");
            
            var secondDone=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var secondText=new System.Text.StringBuilder();
            var second=Open("Second terminal",Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);
            second.ObservedOutput+=s=>{secondText.Append(s);if(secondText.ToString().Contains("MYTERM_SECOND_OK"))secondDone.TrySetResult(true);};
            second.Started+=()=>second.SendInput("echo MYTERM_SECOND_OK\r");
            if(await Task.WhenAny(secondDone.Task,Task.Delay(15000))!=secondDone.Task)throw new Exception(second.InitializationError??"Second terminal did not start");
            tabs.SelectedIndex=0;await Task.Delay(300);
            var firstScreen=await pane.ReadScreen();
            if(!firstScreen.Contains("MYTERM_NATIVE_OK")||firstScreen.Contains("MYTERM_SECOND_OK"))throw new Exception("Tab isolation failed");
            await CheckTabTheme();
            await DesktopChecks.Run(this,pane,second);
            await TerminalRenderingChecks.Run(this);
            if(System.Diagnostics.Process.GetCurrentProcess().Modules.Cast<System.Diagnostics.ProcessModule>().Any(module=>module.ModuleName.Contains("WebView2",StringComparison.OrdinalIgnoreCase)))throw new Exception("Browser module loaded in native application");
            await CheckMenus();
            SwitchTab(1);if(tabs.SelectedIndex!=1)throw new Exception("Next tab shortcut target");SwitchTab(-1);if(tabs.SelectedIndex!=0)throw new Exception("Previous tab shortcut target");SwitchTab(-1);if(tabs.SelectedIndex!=1)throw new Exception("Reverse tab wrap");
            if(mainMenu.Items.Count!=5||settingsButton.Parent is not MenuItem||importButton.Parent is not MenuItem||diagnosticsMenu.Parent is not MenuItem||aboutMenu.Parent is not MenuItem)throw new Exception("Windows command menu structure is incomplete");
            var expectedMenus=new[]{"配置(_C)","会话(_S)","编辑(_E)","视图(_V)","帮助(_H)"};if(!mainMenu.Items.OfType<MenuItem>().Select(item=>(string)item.Header).SequenceEqual(expectedMenus.Select(L10n.T)))throw new Exception("Menu order differs from configuration/session/edit/view/help");
            var toolbarBefore=SettingsStore.Current.ShowToolbar;
            foreach(var toggle in new[]{toggleToolbarMenu,toggleStatusbarMenu}){toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if((toggle==toggleToolbarMenu?commandToolbar.Visibility:statusbar.Visibility)!=Visibility.Collapsed)throw new Exception("View toggle did not hide its target");toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if((toggle==toggleToolbarMenu?commandToolbar.Visibility:statusbar.Visibility)!=Visibility.Visible)throw new Exception("View toggle did not restore its target");}
            if(!SettingsStore.LoadFrom(SettingsStore.FilePath).ShowToolbar)throw new Exception("Toolbar visibility was not persisted");SettingsStore.Save(SettingsStore.Current with{ShowToolbar=toolbarBefore});if(commandToolbar.Visibility!=(toolbarBefore?Visibility.Visible:Visibility.Collapsed))throw new Exception("Toolbar visibility was not restored");
            if(quickForwardButton.IsEnabled||sftpButton.IsEnabled)throw new Exception("SSH-only commands must be unavailable without a selected SSH server");
            if(codexButton.Visibility!=Visibility.Visible||sftpButton.Visibility!=Visibility.Visible)throw new Exception("Codex/SFTP toolbar entry missing");
            var rename=new RenameTabWindow("Original"){Owner=this};
            rename.Loaded+=(_,_)=>{var content=(StackPanel)rename.Content;content.Children.OfType<TextBox>().Single().Text="新的标签页";content.Children.OfType<StackPanel>().Single().Children.OfType<Button>().Single(button=>button.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
            if(rename.ShowDialog()!=true||rename.TabTitle!="新的标签页")throw new Exception("Tab rename dialog");
            var connectionWindow=new CodexConnectionWindow(_=>false){Owner=this};connectionWindow.Loaded+=(_,_)=>{var categories=(ListBox)connectionWindow.FindName("codexCategories");if(categories.Items.Count!=3)throw new Exception("Codex configuration requires three workflow sections");for(int i=0;i<3;i++){categories.SelectedIndex=i;connectionWindow.UpdateLayout();}connectionWindow.Close();};connectionWindow.ShowDialog();
            using(var panel=new SftpPanel(new ServerProfile{Name="SFTP 界面验证",Host="example.invalid"},"Synthetic SSH")){var shell=new Window{Owner=this,Content=panel};shell.Loaded+=(_,_)=>shell.Close();shell.ShowDialog();}
            var forwardWindow=new ForwardManagerWindow(new[]{new ForwardRuntime(this,new ServerProfile{Host="example.invalid"},new PortForward(),CancellationToken.None)}){Owner=this};forwardWindow.Loaded+=(_,_)=>{forwardWindow.Close();};forwardWindow.ShowDialog();
            var passwordControl=new RevealablePasswordBox();var passwordPreview=new Window{Owner=this,Width=500,Height=160,Content=passwordControl};passwordPreview.Loaded+=(_,_)=>{passwordControl.Password="SYNTHETIC_REVEAL_VALUE";if(passwordControl.IsRevealed)throw new Exception("Password input is visible by default");passwordControl.IsRevealed=true;var row=(Grid)passwordControl.Content;var visible=row.Children.OfType<TextBox>().Single();if(visible.Visibility!=Visibility.Visible||visible.Text!="SYNTHETIC_REVEAL_VALUE")throw new Exception("Password reveal did not display current input");visible.Text="SYNTHETIC_EDITED_VALUE";passwordControl.HidePassword();if(passwordControl.Password!="SYNTHETIC_EDITED_VALUE"||visible.Text.Length!=0||visible.Visibility==Visibility.Visible)throw new Exception("Password reveal/hide loses input or retains visible text");passwordControl.IsRevealed=true;typeof(Window).GetMethod("OnDeactivated",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(passwordPreview,new object[]{EventArgs.Empty});if(passwordControl.IsRevealed||visible.Text.Length!=0)throw new Exception("Deactivation must hide password text");passwordControl.IsRevealed=true;passwordPreview.Close();};passwordPreview.ShowDialog();if(passwordControl.IsRevealed||passwordControl.Password!="SYNTHETIC_EDITED_VALUE")throw new Exception("Closing password input must hide it while preserving the submitted answer");passwordControl.Clear();
            var revealProfile=new ServerProfile{Name="Synthetic credential view",Host="example.invalid",User="fixture"};var revealIdentity=new SshIdentity(revealProfile.Host,revealProfile.User,22,"");var revealAccount=revealIdentity.Scope(revealProfile)+":password";SshCredentialStore.Default.Save(revealAccount,revealProfile.Id,revealProfile.Name,revealProfile.Endpoint,"SYNTHETIC_STORED_SECRET");
            try{var credentials=new CredentialWindow{Owner=this};credentials.Loaded+=(_,_)=>{var all=new List<DependencyObject>();void Walk(DependencyObject node){all.Add(node);for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);i++)Walk(System.Windows.Media.VisualTreeHelper.GetChild(node,i));}Walk(credentials);var list=all.OfType<ListView>().Single();list.SelectedIndex=0;var revealButton=all.OfType<Button>().Single(button=>button.Name=="revealStoredPassword");revealButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));var plain=all.OfType<TextBox>().Single();if(plain.Text!="SYNTHETIC_STORED_SECRET"||plain.Visibility!=Visibility.Visible)throw new Exception("Stored-password view did not decrypt the explicit selection");typeof(Window).GetMethod("OnDeactivated",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(credentials,new object[]{EventArgs.Empty});if(plain.Text.Length!=0||plain.Visibility==Visibility.Visible)throw new Exception("Stored-password view was not cleared on deactivation");revealButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));list.SelectedIndex=-1;if(plain.Text.Length!=0||plain.Visibility==Visibility.Visible)throw new Exception("Changing credential selection must clear revealed text");credentials.Close();};credentials.ShowDialog();}finally{SshCredentialStore.Default.Delete(revealAccount);}
            var keyFixture=Path.Combine(Path.GetTempPath(),"MyTermPermissionUi-"+Guid.NewGuid().ToString("N"));File.WriteAllText(keyFixture,"-----BEGIN OPENSSH PRIVATE KEY-----\nSYNTHETIC_UI_FIXTURE\n-----END OPENSSH PRIVATE KEY-----\n");
            try{var permissionWindow=new SshKeyPermissionWindow(keyFixture){Owner=this};permissionWindow.Loaded+=(_,_)=>{L10n.Refresh();permissionWindow.Close();};permissionWindow.ShowDialog();}finally{File.Delete(keyFixture);}
            foreach(var manager in new Window[]{new SshKeyWindow(),new CredentialWindow(),new JumpManagerWindow(),new HistoryWindow()}){manager.Owner=this;manager.Loaded+=(_,_)=>{var pending=new Stack<DependencyObject>();pending.Push(manager);Button? done=null;while(pending.Count>0){var control=pending.Pop();if(control is Button button&&button.IsDefault&&button.IsCancel)done=button;for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(control);i++)pending.Push(System.Windows.Media.VisualTreeHelper.GetChild(control,i));}if(done==null)throw new Exception("Management window has no explicit Done button");done.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};manager.ShowDialog();}
            var profileWindow=new ProfileDialog(new ServerProfile{Name="密码配置验证",Host="example.invalid",Authentication=AuthenticationMode.Password}){Owner=this};profileWindow.Loaded+=(_,_)=>{profileWindow.Close();};profileWindow.ShowDialog();
            var languageSettings=SettingsStore.Current;SettingsStore.Save(languageSettings with{Language=InterfaceLanguage.English});L10n.Refresh();if(toolbarLocalLabel.Text!=L10n.T("新建终端")||toolbarExecutionLabel.Text!=L10n.T("执行授权")||(string)((MenuItem)mainMenu.Items[0]).Header!="_Configuration")throw new Exception("English toolbar localization failed");var toolsMenu=(MenuItem)mainMenu.Items[0];toolsMenu.IsSubmenuOpen=true;await Task.Delay(150);toolsMenu.IsSubmenuOpen=false;SettingsStore.Save(languageSettings with{Language=InterfaceLanguage.Chinese});L10n.Refresh();if(toolbarLocalLabel.Text!="新建终端"||toolbarExecutionLabel.Text!="执行授权")throw new Exception("Chinese toolbar localization failed");SettingsStore.Save(languageSettings);
            second.Dispose();pane.Dispose();File.WriteAllText(report,"PASS start page, independent tabs, settings persistence/live apply/cancel, Codex settings preservation, native key mappings, forward/reverse tab switching, rename dialog, Codex configuration/SSH association/local-work UI, management Done buttons, password reveal/edit/hide/deactivation/close, private-key permission UI, ordered five-menu navigation and view toggles, English/Chinese switching, native search/selection and first-frame palettes, 120 pasted lines, 4000 Unicode output lines, final output drain");
            exitMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        }catch(Exception ex){File.WriteAllText(report,"FAIL "+ex);Application.Current.Shutdown(1);}
    }
}
