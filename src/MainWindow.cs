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
    private CodexChatPane? codexChat;
    private sealed class SessionTab { public required TerminalPane Pane;public ServerProfile? Profile;public required string Title;public required Ellipse Dot;public required TextBlock Label;public required string Executable;public required string[] Arguments;public string? WorkingDirectory;public CodexLaunchEnvironment? CodexEnvironment;public string? CodexAction;public string Status="正在启动"; }
    private SessionTab? Current=>tabs.SelectedItem is TabItem tab&&sessions.TryGetValue(tab,out var s)?s:null;
    public MainWindow(bool smoke=false)
    {
        this.smoke=smoke;InitializeComponent();
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
        var view=CollectionViewSource.GetDefaultView(profiles);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ServerProfile.GroupName)));
        view.SortDescriptions.Add(new SortDescription(nameof(ServerProfile.GroupName),ListSortDirection.Ascending));
        view.Filter=o=>o is ServerProfile p&&(p.DisplayName+" "+p.Endpoint+" "+p.Group).Contains(search.Text,StringComparison.OrdinalIgnoreCase);
        servers.ItemsSource=profiles;search.TextChanged+=(_,_)=>view.Refresh();
        settingsButton.Click+=(_,_)=>OpenSettings();
        codexButton.Click+=(_,_)=>OpenCodexSettings();codexChatButton.Click+=(_,_)=>ToggleCodexChat();
        addButton.Click+=(_,_)=>EditProfile(null);startSshButton.Click+=(_,_)=>EditProfile(null);
        localButton.Click+=(_,_)=>OpenLocal();startLocalButton.Click+=(_,_)=>OpenLocal();
        importButton.Click+=(_,_)=>Import();exportButton.Click+=(_,_)=>Export();
        importSshButton.Click+=(_,_)=>ImportSsh();connectButton.Click+=(_,_)=>Connect();
        sidebarButton.Click+=(_,_)=>ToggleSidebar();reconnectButton.Click+=(_,_)=>Reconnect();
        var menu=new ContextMenu();
        AddMenu(menu,"新建 SSH 连接…",()=>EditProfile(null));AddMenu(menu,"打开本地终端",OpenLocal);
        menu.Items.Add(new Separator());AddMenu(menu,"设置…",OpenSettings);
        menu.Items.Add(new Separator());AddMenu(menu,"Codex 接入…",OpenCodexSettings);AddMenu(menu,"启动本地 Codex",()=>OpenCodex());AddMenu(menu,"Codex 对话侧栏",ToggleCodexChat);
        newButton.Click+=(_,_)=>{menu.PlacementTarget=newButton;menu.IsOpen=true;};
        var context=new ContextMenu();AddMenu(context,"连接",Connect);AddMenu(context,"编辑连接…",()=>EditProfile(servers.SelectedItem as ServerProfile));AddMenu(context,"复制连接",Duplicate);context.Items.Add(new Separator());AddMenu(context,"删除连接",Delete);
        servers.ContextMenu=context;
        servers.PreviewMouseRightButtonDown+=(_,e)=>{if(ItemsControl.ContainerFromElement(servers,e.OriginalSource as DependencyObject) is ListBoxItem item)item.IsSelected=true;};
        servers.MouseDoubleClick+=(_,_)=>Connect();
        servers.SelectionChanged+=(_,_)=>connectButton.IsEnabled=servers.SelectedItem!=null;
        connectButton.IsEnabled=false;
        tabs.SelectionChanged+=(_,e)=>{if(e.Source==tabs){UpdateWorkspace();Dispatcher.BeginInvoke(()=>Current?.Pane.FocusTerminal());}};
        PreviewKeyDown+=(_,e)=>{
            if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.OemComma){OpenSettings();e.Handled=true;}
            else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.S){ToggleSidebar();e.Handled=true;}
            else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.N){EditProfile(null);e.Handled=true;}
            else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.T){OpenLocal();e.Handled=true;}
            else if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.W){if(tabs.SelectedItem is TabItem tab)CloseTab(tab);e.Handled=true;}
            else if((Keyboard.Modifiers==ModifierKeys.Control||Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift))&&e.Key==Key.Tab){SwitchTab(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?-1:1);e.Handled=true;}
        };
        Closing+=(_,e)=>{
            if(!smoke&&SettingsStore.Current.ConfirmClose&&sessions.Values.Any(s=>s.Pane.Running)&&MessageBox.Show(this,"关闭窗口将结束所有会话。继续？","MyTerm",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes){e.Cancel=true;return;}
            if(!smoke&&SettingsStore.Current.ConfirmClose&&codexChat?.Busy==true&&MessageBox.Show(this,"Codex 正在生成回复，结束并关闭窗口？","MyTerm",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes){e.Cancel=true;return;}
            codexChat?.Dispose();foreach(var s in sessions.Values){s.Pane.Dispose();s.CodexEnvironment?.Dispose();}
        };
        if(!smoke)try{foreach(var p in ProfileStore.Load())profiles.Add(p);}catch(Exception ex){profileLoadError="配置读取失败，原文件保留："+ex.Message;}
        UpdateWorkspace();
        Loaded+=async(_,_)=>{if(smoke)await Smoke();};
    }
    private static void AddMenu(ContextMenu menu,string title,Action action){var item=new MenuItem{Header=title};item.Click+=(_,_)=>action();menu.Items.Add(item);}
    private void ToggleSidebar(){bool visible=sidebar.Visibility==Visibility.Visible;sidebar.Visibility=visible?Visibility.Collapsed:Visibility.Visible;sideColumn.Width=new GridLength(visible?0:240);}
    private void SetStatus(string text){status.Text=text;status.ToolTip=text;}
    private void UpdateWorkspace()
    {
        startPage.Visibility=tabs.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
        reconnectButton.Visibility=Current is {Profile:not null} s&&s.Pane.Stopped?Visibility.Visible:Visibility.Collapsed;
        SetStatus(Current?.Status??profileLoadError??"就绪");
    }
    private TerminalPane Open(string title,string executable,string[] args,ServerProfile? profile=null,string? workingDirectory=null,CodexLaunchEnvironment? codexEnvironment=null,string? codexAction=null)
    {
        var tab=new TabItem();var dot=new Ellipse{Width=6,Height=6,Fill=Brushes.Gray,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,7,0)};
        var header=new StackPanel{Orientation=Orientation.Horizontal};
        var label=new TextBlock{Text=title,MaxWidth=180,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        header.Children.Add(dot);header.Children.Add(label);
        var close=new Button{Content="×",Padding=new Thickness(5,0,5,0),MinHeight=21,Margin=new Thickness(10,0,0,0),Style=(Style)FindResource("GhostButton"),ToolTip="关闭会话"};close.Click+=(_,_)=>CloseTab(tab);
        header.Children.Add(close);tab.Header=header;
        var info=new SessionTab{Pane=null!,Profile=profile,Title=title,Dot=dot,Label=label,Executable=executable,Arguments=args.ToArray(),WorkingDirectory=workingDirectory??(profile==null?SettingsStore.Current.WorkingDirectory:null),CodexEnvironment=codexEnvironment,CodexAction=codexAction};sessions[tab]=info;
        var tabMenu=new ContextMenu();
        AddMenu(tabMenu,"重命名标签页…",()=>RenameTab(tab));
        AddMenu(tabMenu,"复制会话",()=>DuplicateSession(tab));
        tabMenu.Items.Add(new Separator());AddMenu(tabMenu,"关闭标签页 · Ctrl+Shift+W",()=>CloseTab(tab));
        var closeOthers=new MenuItem{Header="关闭其他标签页"};closeOthers.Click+=(_,_)=>CloseOtherTabs(tab);tabMenu.Items.Add(closeOthers);
        tabMenu.Opened+=(_,_)=>closeOthers.IsEnabled=tabs.Items.Count>1;
        header.ContextMenu=tabMenu;
        header.MouseDown+=(_,e)=>{if(e.ChangedButton==MouseButton.Middle){CloseTab(tab);e.Handled=true;}};
        var pane=CreatePane(tab,executable,args);info.Pane=pane;tab.Content=pane;
        tabs.Items.Add(tab);tabs.SelectedItem=tab;UpdateWorkspace();return pane;
    }
    private TerminalPane CreatePane(TabItem tab,string exe,string[] args)
    {
        var info=sessions[tab];
        var pane=new TerminalPane(exe,args,s=>{info.Status=s;tab.ToolTip=info.Title+"\n"+(info.Profile?.Endpoint is string endpoint?endpoint+"\n":"")+s;if(tabs.SelectedItem==tab)UpdateWorkspace();},info.WorkingDirectory,info.CodexEnvironment?.Variables);
        pane.SettingsRequested+=OpenSettings;
        pane.WindowActionRequested+=action=>{if(action=="fullscreen")ToggleFullscreen();else if(action=="newLocal")OpenLocal();else if(action=="nextTab")SwitchTab(1);else if(action=="previousTab")SwitchTab(-1);else if(action=="closeTab")CloseTab(tab);};
        pane.Started+=()=>{info.Dot.Fill=new SolidColorBrush(Color.FromRgb(72,180,132));};
        pane.ReconnectRequested+=()=>{tabs.SelectedItem=tab;Reconnect();};
        pane.ProcessExited+=code=>{
            info.CodexEnvironment?.Dispose();
            info.Dot.Fill=code==0?Brushes.Gray:Brushes.DarkOrange;
            if(code==0&&!smoke&&SettingsStore.Current.CloseOnExit)Dispatcher.BeginInvoke(()=>CloseTab(tab,false));else UpdateWorkspace();
        };
        return pane;
    }
    private void SwitchTab(int direction){if(tabs.Items.Count>0)tabs.SelectedIndex=(tabs.SelectedIndex+direction+tabs.Items.Count)%tabs.Items.Count;}
    private void DuplicateSession(TabItem tab)
    {
        if(!sessions.TryGetValue(tab,out var info))return;
        if(info.CodexAction!=null){OpenCodex(info.CodexAction,info.WorkingDirectory);return;}
        try{Open(info.Title,info.Executable,info.Arguments,info.Profile is null?null:info.Profile with{},info.WorkingDirectory);}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"无法复制会话",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    private void RenameTab(TabItem tab)
    {
        if(!sessions.TryGetValue(tab,out var info))return;
        var dialog=new RenameTabWindow(info.Title){Owner=this};
        if(dialog.ShowDialog()!=true)return;
        info.Title=dialog.TabTitle;info.Label.Text=info.Title;
        tab.ToolTip=info.Title+"\n"+info.Status;
    }
    private void CloseOtherTabs(TabItem keep)
    {
        var others=tabs.Items.Cast<TabItem>().Where(tab=>tab!=keep).ToArray();
        if(!smoke&&SettingsStore.Current.ConfirmClose&&others.Any(tab=>sessions[tab].Pane.Running)&&MessageBox.Show(this,"结束其他标签页中的所有会话？","关闭其他标签页",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        foreach(var tab in others)CloseTab(tab,false);
        tabs.SelectedItem=keep;
    }
    private bool fullscreen;private WindowState previousState;
    private void ToggleFullscreen(){if(!fullscreen){previousState=WindowState;WindowState=WindowState.Normal;WindowStyle=WindowStyle.None;WindowState=WindowState.Maximized;}else{WindowState=WindowState.Normal;WindowStyle=WindowStyle.SingleBorderWindow;WindowState=previousState;}fullscreen=!fullscreen;}
    private void OpenSettings()=>new SettingsWindow{Owner=this}.ShowDialog();
    private void OpenCodexSettings()=>new CodexConnectionWindow(action=>OpenCodex(action)){Owner=this}.ShowDialog();
    private bool OpenCodex(string action="new",string? directory=null)
    {
        CodexLaunchEnvironment? environment=null;
        try{
            var executable=CodexIntegration.ResolveExecutable();directory??=CodexIntegration.WorkingDirectory;
            var arguments=CodexIntegration.TerminalArguments(executable,directory,action);
            environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,directory);
            Open(action=="login"?"Codex 登录":"Codex · "+new DirectoryInfo(directory).Name,executable,arguments,workingDirectory:directory,codexEnvironment:environment,codexAction:action);
            return true;
        }catch(Exception ex){environment?.Dispose();MessageBox.Show(this,ex.Message,"无法启动 Codex",MessageBoxButton.OK,MessageBoxImage.Warning);return false;}
    }
    private void ToggleCodexChat()
    {
        bool show=codexHost.Visibility!=Visibility.Visible;
        if(show&&codexChat==null){codexChat=new CodexChatPane(OpenCodexSettings,()=>OpenCodex());codexHost.Child=codexChat;}
        codexHost.Visibility=show?Visibility.Visible:Visibility.Collapsed;codexDividerColumn.Width=new GridLength(show?5:0);codexColumn.Width=new GridLength(show?360:0);
    }
    private void OpenLocal(){try{var settings=SettingsStore.Current;settings.Validate();Open("本地终端 "+(++sequence),settings.ShellPath,settings.ShellArguments);}catch(Exception ex){MessageBox.Show(this,ex.Message,"无法打开本地终端");}}
    private void Connect(){if(servers.SelectedItem is ServerProfile p)Connect(p);}
    private void Connect(ServerProfile profile)
    {
        try{Open(profile.DisplayName,SshTools.Executable,profile.SshArguments(),profile with{});}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"无法连接",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    private void Reconnect()
    {
        if(tabs.SelectedItem is not TabItem tab||!sessions.TryGetValue(tab,out var info)||info.Profile==null||!info.Pane.Stopped)return;
        try{var args=info.Profile.SshArguments();info.Pane.Dispose();info.Dot.Fill=Brushes.Gray;info.Pane=CreatePane(tab,SshTools.Executable,args);tab.Content=info.Pane;UpdateWorkspace();}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"无法重新连接");}
    }
    private void CloseTab(TabItem tab,bool confirm=true)
    {
        if(!sessions.TryGetValue(tab,out var info))return;
        if(confirm&&!smoke&&SettingsStore.Current.ConfirmClose&&info.Pane.Running&&MessageBox.Show(this,"结束“"+info.Title+"”中的会话？","关闭会话",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
        info.Pane.Dispose();info.CodexEnvironment?.Dispose();sessions.Remove(tab);tabs.Items.Remove(tab);UpdateWorkspace();
    }
    private void EditProfile(ServerProfile? original)
    {
        var dialog=new ProfileDialog(original){Owner=this};
        if(dialog.ShowDialog()!=true)return;
        var candidate=profiles.ToList();
        if(original==null)candidate.Add(dialog.Result!);else candidate[candidate.IndexOf(original)]=dialog.Result!;
        if(!Commit(candidate))return;
        servers.SelectedItem=dialog.Result;if(dialog.ConnectRequested)Connect(dialog.Result!);
    }
    private void Duplicate(){if(servers.SelectedItem is not ServerProfile p)return;Commit(profiles.Append(p with{Id=Guid.NewGuid(),Name=p.DisplayName+" 副本"}).ToList());}
    private void Delete()
    {
        if(servers.SelectedItem is not ServerProfile p)return;
        if(MessageBox.Show(this,"删除“"+p.DisplayName+"”？已打开的会话不受影响。","删除连接",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        Commit(profiles.Where(x=>x.Id!=p.Id).ToList());
    }
    private bool Commit(List<ServerProfile> candidate)
    {
        if(!CanWriteProfiles())return false;
        try{ProfileStore.Save(candidate);profiles.Clear();foreach(var p in candidate)profiles.Add(p);SetStatus("配置已保存");return true;}
        catch(Exception ex){MessageBox.Show(this,ex.Message,"保存失败");return false;}
    }
    private bool CanWriteProfiles()
    {
        if(profileLoadError==null)return true;
        MessageBox.Show(this,profileLoadError+"\n\n为保护现有连接，已暂停保存和导出。请修复或备份后移走以下文件，再重新启动应用：\n"+ProfileStore.DefaultPath,"连接配置需要修复",MessageBoxButton.OK,MessageBoxImage.Warning);
        return false;
    }
    private void Import()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Filter="MyTerm Windows 配置 (*.json)|*.json"};
        if(picker.ShowDialog(this)!=true)return;
        try{var imported=ProfileStore.Load(picker.FileName);foreach(var p in imported)p.Validate();if(imported.Select(p=>p.Id).Distinct().Count()!=imported.Count)throw new InvalidDataException("包含重复的连接 ID。");
            Commit(profiles.Concat(imported.Where(p=>profiles.All(x=>x.Id!=p.Id))).ToList());
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"导入失败");}
    }
    private void Export()
    {
        if(!CanWriteProfiles())return;
        var picker=new Microsoft.Win32.SaveFileDialog{Filter="MyTerm Windows 配置 (*.json)|*.json",FileName="myterm-windows-servers.json"};
        if(picker.ShowDialog(this)!=true)return;
        try{ProfileStore.Save(profiles,picker.FileName);SetStatus("配置已导出，不包含密码和私钥内容。");}catch(Exception ex){MessageBox.Show(this,ex.Message,"导出失败");}
    }
    private void ImportSsh()
    {
        var picker=new Microsoft.Win32.OpenFileDialog{Title="选择 OpenSSH 配置文件",FileName=File.Exists(SshTools.DefaultConfig)?SshTools.DefaultConfig:"",Filter="SSH 配置|*.*"};
        if(picker.ShowDialog(this)!=true)return;
        try{
            var aliases=SshTools.Aliases(picker.FileName);
            if(aliases.Count==0){MessageBox.Show(this,"未找到可导入的命名 Host 别名；通配规则仍由 OpenSSH 在连接时读取。","SSH 配置");return;}
            var dialog=new AliasPicker(aliases){Owner=this};if(dialog.ShowDialog()!=true)return;
            var config=Path.GetFullPath(picker.FileName).Equals(Path.GetFullPath(SshTools.DefaultConfig),StringComparison.OrdinalIgnoreCase)?"":picker.FileName;
            var candidate=profiles.ToList();
            foreach(var host in dialog.Selected)if(candidate.All(p=>p.Host!=host||p.ConfigFile!=config))candidate.Add(new ServerProfile{Name=host,Host=host,ConfigFile=config,Group="SSH 配置"});
            Commit(candidate);
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"导入失败");}
    }
    private async Task Smoke()
    {
        var report=Path.Combine(AppContext.BaseDirectory,"smoke-result.txt");
        try{
            if(tabs.Items.Count!=0||startPage.Visibility!=Visibility.Visible)throw new Exception("Startup must show the start page without spawning a process.");
            var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var text=new System.Text.StringBuilder();var pane=Open("界面验证",Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);
            pane.ObservedOutput+=s=>{text.Append(s);if(text.ToString().Contains("MYTERM_WEBVIEW_OK"))done.TrySetResult(true);};
            pane.Started+=()=>pane.SendInput("echo MYTERM_WEBVIEW_OK\r");
            if(await Task.WhenAny(done.Task,Task.Delay(30000))!=done.Task){
                string renderer="";try{renderer=await pane.EvaluateForCheck("JSON.stringify({state:document.readyState,terminal:typeof terminal,html:document.body.innerHTML.slice(0,1500)})");await pane.Capture(Path.Combine(AppContext.BaseDirectory,"terminal-failure.png"));}catch(Exception diagnostic){renderer=diagnostic.Message;}
                throw new Exception((pane.InitializationError??"No terminal output")+"; "+pane.DiagnosticState+"; status="+Current?.Status+"; renderer="+renderer);
            }
            await Task.Delay(300);if(!(await pane.ReadScreen()).Contains("MYTERM_WEBVIEW_OK"))throw new Exception("Terminal display buffer is missing output.");
            await pane.Capture(Path.Combine(AppContext.BaseDirectory,"terminal-smoke.png"));
            var secondDone=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var secondText=new System.Text.StringBuilder();
            var second=Open("Second terminal",Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);
            second.ObservedOutput+=s=>{secondText.Append(s);if(secondText.ToString().Contains("MYTERM_SECOND_OK"))secondDone.TrySetResult(true);};
            second.Started+=()=>second.SendInput("echo MYTERM_SECOND_OK\r");
            if(await Task.WhenAny(secondDone.Task,Task.Delay(15000))!=secondDone.Task)throw new Exception(second.InitializationError??"Second terminal did not start");
            tabs.SelectedIndex=0;await Task.Delay(300);
            var firstScreen=await pane.ReadScreen();
            if(!firstScreen.Contains("MYTERM_WEBVIEW_OK")||firstScreen.Contains("MYTERM_SECOND_OK"))throw new Exception("Tab isolation failed");
            await DesktopChecks.Run(this,pane,second);
            SwitchTab(1);if(tabs.SelectedIndex!=1)throw new Exception("Next tab shortcut target");SwitchTab(-1);if(tabs.SelectedIndex!=0)throw new Exception("Previous tab shortcut target");SwitchTab(-1);if(tabs.SelectedIndex!=1)throw new Exception("Reverse tab wrap");
            ToggleCodexChat();UpdateLayout();if(codexHost.Visibility!=Visibility.Visible||codexChat==null)throw new Exception("Codex sidebar did not open");DesktopChecks.Capture(this,Path.Combine(AppContext.BaseDirectory,"codex-sidebar-smoke.png"));ToggleCodexChat();
            var rename=new RenameTabWindow("Original"){Owner=this};
            rename.Loaded+=(_,_)=>{var content=(StackPanel)rename.Content;content.Children.OfType<TextBox>().Single().Text="新的标签页";content.Children.OfType<StackPanel>().Single().Children.OfType<Button>().Single(button=>button.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
            if(rename.ShowDialog()!=true||rename.TabTitle!="新的标签页")throw new Exception("Tab rename dialog");
            var connectionWindow=new CodexConnectionWindow(_=>false){Owner=this};connectionWindow.Loaded+=(_,_)=>{DesktopChecks.Capture(connectionWindow,Path.Combine(AppContext.BaseDirectory,"codex-settings-smoke.png"));connectionWindow.Close();};connectionWindow.ShowDialog();
            second.Dispose();pane.Dispose();File.WriteAllText(report,"PASS start page, independent tabs, settings persistence/live apply/cancel, Codex settings preservation, mintty key mappings, forward/reverse tab switching, rename dialog, Codex sidebar/configuration UI, 120 pasted lines, 4000 Unicode output lines, final output drain");
            Application.Current.Shutdown(0);
        }catch(Exception ex){File.WriteAllText(report,"FAIL "+ex);Application.Current.Shutdown(1);}
    }
}
