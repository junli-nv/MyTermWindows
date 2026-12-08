using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    private async Task<ServerProfile> CheckInlineHopEditor(ServerProfile fixture,Action<bool,string> check)
    {
        string report=Path.Combine(AppContext.BaseDirectory,"session-access-result.txt");File.WriteAllText(report,"Real session actions and inline jump editor regression\n");
        void Verify(bool ok,string message){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+message+"\n");check(ok,message);}
        async Task Wait(Func<bool> predicate,string message){for(int n=0;n<100&&!predicate();n++)await Task.Delay(50);Verify(predicate(),message);}
        async Task Fill(ProfileDialog dialog,string name,string value){var field=SftpVisuals<TextBox>(dialog).Single(t=>t.Name==name);await DesktopInput.Reveal(dialog,field);await DesktopInput.Click(field);await DesktopInput.Keys(0x11,0x41);await DesktopInput.Text(value);await Wait(()=>field.Text==value,"inline hop field receives queued keyboard input: "+name);}
        async Task Press(ProfileDialog dialog,string name){var button=SftpVisuals<Button>(dialog).Single(b=>b.Name==name);File.AppendAllText(report,"TRACE reveal "+name+"\n");await DesktopInput.Reveal(dialog,button).WaitAsync(TimeSpan.FromSeconds(12));File.AppendAllText(report,"TRACE press "+name+"\n");await DesktopInput.Click(button);}
        var originalSettings=SettingsStore.Current;ServerProfile result=fixture;
        foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
            SettingsStore.Save(SettingsStore.Current with{Theme=theme,Language=language});L10n.Refresh();string state=theme+"/"+language;
            // Only loopback fixture metadata is seeded; the route is built by visible user actions.
            var dialog=new ProfileDialog(fixture with{JumpHost="",DetailedJumps=new([])},false){Owner=this};_=Dispatcher.BeginInvoke(()=>dialog.ShowDialog());
            await Wait(()=>dialog.IsVisible,"inline parent editor opens "+state);File.AppendAllText(report,"TRACE before expand\n");await DesktopInput.Expand(dialog,"profileJumps").WaitAsync(TimeSpan.FromSeconds(12));File.AppendAllText(report,"TRACE after expand\n");
            var list=SftpVisuals<ListBox>(dialog).Single(b=>b.Name=="jumpRoute");
            foreach(string alias in new[]{"gate-a","gate-b","gate-c"}){
                await Press(dialog,"addInlineHop");await Wait(()=>dialog.OwnedWindows.OfType<ProfileDialog>().Any(w=>w.IsVisible),"direct add opens independent hop editor "+state);
                var hop=dialog.OwnedWindows.OfType<ProfileDialog>().Single(w=>w.IsVisible);
                await Fill(hop,"profileName",alias);await Fill(hop,"profileHost",alias);
                var mode=SftpVisuals<ComboBox>(hop).Single(c=>c.Name=="profileAuthentication");await DesktopInput.Reveal(hop,mode);await DesktopInput.Click(mode);await DesktopInput.Keys(0x24);await DesktopInput.Keys(0x28);await DesktopInput.Keys(0x28);await DesktopInput.Keys(0x0D);
                await Fill(hop,"profileConfig",fixture.ConfigFile);await DesktopInput.Click(SftpVisuals<Button>(hop).Single(b=>b.Name=="saveProfile"));await Wait(()=>!hop.IsVisible,"hop Save returns to route "+state);
            }
            Verify(list.Items.Cast<JumpServer>().Select(h=>h.Host).SequenceEqual(new[]{"gate-a","gate-b","gate-c"}),"three individually configured hops retain order "+state);
            await Press(dialog,"moveHopUp");Verify(list.Items.Cast<JumpServer>().Select(h=>h.Host).SequenceEqual(new[]{"gate-a","gate-c","gate-b"}),"Move up changes the selected hop order "+state);
            await Press(dialog,"moveHopDown");Verify(list.Items.Cast<JumpServer>().Select(h=>h.Host).SequenceEqual(new[]{"gate-a","gate-b","gate-c"}),"Move down restores connection order "+state);
            await Press(dialog,"editInlineHop");await Wait(()=>dialog.OwnedWindows.OfType<ProfileDialog>().Any(w=>w.IsVisible),"Edit opens selected hop "+state);var edit=dialog.OwnedWindows.OfType<ProfileDialog>().Single(w=>w.IsVisible);await Fill(edit,"profileName","third-hop-edited");await DesktopInput.Click(SftpVisuals<Button>(edit).Single(b=>b.Name=="saveProfile"));await Wait(()=>!edit.IsVisible,"edited hop is saved "+state);Verify(((JumpServer)list.Items[2]).Name=="third-hop-edited","editing changes only selected hop "+state);
            if(theme==AppTheme.Dark&&language==InterfaceLanguage.Chinese){await DesktopInput.Click(SftpVisuals<Button>(dialog).Single(b=>b.Name=="checkProfile"));await Wait(()=>dialog.OwnedWindows.OfType<SshConnectionTestWindow>().Any(w=>w.IsVisible),"unsaved inline route opens real connection probe");var probe=dialog.OwnedWindows.OfType<SshConnectionTestWindow>().Single(w=>w.IsVisible);for(int n=0;n<400&&!SftpVisuals<TextBox>(probe).Any(t=>t.Text.Contains(L10n.T("连接测试通过：已成功认证到目标服务器。")));n++)await Task.Delay(50);Verify(SftpVisuals<TextBox>(probe).Any(t=>t.Text.Contains(L10n.T("连接测试通过：已成功认证到目标服务器。"))),"unsaved three-hop route authenticates through real probe");await DesktopInput.Keys(0x1B);await Wait(()=>!probe.IsVisible,"successful connection probe closes");}
            await DesktopInput.Click(SftpVisuals<Button>(dialog).Single(b=>b.Name=="saveProfile"));await Wait(()=>!dialog.IsVisible,"parent Save commits route "+state);Verify(dialog.Result?.DetailedJumps.Count==3&&dialog.Result.JumpHost.Length==0,"inline route saves without jump library prerequisite "+state);result=dialog.Result!;
            var cancelled=new ProfileDialog(result,false){Owner=this};_=Dispatcher.BeginInvoke(()=>cancelled.ShowDialog());await Wait(()=>cancelled.IsVisible,"route can be reopened "+state);await DesktopInput.Activate(cancelled);var cancelList=SftpVisuals<ListBox>(cancelled).Single(b=>b.Name=="jumpRoute");await DesktopInput.Reveal(cancelled,cancelList);await DesktopInput.Click((FrameworkElement)cancelList.ItemContainerGenerator.ContainerFromIndex(0));await Press(cancelled,"removeHop");Verify(cancelList.Items.Count==2,"Remove updates only draft route "+state);await DesktopInput.Keys(0x1B);await Wait(()=>!cancelled.IsVisible,"parent Cancel closes editor "+state);Verify(cancelled.Result==null&&result.DetailedJumps.Count==3,"cancelling parent preserves saved route "+state);
            File.AppendAllText(report,"PASS inline hop walkthrough complete "+state+"\n");
        }
        SettingsStore.Save(originalSettings);await DesktopInput.Activate(this);return result;
    }
    private async Task CheckTabSessionAccess(TabItem firstTab,SessionTab first,TabItem otherTab,SessionTab other,Action<bool,string> check,string state)
    {
        string report=Path.Combine(AppContext.BaseDirectory,"session-access-result.txt");
        void Verify(bool ok,string message){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+message+" "+state+"\n");check(ok,message+" "+state);}
        async Task Wait(Func<bool> p,string m){for(int n=0;n<100&&!p();n++)await Task.Delay(50);Verify(p(),m);}
        await DesktopInput.Click((FrameworkElement)firstTab.Header);await DesktopInput.Click(first.Pane);await DesktopInput.Text("echo MYTERM_HISTORY_FIRST");await DesktopInput.Keys(0x0D);
        for(int n=0;n<100&&!(await first.Pane.ReadScreen()).Contains("MYTERM_HISTORY_FIRST");n++)await Task.Delay(50);
        await DesktopInput.Click((FrameworkElement)otherTab.Header);await DesktopInput.Click(other.Pane);await DesktopInput.Text("echo MYTERM_HISTORY_OTHER");await DesktopInput.Keys(0x0D);
        async Task Context(string name){await DesktopInput.Activate(this);await DesktopInput.Click((FrameworkElement)firstTab.Header,true,physical:true);var menu=((FrameworkElement)firstTab.Header).ContextMenu!;await Wait(()=>menu.IsOpen,"actual right-click opens clicked tab context");await DesktopInput.Click(menu.Items.OfType<MenuItem>().Single(m=>m.Name==name));}
        await Context("tabSessionHistory");await Wait(()=>OwnedWindows.OfType<SessionHistoryWindow>().Any(w=>w.IsVisible),"tab context opens retained session history");
        var history=OwnedWindows.OfType<SessionHistoryWindow>().Single(w=>w.IsVisible);var text=SftpVisuals<TextBox>(history).Single(t=>t.Name=="sessionHistoryText");await Wait(()=>text.Text.Contains("MYTERM_HISTORY_FIRST"),"history contains clicked tab terminal output");Verify(!text.Text.Contains("MYTERM_HISTORY_OTHER"),"history excludes another tab terminal output");bool logging=SettingsStore.Current.History.Enabled;await DesktopInput.Click(SftpVisuals<Button>(history).Single(b=>b.Name=="sessionSavedLogs"));await Wait(()=>history.OwnedWindows.OfType<HistoryWindow>().Any(w=>w.IsVisible),"session saved-log manager opens from history");var saved=history.OwnedWindows.OfType<HistoryWindow>().Single(w=>w.IsVisible);var logList=SftpVisuals<ListView>(saved).Single();await Wait(()=>logList.Items.Count>0,"actual session logs are listed");Verify(logList.Items.Cast<HistoryFile>().All(f=>first.Pane.HistoryIds.Any(id=>f.Name.Contains("-"+id+"-")))&&logList.Items.Cast<HistoryFile>().All(f=>!other.Pane.HistoryIds.Any(id=>f.Name.Contains("-"+id+"-"))),"saved-log list excludes other session and unrelated prior logs");Verify(SettingsStore.Current.History.Enabled==logging,"opening history does not enable global logging");await DesktopInput.Keys(0x1B);await Wait(()=>!saved.IsVisible,"scoped saved logs close");await DesktopInput.Keys(0x1B);await Wait(()=>!history.IsVisible,"history closes through keyboard");
        var activeProfile=first.Profile;string previous=profiles.Single(p=>p.Id==activeProfile!.Id).Name;
        await Context("tabSessionConfiguration");await Wait(()=>OwnedWindows.OfType<ProfileDialog>().Any(w=>w.IsVisible),"tab context opens SSH session configuration");var dialog=OwnedWindows.OfType<ProfileDialog>().Single(w=>w.IsVisible);var field=SftpVisuals<TextBox>(dialog).Single(t=>t.Name=="profileName");Verify(field.Text==previous,"session configuration loads corresponding stored profile");await DesktopInput.Click(field);await DesktopInput.Keys(0x11,0x41);string updated="Synthetic edited "+state;await DesktopInput.Text(updated);for(int n=0;n<100&&field.Text!=updated;n++)await Task.Delay(30);await DesktopInput.Click(SftpVisuals<Button>(dialog).Single(b=>b.Name=="saveProfile"));await Wait(()=>!dialog.IsVisible&&profiles.Any(p=>p.Id==activeProfile!.Id&&p.Name==updated),"context Save persists corresponding profile");Verify(ReferenceEquals(first.Profile,activeProfile)&&first.Pane.Running&&other.Pane.Running,"saving config preserves both running SSH connections");
        File.AppendAllText(report,"PASS tab session access walkthrough complete "+state+"\n");
    }
}
