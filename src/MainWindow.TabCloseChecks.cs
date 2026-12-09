using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

namespace MyTerm.Windows;

internal sealed class NativeWindowTransitions : IDisposable
{
    private delegate void WinEvent(IntPtr hook,uint kind,IntPtr window,int objectId,int child,uint thread,uint time);
    [DllImport("user32.dll")]private static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")]private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")]internal static extern bool IsWindowVisible(IntPtr window);
    private readonly WinEvent callback;private readonly IntPtr hook;
    public List<(uint Kind,IntPtr Window)> Events{get;}=[];
    public NativeWindowTransitions(){callback=(_,kind,window,obj,child,_,_)=>{if(obj==0&&child==0)Events.Add((kind,window));};hook=SetWinEventHook(0x8001,0x8003,IntPtr.Zero,callback,(uint)Environment.ProcessId,0,0);if(hook==IntPtr.Zero)throw new IOException("Native window transition observer unavailable");}
    public void Dispose(){UnhookWinEvent(hook);GC.KeepAlive(callback);}
}
public sealed partial class MainWindow
{
    private async Task CheckTabCloseInteractions(Action<bool,string> check)
    {
        string report=Path.Combine(AppContext.BaseDirectory,"tab-close-result.txt");File.WriteAllText(report,"Real close input, native window events and surviving terminal corpus\n");var original=SettingsStore.Current;
        void Verify(bool ok,string text){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+text+"\n");check(ok,text);}
        async Task Until(Func<bool> test,string text){for(int n=0;n<100&&!test();n++)await Task.Delay(50);Verify(test(),text);}
        Button CloseButton(TabItem tab)=>((StackPanel)tab.Header).Children.OfType<Button>().Single();
        async Task<(TabItem Tab,TerminalPane Pane,string Marker)> Create(string suffix){await DesktopInput.Keys(0x11,0x54);await Until(()=>Current?.Pane.Running==true,"new close fixture shell starts");var tab=(TabItem)tabs.SelectedItem;var pane=Current!.Pane;string marker="CLOSE_SURVIVOR_"+suffix;await DesktopInput.Click(pane);await DesktopInput.Text("echo "+marker);await DesktopInput.Keys(0x0D);bool output=false;for(int n=0;n<100;n++){if((await pane.ReadScreen()).Split('\n').Any(l=>l.Trim()==marker)){output=true;break;}await Task.Delay(50);}Verify(output,"independent surviving corpus is actually produced");return(tab,pane,marker);}
        async Task Handoff((TabItem Tab,TerminalPane Pane,string Marker) closing,(TabItem Tab,TerminalPane Pane,string Marker) next,bool keyboard,string state){var old=closing.Pane.NativeHandleForCheck;var surviving=next.Pane.NativeHandleForCheck;using var events=new NativeWindowTransitions();if(keyboard)await DesktopInput.Keys(0x11,0x10,0x57);else await DesktopInput.Click(CloseButton(closing.Tab));await Until(()=>!sessions.ContainsKey(closing.Tab)&&tabs.SelectedItem==next.Tab,"real close selects expected survivor "+state);await Task.Delay(150);int shown=events.Events.FindIndex(e=>e.Window==surviving&&e.Kind==0x8002),destroyed=events.Events.FindIndex(e=>e.Window==old&&e.Kind==0x8001);File.AppendAllText(report,$"HANDOFF next-show={shown} old-destroy={destroyed} events={events.Events.Count}\n");Verify(shown>=0&&destroyed>shown,"native survivor is shown before old HWND destruction "+state);Verify(next.Pane.NativeHandleForCheck==surviving&&NativeWindowTransitions.IsWindowVisible(surviving),"surviving native HWND remains on screen "+state);Verify((await next.Pane.ReadScreen()).Split('\n').Any(l=>l.Trim()==next.Marker),"actual surviving viewport retains exact corpus "+state);await DesktopInput.Click(next.Pane);await DesktopInput.Text("echo AFTER_CLOSE_"+state.Replace('/','_'));await DesktopInput.Keys(0x0D);bool echoed=false;for(int n=0;n<100;n++){if((await next.Pane.ReadScreen()).Split('\n').Any(l=>l.Trim()=="AFTER_CLOSE_"+state.Replace('/','_'))){echoed=true;break;}await Task.Delay(50);}Verify(echoed,"surviving terminal executes new keyboard input after close "+state);}
        try{
            foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
                SettingsStore.Save(original with{Theme=theme,Language=language,ConfirmClose=false});string state=theme+"/"+language;await DesktopInput.Activate(this);int before=tabs.Items.Count;
                var background=await Create("BACKGROUND");var next=await Create("NEXT");var closing=await Create("CLOSING");await Handoff(closing,next,false,state);
                var visible=next.Pane.NativeHandleForCheck;using(var events=new NativeWindowTransitions()){await DesktopInput.Click(CloseButton(background.Tab));await Until(()=>!sessions.ContainsKey(background.Tab),"background close removes only intended tab");await Task.Delay(100);Verify(ReferenceEquals(Current?.Pane,next.Pane)&&NativeWindowTransitions.IsWindowVisible(visible)&&!events.Events.Any(e=>e.Window==visible&&e.Kind is 0x8001 or 0x8003),"background close never hides or destroys the active native viewport "+state);}
                // Put a known survivor immediately to the left, then exercise the
                // keyboard close path without relying on a property-only assertion.
                var final=await Create("KEYBOARD");await Handoff(final,next,true,state);await DesktopInput.Click(CloseButton(next.Tab));await Until(()=>tabs.Items.Count==before,"close fixture restores original tab count");Verify(true,"tab close handoff complete "+state);
            }
        }finally{SettingsStore.Save(original);}
    }
}
