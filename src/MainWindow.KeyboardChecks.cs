using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    internal static void CheckSshKeyboard(ServerProfile route,string fixture,Action<bool,string> check,string label)
    {
        if(Application.Current==null){var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};SettingsStore.Initialize(true);L10n.Initialize(app);UiTheme.Initialize(app);}
        var window=new MainWindow(smoke:true,autoCheck:false);var profile=route with{Id=Guid.NewGuid(),Name="Synthetic keyboard route"};window.profiles.Add(profile);
        var frame=new DispatcherFrame();Exception? failure=null;window.Closed+=(_,_)=>frame.Continue=false;
        window.Loaded+=async(_,_)=>{try{await window.CheckSshKeyboardInteractions(profile,fixture,check,label);}catch(Exception ex){failure=ex;}finally{SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});window.Close();}};
        window.Show();Dispatcher.PushFrame(frame);if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
    private async Task CheckSshKeyboardInteractions(ServerProfile profile,string fixture,Action<bool,string> check,string label)
    {
        var nativeInputTrace=new System.Text.StringBuilder();
        void Observe(TerminalPane source){source.ObservedInputForCheck+=text=>{lock(nativeInputTrace)nativeInputTrace.AppendLine(Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(text)));};}
        async Task Wait(Func<bool> predicate,string message){for(int i=0;i<150&&!predicate();i++)await Task.Delay(100);check(predicate(),label+" "+message);}
        async Task Output(TerminalPane pane,string marker){for(int i=0;i<100;i++){if((await pane.ReadScreen()).Split('\n').Any(l=>l.Trim()==marker)){check(true,label+" "+marker);return;}await Task.Delay(100);}string trace;lock(nativeInputTrace)trace=nativeInputTrace.ToString();File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"ssh-keyboard-failure.txt"),label+" missing "+marker+"\n"+pane.DiagnosticState+"\nNativeFocus="+NativeTerminalInput.HasFocus(pane.NativeHandleForCheck)+" Foreground="+DesktopInput.ForegroundIs(this)+" FrameworkFocus="+System.Windows.Input.Keyboard.FocusedElement?.GetType().Name+" Menu="+DesktopInput.InMenuMode+" Capture="+System.Windows.Input.Mouse.Captured?.GetType().Name+"\nSCREEN\n"+await pane.ReadScreen()+"\nNATIVE INPUT HEX\n"+trace);throw new Exception(label+" missing executed output: "+marker);}
        DesktopInput.RequireDesktop();await DesktopInput.Activate(this);
        await Wait(()=>servers.ItemContainerGenerator.ContainerFromIndex(0) is FrameworkElement,"keyboard fixture sidebar ready");await DesktopInput.Click((FrameworkElement)servers.ItemContainerGenerator.ContainerFromIndex(0));
        await DesktopInput.Keys(0x0D);await Wait(()=>Current?.Authentication?.IsAuthenticated==true&&Current.Pane.Running,"keyboard route authenticated");
        var pane=Current!.Pane;Observe(pane);var tab=tabs.SelectedItem;await Wait(()=>NativeTerminalInput.HasFocus(pane.NativeHandleForCheck),"SSH launch focuses native terminal without clicking it");
        const string repeated="MYTERM_REPEAT_ssss_aaaa_1111_zzzz_中文中文_😀😀";await DesktopInput.Text("echo "+repeated);await DesktopInput.Keys(0x0D);await Output(pane,repeated);
        var directory=Path.Combine(fixture,"key completion");Directory.CreateDirectory(directory);File.WriteAllText(Path.Combine(directory,"complete-target.txt"),"MYTERM_TAB_COMPLETION_OK\r\n");
        await DesktopInput.Text("cd /d \""+directory+"\"");await DesktopInput.Keys(0x0D);await Task.Delay(300);
        await DesktopInput.Text("type complete-");await DesktopInput.Keys(0x09);
        check(NativeTerminalInput.HasFocus(pane.NativeHandleForCheck)&&tabs.SelectedItem==tab&&!DesktopInput.InMenuMode&&!mainMenu.IsKeyboardFocusWithin&&!mainMenu.Items.OfType<MenuItem>().Any(m=>m.IsSubmenuOpen),label+" Tab remains in SSH terminal instead of navigating application controls");
        await DesktopInput.Keys(0x0D);await Output(pane,"MYTERM_TAB_COMPLETION_OK");
        await DesktopInput.Text("echo MYTERM_AFTER_TAB_OK");await DesktopInput.Keys(0x0D);await Output(pane,"MYTERM_AFTER_TAB_OK");
        await CheckTerminalKeyMatrix(pane,directory,check,label);
        await DesktopInput.Text("exit");await DesktopInput.Keys(0x0D);await Wait(()=>pane.Stopped,"actual SSH shell exits before reconnect");await DesktopInput.Menu(mainMenu,1,reconnectMenu);await Wait(()=>Current?.Pane!=pane&&Current?.Authentication?.IsAuthenticated==true&&Current.Pane.Running,"actual reconnect replaces and authenticates terminal");var reconnected=Current!.Pane;Observe(reconnected);await Wait(()=>NativeTerminalInput.HasFocus(reconnected.NativeHandleForCheck),"reconnected SSH terminal focuses without a terminal click");await DesktopInput.Text("echo MYTERM_RECONNECT_FOCUS_OK");await DesktopInput.Keys(0x0D);await Output(reconnected,"MYTERM_RECONNECT_FOCUS_OK");

    }
    private async Task CheckTerminalKeyMatrix(TerminalPane pane,string directory,Action<bool,string> check,string label)
    {
        var report=Path.Combine(AppContext.BaseDirectory,"keyboard-result.txt");File.AppendAllText(report,"BEGIN "+label+" "+GetType().Assembly.GetName().Version+" "+Environment.ProcessPath+"\n");
        void Verify(bool ok,string message){check(ok,message);File.AppendAllText(report,"PASS "+message+"\n");}
        var host=InputFixture.ConsoleHost();var record=Path.Combine(directory,"key-probe.bin");
        bool probeReady=false,finished=false;var sent=new System.Text.StringBuilder();var previousTrace=DesktopInput.Trace;Action<string,bool> capture=(text,_)=>sent.Append(text);pane.UserInputSubmitted+=capture;DesktopInput.Trace=previousTrace;
        try{
            await DesktopInput.Text(WindowsCommandLine.Build(host,["--keyboard-fixture",record]));await DesktopInput.Keys(0x0D);
            for(int i=0;i<100&&!(await pane.ReadScreen()).Contains("KEY_PROBE_READY");i++)await Task.Delay(100);
            Verify((await pane.ReadScreen()).Contains("KEY_PROBE_READY"),label+" raw keyboard receiver running through actual shell");probeReady=true;
            using var receiver=System.Diagnostics.Process.GetProcessById(int.Parse(File.ReadAllText(record+".pid")));_ = receiver.Handle;Verify(!receiver.HasExited,label+" receiver process is alive before key matrix");
            byte[] Read(){if(!File.Exists(record))return [];using var stream=new FileStream(record,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);var bytes=new byte[stream.Length];stream.ReadExactly(bytes);return bytes;}
            var cases=new (string Name,ushort[] Keys,string Expected)[]{
                ("Tab",[9],"\t"),("Shift+Tab",[0x10,9],"\x1b[Z"),
                ("Left",[0x25],"\x1b[D"),("Right",[0x27],"\x1b[C"),("Up",[0x26],"\x1b[A"),("Down",[0x28],"\x1b[B"),
                ("Home",[0x24],"\x1b[H"),("End",[0x23],"\x1b[F"),("Insert",[0x2d],"\x1b[2~"),("Delete",[0x2e],"\x1b[3~"),
                ("PageUp",[0x21],"\x1b[5~"),("PageDown",[0x22],"\x1b[6~"),("Backspace",[8],"\x7f"),("Escape",[0x1b],"\x1b"),("Enter",[0xd],"\r"),
                ("F1",[0x70],"\x1bOP"),("F2",[0x71],"\x1bOQ"),("F3",[0x72],"\x1bOR"),("F4",[0x73],"\x1bOS"),("F5",[0x74],"\x1b[15~"),("F6",[0x75],"\x1b[17~"),("F7",[0x76],"\x1b[18~"),("F8",[0x77],"\x1b[19~"),("F9",[0x78],"\x1b[20~"),("F10",[0x79],"\x1b[21~"),("F11",[0x7a],"\x1b[23~"),("F12",[0x7b],"\x1b[24~"),
                ("Ctrl+A",[0x11,0x41],"\x01"),("Ctrl+C",[0x11,0x43],"\x03"),("Ctrl+D",[0x11,0x44],"\x04"),("Ctrl+E",[0x11,0x45],"\x05"),("Ctrl+L",[0x11,0x4c],"\x0c"),("Ctrl+R",[0x11,0x52],"\x12"),("Ctrl+U",[0x11,0x55],"\x15"),("Ctrl+W",[0x11,0x57],"\x17"),("Ctrl+Z",[0x11,0x5a],"\x1a"),
                ("Ctrl+Left",[0x11,0x25],"\x1b[1;5D"),("Ctrl+Right",[0x11,0x27],"\x1b[1;5C"),("Alt+X",[0x12,0x58],"\x1bx"),("bare Alt",[0x12],"")
            };
            foreach(var item in cases){int before=Read().Length;int sentBefore=sent.Length;await DesktopInput.Keys(item.Keys);var expected=System.Text.Encoding.UTF8.GetBytes(item.Expected);byte[] actual=[];for(int i=0;i<50;i++){actual=Read()[before..];if(actual.Length>=expected.Length)break;await Task.Delay(100);}Verify(NativeTerminalInput.HasFocus(pane.NativeHandleForCheck)&&!DesktopInput.InMenuMode&&!mainMenu.IsKeyboardFocusWithin&&!mainMenu.Items.OfType<MenuItem>().Any(m=>m.IsSubmenuOpen),label+" "+item.Name+" retains native focus");if(!actual.SequenceEqual(expected))throw new Exception(label+" "+item.Name+" bytes expected "+Convert.ToHexString(expected)+" actual "+Convert.ToHexString(actual)+"; native emitted "+Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(sent.ToString()[sentBefore..])));Verify(true,label+" "+item.Name+" exact bytes arrive once at receiver");}
            int unicodeBefore=Read().Length;var unicode="中文😀 é";await DesktopInput.Text(unicode);var unicodeBytes=System.Text.Encoding.UTF8.GetBytes(unicode);for(int i=0;i<50&&Read().Length<unicodeBefore+unicodeBytes.Length;i++)await Task.Delay(100);Verify(Read()[unicodeBefore..].SequenceEqual(unicodeBytes),label+" actual Chinese emoji and combining text arrive intact once");
            int popupBefore=Read().Length;await DesktopInput.Keys(0x10,0x79);for(int i=0;i<50&&!pane.ContextMenuOpenForCheck;i++)await Task.Delay(100);Verify(pane.ContextMenuOpenForCheck,label+" terminal popup opens during raw input");await DesktopInput.Keys(0x1B);for(int i=0;i<50&&(pane.ContextMenuOpenForCheck||!NativeTerminalInput.HasFocus(pane.NativeHandleForCheck));i++)await Task.Delay(100);Verify(!pane.ContextMenuOpenForCheck&&NativeTerminalInput.HasFocus(pane.NativeHandleForCheck)&&Read().Length==popupBefore,label+" popup Escape restores focus without sending bytes to session");
            int endBefore=Read().Length;await DesktopInput.Text("MYTERM_KEY_DONE");for(int i=0;i<70&&Read().Length<endBefore+15;i++)await Task.Delay(100);var tail=Read()[endBefore..];Verify(System.Text.Encoding.UTF8.GetString(tail)=="MYTERM_KEY_DONE",label+" completion sentinel received intact; tail="+Convert.ToHexString(tail));
            await receiver.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(7));Verify(receiver.ExitCode==0,label+" keyboard receiver exits cleanly");finished=true;
            var marker="MYTERM_KEY_SHELL_"+Guid.NewGuid().ToString("N");await DesktopInput.Text("echo "+marker);await DesktopInput.Keys(0x0d);bool response=false;for(int i=0;i<70;i++){if((await pane.ReadScreen()).Split('\n').Any(l=>l.Trim()==marker)){response=true;break;}await Task.Delay(100);}Verify(response,label+" real shell executes command after receiver exit");Verify(true,label+" keyboard matrix complete");

        }finally{pane.UserInputSubmitted-=capture;DesktopInput.Trace=previousTrace;if(probeReady&&!finished&&DesktopInput.OwnsForeground&&NativeTerminalInput.HasFocus(pane.NativeHandleForCheck)){await DesktopInput.Text("MYTERM_KEY_DONE");await Task.Delay(300);}try{File.Delete(host);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}}
    }

}
