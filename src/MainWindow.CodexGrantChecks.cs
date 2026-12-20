using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    internal static void CheckCodexGrantWorkspace(ServerProfile route,Action<bool,string> check)
    {
        if(Application.Current==null){var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};SettingsStore.Initialize(true);L10n.Initialize(app);UiTheme.Initialize(app);}
        var window=new MainWindow(smoke:true,autoCheck:false);var frame=new DispatcherFrame();Exception? failure=null;
        window.Closed+=(_,_)=>frame.Continue=false;
        window.Loaded+=async(_,_)=>{try{await window.CheckCodexGrantInteractions(route,check);}catch(Exception ex){failure=ex;}finally{foreach(Window child in window.OwnedWindows.OfType<Window>().ToArray())child.Close();SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});window.Close();}};
        window.Show();Dispatcher.PushFrame(frame);if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
    private async Task CheckCodexGrantInteractions(ServerProfile route,Action<bool,string> check)
    {
        var report=Path.Combine(AppContext.BaseDirectory,"codex-grants-ui-result.txt");File.WriteAllText(report,"Serial real-input Codex grants regression\n");
        void Verify(bool ok,string text){File.AppendAllText(report,(ok?"PASS ":"FAIL ")+text+"\n");check(ok,text);}
        async Task Wait(Func<bool> condition,string text){for(int i=0;i<100&&!condition();i++)await Task.Delay(50);Verify(condition(),text);}
        async Task Press(CodexExecutionWindow window,Button button){await DesktopInput.Activate(window);await Wait(()=>DesktopInput.ForegroundIs(window),"footer input targets the actual grant window");await DesktopInput.Click(button,physical:true);}
        async Task Fill(CodexExecutionWindow window,string name,string value){var field=(TextBox)window.FindName(name);await DesktopInput.Reveal(window,field,"executionScroll");await DesktopInput.Click(field);await DesktopInput.Keys(0x11,0x41);await DesktopInput.Text(value);await Wait(()=>field.Text==value,"grant field receives actual keyboard input: "+name);}
        async Task<CodexExecutionWindow> Open(){await DesktopInput.Activate(this);await DesktopInput.Menu(mainMenu,0,codexExecutionMenu);await Wait(()=>OwnedWindows.OfType<CodexExecutionWindow>().Any(w=>w.IsVisible),"execution grants opens through actual menu");var w=OwnedWindows.OfType<CodexExecutionWindow>().Single(w=>w.IsVisible);await DesktopInput.Resize(w,620,540);await DesktopInput.Activate(w);return w;}
        var original=SettingsStore.Current;var trace=DesktopInput.Trace;DesktopInput.Trace=text=>File.AppendAllText(report,"INPUT "+text+"\n");
        try{
            foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
                SettingsStore.Save(original with{Theme=theme,Language=language});L10n.Refresh();string state=theme+"/"+language;
                using var association=new CodexSshAssociation(this,route,new(Guid.NewGuid(),"Synthetic grants",route.Endpoint),()=>Task.FromResult(""),()=>true,"",false,true,(_,_)=>Task.FromResult(true));
                codexAssociations.Add(association);
                try{
                    async Task<JsonElement> Call(string name,object args){using var deadline=new CancellationTokenSource(20000);using var pipe=new NamedPipeClientStream(".",association.PipeName,PipeDirection.InOut,PipeOptions.Asynchronous);await pipe.ConnectAsync(3000,deadline.Token);await AuthWire.Write(pipe,new CodexSshAssociation.McpBridgeRequest(association.Token,name,JsonSerializer.SerializeToElement(args)),deadline.Token);var reply=await AuthWire.Read<CodexSshAssociation.McpBridgeReply>(pipe,deadline.Token);if(reply.Error!=null)throw new Exception(reply.Error);return JsonSerializer.SerializeToElement(reply.Value);}
                    var started=await Call("execute_command",new{session_id=association.Target.Id,command="echo MYTERM_GRANT_UI_OK",reason="isolated loopback grant regression"});var id=started.GetProperty("job_id").GetString();bool complete=false;
                    for(int i=0;i<150;i++){var result=await Call("command_status",new{session_id=association.Target.Id,job_id=id,offset=0});if(result.GetProperty("state").GetString()=="completed"){Verify(result.GetProperty("output").GetString()!.Contains("MYTERM_GRANT_UI_OK"),"grant baseline command returns actual loopback SSH output "+state);complete=true;break;}await Task.Delay(100);}
                    Verify(complete&&association.ExecutionState.Used==1,"actual SSH command consumes one grant "+state);
                    var window=await Open();var renew=(Button)window.FindName("renewExecution");var done=(Button)window.FindName("doneExecution");
                    Verify(window.FindName("applyExecution")==null,"execution grants has one primary action "+state);
                    var before=renew.PointToScreen(new Point(0,0));
                    await Fill(window,"executionCommands","42");await Fill(window,"executionMinutes","90");await Fill(window,"executionBytes","4096");
                    await Fill(window,"executionTimeout","600");await Fill(window,"executionSoftTimeout","45");await Fill(window,"executionTransferTimeout","120");
                    Verify(renew.PointToScreen(new Point(0,0))==before,"grant action stays fixed while content scrolls "+state);
                    await Press(window,renew);
                    await Wait(()=>association.ExecutionState.Used==0&&association.ExecutionState.Preferences.Commands==42,"real footer renewal resets consumed grant and applies quota "+state);
                    Verify(association.ExecutionState.Expires>DateTimeOffset.UtcNow.AddMinutes(89)&&window.IsVisible,"renewal restarts expiry without closing editor "+state);
                    Verify(association.ExecutionState.Preferences.TimeoutSeconds==600&&association.ExecutionState.Preferences.ReminderSeconds==45&&association.ExecutionState.Preferences.TransferTimeoutSeconds==120,"visible grant fields apply independent reminder and command/transfer deadlines "+state);
                    Verify(SettingsStore.Current.CodexExecution==original.CodexExecution,"renewal preserves defaults unless explicitly requested "+state);
                    var expiry=association.ExecutionState.Expires;await Fill(window,"executionCommands","invalid");await Press(window,renew);Verify(association.ExecutionState.Expires==expiry&&window.IsVisible,"invalid input cannot renew grants "+state);
                    await Press(window,done);await Wait(()=>!window.IsVisible,"fixed footer Done closes grant editor "+state);
                    window=await Open();var targets=(ComboBox)window.FindName("executionTargets");await DesktopInput.Reveal(window,targets,"executionScroll");await DesktopInput.Click(targets);await DesktopInput.Keys(0x24);await DesktopInput.Keys(0x0D);
                    var primary=(Button)window.FindName("renewExecution");await Wait(()=>Equals(primary.Content,L10n.T("保存新接入默认值")),"default target reuses same footer action "+state);
                    await Fill(window,"executionCommands","33");await Fill(window,"executionBytes","4096");await Press(window,primary);await Task.Delay(500);
                    File.AppendAllText(report,"SAVE target="+targets.SelectedIndex+" field="+((TextBox)window.FindName("executionCommands")).Text+" status="+((TextBlock)window.FindName("executionStatus")).Text+" current="+SettingsStore.Current.CodexExecution.Commands+"\n");
                    await Wait(()=>SettingsStore.LoadFrom(SettingsStore.FilePath).CodexExecution.Commands==33,"fixed footer saves new-connection defaults "+state);
                    Verify(association.ExecutionState.Preferences.Commands==42,"default-only save does not change live grant "+state);await DesktopInput.Keys(0x1B);await Wait(()=>!window.IsVisible,"Escape closes grant editor "+state);
                    window=await Open();await DesktopInput.Reveal(window,(ComboBox)window.FindName("executionTargets"),"executionScroll");await DesktopInput.Click((ComboBox)window.FindName("executionTargets"));await DesktopInput.Keys(0x24);await DesktopInput.Keys(0x0D);Verify(((TextBox)window.FindName("executionCommands")).Text=="33","default settings survive reopening "+state);await Press(window,(Button)window.FindName("doneExecution"));await Wait(()=>!window.IsVisible,"Done remains usable at content top "+state);
                    Verify(true,"Codex grants real footer walkthrough complete "+state);
                }finally{codexAssociations.Remove(association);}
            }
        }finally{DesktopInput.Trace=trace;SettingsStore.Save(original);}
    }
}
