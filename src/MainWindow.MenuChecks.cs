using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private async Task CheckMenus()
    {
        var lines=new List<string>();
        async Task Open(MenuItem item,Type expected,MessageBoxResult? answer=null){
            var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
            timer.Tick+=(_,_)=>{var window=Application.Current.Windows.OfType<Window>().FirstOrDefault(window=>window!=this&&window.GetType()==expected&&window.IsLoaded);if(window==null)return;timer.Stop();try{if(answer is{} result){var root=(DockPanel)window.Content;var actions=root.Children.OfType<StackPanel>().First();actions.Children.OfType<Button>().Single(button=>Equals(button.Tag,result)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}else window.Close();lines.Add("PASS menu action "+item.Name+": "+expected.Name);done.TrySetResult();}catch(Exception ex){window.Close();done.TrySetException(ex);}};
            timer.Start();try{item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));await done.Task.WaitAsync(TimeSpan.FromSeconds(4));}finally{timer.Stop();}
        }
        foreach(var top in mainMenu.Items.OfType<MenuItem>()){
            top.IsSubmenuOpen=true;await Task.Delay(25);L10n.Refresh();foreach(var item in top.Items.OfType<MenuItem>())lines.Add("STATE "+item.Name+" | "+item.Header+" | enabled="+item.IsEnabled);top.IsSubmenuOpen=false;
        }
        foreach(var pair in new[]{(settingsButton,typeof(SettingsWindow)),(keysMenu,typeof(SshKeyWindow)),(credentialsMenu,typeof(CredentialWindow)),(jumpsMenu,typeof(JumpManagerWindow)),(codexSettingsMenu,typeof(CodexConnectionWindow)),(codexExecutionMenu,typeof(CodexExecutionWindow)),(keyPermissionsMenu,typeof(SshKeyPermissionWindow)),(newSshMenu,typeof(ProfileDialog)),(diagnosticsMenu,typeof(Window)),(aboutMenu,typeof(AboutWindow))})await Open(pair.Item1,pair.Item2);
        var selectedBefore=tabs.SelectedItem;var original=SettingsStore.Current;var fixture=new ServerProfile{Name="Synthetic menu fixture",Host="example.invalid"};
        try{
            profiles.Add(fixture);servers.SelectedItem=fixture;
            await Open(editConnectionMenu,typeof(ProfileDialog));await Open(connectionTestMenu,typeof(SshConnectionTestWindow));await Open(sftpMenu,typeof(SftpWindow));
            var context=servers.ContextMenu!;context.PlacementTarget=servers;context.IsOpen=true;await Task.Delay(25);L10n.Refresh();if(!context.Items.OfType<MenuItem>().Any(item=>item.Name=="duplicateConnectionContext"&&(string)item.Header==L10n.T("复制连接")))throw new Exception("Server context localization did not follow the interface language");lines.Add("PASS server context menu opens and localizes");context.IsOpen=false;
            var copy=context.Items.OfType<MenuItem>().Single(item=>item.Name=="duplicateConnectionContext");copy.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(profiles.Count!=2)throw new Exception("Server context duplicate did not create an isolated profile");
            var delete=context.Items.OfType<MenuItem>().Single(item=>item.Name=="deleteConnectionContext");await Open(delete,typeof(ThemedMessageWindow),MessageBoxResult.Yes);if(profiles.Count!=1)throw new Exception("Server context delete did not remove its synthetic copy");
            SettingsStore.Save(original with{LocalShell=LocalShell.CommandPrompt});int count=tabs.Items.Count;newLocalMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));SettingsStore.Save(original);if(tabs.Items.Count!=count+1||Current==null)throw new Exception("New local terminal menu failed");
            var pane=Current.Pane;using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(8));while(!pane.Running){deadline.Token.ThrowIfCancellationRequested();await Task.Delay(40);}
            string marker="MENU_TERMINAL_"+Guid.NewGuid().ToString("N");pane.SendInput("echo "+marker+"\r");while(!(await pane.ReadScreen()).Split('\n').Any(line=>line.Trim()==marker)){deadline.Token.ThrowIfCancellationRequested();await Task.Delay(40);}lines.Add("PASS new-local menu opens an interactive default-shell terminal");
            findMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));await Task.Delay(40);if(!pane.SearchVisible)throw new Exception("Find menu did not open terminal search");pane.CloseFind();lines.Add("PASS edit/find menu opens actual terminal search");
            var keep=(TabItem)tabs.SelectedItem;var extra=this.Open("Synthetic right-side tab",Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);var extraStarted=DateTime.UtcNow;while(!extra.Running){if((DateTime.UtcNow-extraStarted).TotalSeconds>8)throw new Exception("Right-side tab did not start");await Task.Delay(40);}
            var rightMenu=((StackPanel)keep.Header).ContextMenu!.Items.OfType<MenuItem>().Single(item=>Equals(item.Header,L10n.T("关闭右侧标签页")));rightMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(tabs.Items.Count!=count+1||tabs.SelectedItem!=keep||extra.Running)throw new Exception($"Close-right tab context action affected wrong sessions: actual={tabs.Items.Count}, expected={count+1}, retainedSelected={tabs.SelectedItem==keep}, extraRunning={extra.Running}, commandEnabled={rightMenu.IsEnabled}");lines.Add("PASS close-right context action stops only tabs on the right and selects the retained tab");
            closeMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(tabs.Items.Count!=count)throw new Exception("Close-session menu failed");lines.Add("PASS close-session menu");
            var sidebarBefore=sidebar.Visibility;toggleSidebarMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(sidebar.Visibility==sidebarBefore)throw new Exception("Sidebar menu failed");toggleSidebarMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            fullscreenMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));if(WindowStyle!=WindowStyle.None)throw new Exception("Fullscreen menu failed");fullscreenMenu.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));lines.Add("PASS sidebar and fullscreen menus");
            foreach(var name in new[]{"README.en.md","README.zh-CN.md"})if(!File.Exists(Path.Combine(AppContext.BaseDirectory,name)))throw new Exception("Help guide missing: "+name);lines.Add("PASS help guide targets exist in both languages");
            lines.Add("SCOPE import/export and native file pickers: entry/state and separate profile round-trip checks; OS pickers not automated.");
            lines.Add("SCOPE Cygwin: real rendered-shell regression; WSL: config/argument checks only because no distribution is installed.");
            lines.Add("SCOPE SSH connect/reconnect/SFTP/forwarding: separate isolated live integration; customer profiles never used.");
            lines.Add("SCOPE clipboard: key mapping/paste regression; user clipboard is not pasted by this menu audit. Exit runs after the final smoke report.");
        }finally{SettingsStore.Save(original);profiles.Clear();ProfileStore.Save(profiles);servers.SelectedItem=null;tabs.SelectedItem=selectedBefore;}
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"menu-coverage-result.txt"),lines);
    }
}
