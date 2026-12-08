using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Controls;
using System.Windows.Media;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private async Task CheckNativeExtensionInteractions(){
        string report=Path.Combine(AppContext.BaseDirectory,"native-extension-result.txt");File.WriteAllText(report,"RUNNING native extensions through visible UI\n");
        TerminalPane? exercised=null;var observed=new StringBuilder();
        void Check(bool value,string name){if(!value)throw new Exception(name);File.AppendAllText(report,"PASS "+name+"\n");}
        IEnumerable<T> Find<T>(DependencyObject root)where T:DependencyObject{if(root is T value)yield return value;for(int n=0;n<VisualTreeHelper.GetChildrenCount(root);n++)foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,n)))yield return child;}
        async Task Wait(Func<Task<bool>> condition,string name){for(int n=0;n<100;n++){if(await condition()){Check(true,name);return;}await Task.Delay(100);}throw new Exception(name);}
        try{
            Check(NativeTerminalExtensions.Available,"versioned native keyword/search extension is loaded");
            await DesktopInput.Keys(0x1B);await DesktopInput.Click((MenuItem)mainMenu.Items[0]);await DesktopInput.Click(settingsButton);await Wait(()=>Task.FromResult(OwnedWindows.OfType<SettingsWindow>().Any(w=>w.IsVisible)),"settings opens from actual menu");
            var settings=OwnedWindows.OfType<SettingsWindow>().Single(w=>w.IsVisible);var navigation=(ListBox)settings.FindName("settingsCategories");
            await DesktopInput.Click((FrameworkElement)navigation.ItemContainerGenerator.ContainerFromIndex(2));
            var local=Find<CheckBox>(settings).Single(c=>c.Name=="highlightLocal");if(local.IsChecked!=true)await DesktopInput.Click(local);
            await DesktopInput.Click((Button)settings.FindName("saveSettings"));Check(!settings.IsVisible&&SettingsStore.Current.Highlighting.IncludeLocal,"real Save enables local native keyword rules");
            var pane=Current!.Pane;exercised=pane;pane.ObservedOutput+=text=>{if(observed.Length<64000)observed.Append(text);};await DesktopInput.Click(pane);
            string wrapped="MYTERM_WRAP_"+new string('x',220)+"中文😀_END";
            string script="[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false);[Console]::WriteLine('error MYTERM_DEFAULT_COLOR');[Console]::Write([char]27+'[31m');[Console]::WriteLine('error MYTERM_ANSI_COLOR');[Console]::Write([char]27+'[0m');[Console]::WriteLine('"+wrapped+"');[Console]::WriteLine('MYTERM_NATIVE_OUTPUT_READY')";
            await DesktopInput.Text("powershell -NoProfile -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));await DesktopInput.Keys(0x0D);
            await Wait(async()=> (await pane.ReadScreen()).Contains("MYTERM_NATIVE_OUTPUT_READY"),"real shell prints keyword, ANSI and Unicode wrapped output");
            // UIA text attributes observe actual native buffer runs, in addition
            // to the real Save/search/copy effects; no WPF brush assertions.
            var colors=await NativeTerminalAutomation.Run(()=>{
                var pattern=(TextPattern)AutomationElement.FromHandle(pane.NativeHandleForCheck).GetCurrentPattern(TextPattern.Pattern);
                object Color(string phrase){var range=pattern.DocumentRange.FindText(phrase,false,false)??throw new Exception("Rendered keyword missing");range.MoveEndpointByRange(TextPatternRangeEndpoint.End,range,TextPatternRangeEndpoint.Start);range.MoveEndpointByUnit(TextPatternRangeEndpoint.End,TextUnit.Character,5);return range.GetAttributeValue(TextPattern.ForegroundColorAttribute);}
                return(Color("error MYTERM_DEFAULT_COLOR"),Color("error MYTERM_ANSI_COLOR"));
            });
            Check(colors.Item1 is int first&&first==0x5053EF,"native default-colored keyword receives configured red decoration");
            Check(colors.Item2 is int second&&second!=0x5053EF,"explicit ANSI color takes precedence over keyword rule");
            string query=wrapped[60..];await DesktopInput.Keys(0x11,0x10,0x46);var queryBox=Find<TextBox>(pane).Single(b=>b.Name=="terminalFindQuery");await Wait(()=>Task.FromResult(pane.SearchVisible&&queryBox.IsKeyboardFocused&&!NativeTerminalInput.HasFocus(pane.NativeHandleForCheck)),"Find shortcut transfers actual native keyboard focus to the visible query field");await DesktopInput.Text(query);await Wait(()=>Task.FromResult(queryBox.Text==query),"complete Unicode query reaches Find without entering the shell");await Task.Delay(400);await DesktopInput.Keys(0x0D);
            await DesktopInput.Click(pane);await DesktopInput.Keys(0x11,0x2D);
            await Wait(async()=>await ClipboardAccess.GetText()==query,"real native Find and Copy preserve a Unicode/emoji match across physical wraps");
            await DesktopInput.Keys(0x1B);await DesktopInput.Keys(0x11,0x10,0x46);await DesktopInput.Keys(0x11,0x41);await DesktopInput.Text("MYTERM_IMPOSSIBLE_MATCH_48A7");await Task.Delay(400);
            Check(Find<TextBlock>(pane).Any(t=>t.IsVisible&&t.Text==L10n.T("未找到匹配")),"real search reports no match");
            await DesktopInput.Keys(0x1B);await DesktopInput.Click(pane);await DesktopInput.Text("echo MYTERM_NATIVE_AFTER_SEARCH");await DesktopInput.Keys(0x0D);
            await Wait(async()=> (await pane.ReadScreen()).Split('\n').Any(s=>s.Trim()=="MYTERM_NATIVE_AFTER_SEARCH"),"Escape returns keyboard control to live shell");
            await DesktopInput.Keys(0x1B);await DesktopInput.Click((MenuItem)mainMenu.Items[0]);await DesktopInput.Click(settingsButton);settings=OwnedWindows.OfType<SettingsWindow>().Single(w=>w.IsVisible);navigation=(ListBox)settings.FindName("settingsCategories");
            await DesktopInput.Click((FrameworkElement)navigation.ItemContainerGenerator.ContainerFromIndex(4));var historyLimit=(TextBox)settings.FindName("terminalScrollback");await DesktopInput.Click(historyLimit);await DesktopInput.Keys(0x11,0x41);await DesktopInput.Text("500");await DesktopInput.Click((Button)settings.FindName("saveSettings"));
            Check(SettingsStore.Current.Scrollback==500,"real settings Save changes native scrollback limit");await DesktopInput.Click(pane);
            script="[Console]::WriteLine('MYTERM_HISTORY_FIRST');for($i=0;$i -lt 1200;$i++){[Console]::WriteLine('MYTERM_HISTORY_LINE_'+$i)};[Console]::WriteLine('MYTERM_HISTORY_LAST')";
            await DesktopInput.Text("powershell -NoProfile -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));await DesktopInput.Keys(0x0D);
            await Wait(async()=> (await pane.ReadScreen()).Contains("MYTERM_HISTORY_LAST"),"real shell fills native scrollback beyond configured limit");
            Check(!(await pane.ReadScreen()).Contains("MYTERM_HISTORY_FIRST"),"configured native history discards oldest output while retaining newest");
            await DesktopInput.Keys(0x11,0x10,0x50);await Wait(()=>Task.FromResult(OwnedWindows.OfType<SettingsWindow>().Any(w=>w.IsVisible)),"Ctrl+Shift+P opens settings after native focus returns");await DesktopInput.Keys(0x1B);
            File.AppendAllText(report,"UNVERIFIED Ctrl+comma: prior attempts produced no comma keydown in this desktop; compatibility binding retained, verified Ctrl+Shift+P alternative provided.\n");
            await DesktopInput.Click(pane);script="[Console]::Write([char]27+'[?1049h');[Console]::WriteLine('error MYTERM_ALT_DEFAULT');$null=Read-Host 'MYTERM_ALT_PAUSE';[Console]::Write([char]27+'[?1049l');[Console]::WriteLine('MYTERM_ALT_RETURNED')";
            await DesktopInput.Text("powershell -NoProfile -EncodedCommand "+Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));await DesktopInput.Keys(0x0D);
            await Wait(async()=> (await pane.ReadScreen()).Contains("MYTERM_ALT_PAUSE"),"real foreground program enters alternate screen and waits for keyboard");
            async Task<object> AlternateColor()=>await NativeTerminalAutomation.Run(()=>{var pattern=(TextPattern)AutomationElement.FromHandle(pane.NativeHandleForCheck).GetCurrentPattern(TextPattern.Pattern);var range=pattern.DocumentRange.FindText("error MYTERM_ALT_DEFAULT",false,false)??throw new Exception("Alternate screen content missing");range.MoveEndpointByRange(TextPatternRangeEndpoint.End,range,TextPatternRangeEndpoint.Start);range.MoveEndpointByUnit(TextPatternRangeEndpoint.End,TextUnit.Character,5);return range.GetAttributeValue(TextPattern.ForegroundColorAttribute);});
            Check(await AlternateColor() is int alternateOff&&alternateOff!=0x5053EF,"alternate-screen keyword decoration is opt-in");
            await DesktopInput.Keys(0x11,0x10,0x50);settings=OwnedWindows.OfType<SettingsWindow>().Single(w=>w.IsVisible);navigation=(ListBox)settings.FindName("settingsCategories");await DesktopInput.Click((FrameworkElement)navigation.ItemContainerGenerator.ContainerFromIndex(2));var alternate=Find<CheckBox>(settings).Single(c=>c.Name=="highlightAlternate");await DesktopInput.Click(alternate);
            await DesktopInput.Click((FrameworkElement)navigation.ItemContainerGenerator.ContainerFromIndex(4));historyLimit=(TextBox)settings.FindName("terminalScrollback");await DesktopInput.Click(historyLimit);await DesktopInput.Keys(0x11,0x41);await DesktopInput.Text("600");await DesktopInput.Click((Button)settings.FindName("saveSettings"));
            Check(await AlternateColor() is int alternateOn&&alternateOn==0x5053EF,"real Save applies explicit keyword opt-in to active full-screen program");
            await DesktopInput.Click(pane);await DesktopInput.Keys(0x0D);await Wait(async()=> (await pane.ReadScreen()).Contains("MYTERM_ALT_RETURNED"),"actual keyboard resumes program and restores main screen");
            Check((await pane.ReadScreen()).Contains("MYTERM_HISTORY_LAST"),"changing native history while alternate screen is active preserves main-buffer output");
            File.AppendAllText(report,"PASS native extension interactions complete\n");
        }catch(Exception e){File.AppendAllText(report,"FAIL "+e+"\n"+(exercised==null?"":exercised.DiagnosticState+"\nSCREEN\n"+await exercised.ReadScreen()+"\nSYNTHETIC OUTPUT\n"+observed));throw;}
    }
}
