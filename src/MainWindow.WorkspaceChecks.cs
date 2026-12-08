using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private async Task CheckWorkspaceInteractions()
    {
        string report=Path.Combine(AppContext.BaseDirectory,"workspace-result.txt");File.WriteAllText(report,"RUNNING real workspace UI interactions\n");
        void Check(bool ok,string name){if(!ok)throw new Exception(name);File.AppendAllText(report,"PASS "+name+"\n");}
        async Task Wait(Func<bool> condition,string name){for(int i=0;i<80&&!condition();i++)await Task.Delay(100);Check(condition(),name);}
        IEnumerable<T> Find<T>(DependencyObject root)where T:DependencyObject{if(root is T item)yield return item;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return child;}
        async Task Menu(int index,MenuItem item){await DesktopInput.Keys(0x1B);await DesktopInput.Click((MenuItem)mainMenu.Items[index]);await DesktopInput.Click(item);}
        async Task Answer(){await Wait(()=>Application.Current.Windows.OfType<ThemedMessageWindow>().Any(w=>w.IsVisible),"confirmation opens");var dialog=Application.Current.Windows.OfType<ThemedMessageWindow>().Single(w=>w.IsVisible);await DesktopInput.Click(Find<Button>(dialog).Single(b=>Equals(b.Tag,MessageBoxResult.Yes)));await Wait(()=>!dialog.IsVisible,"explicit Yes completes operation");}
        async Task Command(TerminalPane pane,string marker){await DesktopInput.Click(pane);await DesktopInput.Text("echo "+marker);await DesktopInput.Keys(0x0D);for(int i=0;i<60;i++){if((await pane.ReadScreen()).Split('\n').Any(s=>s.Trim()==marker))return;await Task.Delay(100);}throw new Exception("Real shell response missing: "+marker+"; focus="+NativeTerminalInput.HasFocus(pane.NativeHandleForCheck)+"; "+(await pane.ReadScreen())[^Math.Min(1800,(await pane.ReadScreen()).Length)..]);}
        bool Contains(string text,string marker)=>text.Split('\n').Any(line=>line.Trim()==marker);
        try{
            var first=(TabItem)tabs.Items[0];var second=(TabItem)tabs.Items[1];var original=sessions[second].Pane;var handle=original.NativeHandleForCheck;
            await DesktopInput.Click((FrameworkElement)second.Header);await Command(original,"MYTERM_REORDER_PRESERVE");
            await DesktopInput.Keys(0x11,0x10,0x21);Check(tabs.Items[0]==second&&tabs.SelectedItem==second,"keyboard reorders selected tab left");
            await DesktopInput.Keys(0x11,0x10,0x22);Check(tabs.Items[1]==second&&original.NativeHandleForCheck==handle&&Contains(await original.ReadScreen(),"MYTERM_REORDER_PRESERVE"),"reordering preserves native HWND, selected session and output");
            for(int i=0;i<9;i++)await DesktopInput.Keys(0x11,0x54);
            await Wait(()=>tabs.Items.Count==11&&Current!.Pane.Running,"eleven actual shell tabs open");
            Check(TabScroller()!.ExtentWidth>TabScroller()!.ViewportWidth,"tabs overflow horizontally rather than wrapping or hiding under buttons");
            await DesktopInput.Click(tabListButton);await Wait(()=>tabListButton.ContextMenu?.IsOpen==true,"overflow menu opens");
            Check(tabListButton.ContextMenu!.Items.Count==11,"overflow menu lists every session");await DesktopInput.Click((MenuItem)tabListButton.ContextMenu.Items[1]);Check(tabs.SelectedItem==second,"overflow menu selects exact session");
            await DesktopInput.Click((FrameworkElement)second.Header,true);await DesktopInput.Click(((FrameworkElement)second.Header).ContextMenu!.Items.OfType<MenuItem>().Last());await Answer();Check(tabs.Items.Count==2&&original.Running,"close-right after reorder closes only expected tabs");
            await Menu(3,splitColumnsMenu);await Wait(()=>sessions[second].Splits.Count==1&&Current!.Pane.Running,"split creates independent real shell");
            var split=Current!.Pane;Check(tabs.Items.Count==2&&split!=original&&split.NativeHandleForCheck!=handle&&original.NativeHandleForCheck==handle,"split retains original HWND without adding a tab");
            Check(original.IsVisible&&split.IsVisible&&original.ActualWidth>100&&split.ActualWidth>100,"both native split panes are visible and sized");
            await Command(split,"MYTERM_SPLIT_ONLY");Check(!Contains(await original.ReadScreen(),"MYTERM_SPLIT_ONLY"),"split shell input is independent");
            await Menu(3,broadcastMenu);await Wait(()=>Application.Current.Windows.OfType<BroadcastWindow>().Any(w=>w.IsVisible),"broadcast target selection opens");
            var broadcast=Application.Current.Windows.OfType<BroadcastWindow>().Single(w=>w.IsVisible);var choices=Find<CheckBox>(broadcast).ToArray();Check(choices.Length==3&&choices.All(c=>c.IsChecked!=true),"broadcast defaults to no targets");
            await DesktopInput.Click(choices[1]);await DesktopInput.Click(choices[2]);await DesktopInput.Click(Find<Button>(broadcast).Single(b=>b.Name=="applyBroadcast"));await Wait(()=>!broadcast.IsVisible&&broadcastBanner.IsVisible,"broadcast scope applied with persistent warning");
            await Command(split,"MYTERM_BROADCAST_BOTH");string text="";for(int i=0;i<60;i++){text=await original.ReadScreen();if(Contains(text,"MYTERM_BROADCAST_BOTH"))break;await Task.Delay(100);}Check(Contains(text,"MYTERM_BROADCAST_BOTH"),"real keyboard command executes in selected other pane");Check(!Contains(await sessions[first].Pane.ReadScreen(),"MYTERM_BROADCAST_BOTH"),"unselected session receives no broadcast");
            await DesktopInput.Click(stopBroadcastButton);await Command(split,"MYTERM_BROADCAST_STOPPED");await Task.Delay(100);Check(!Contains(await original.ReadScreen(),"MYTERM_BROADCAST_STOPPED")&&!broadcastBanner.IsVisible,"stop revokes broadcast immediately");
            await Menu(3,closePaneMenu);await Answer();Check(!original.Stopped&&original.NativeHandleForCheck==handle&&GroupSessions(sessions[second]).Count(s=>!s.PaneClosed)==1,"closing split preserves original live shell");
            await DesktopInput.Click((FrameworkElement)second.Header);await Command(original,"MYTERM_AFTER_SPLIT_CLOSE");
            if(NativeTerminalExtensions.Available)await CheckNativeExtensionInteractions();
            File.AppendAllText(report,"PASS real workspace interactions complete\n");
        }catch(Exception e){File.AppendAllText(report,"FAIL "+e+"\n");throw;}
    }
}
