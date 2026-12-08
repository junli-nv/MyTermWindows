using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;
namespace MyTerm.Windows;

// Real rendered terminals against the loopback fixture only. No saved profiles.
internal static class SshTerminalDesktopCheck
{
    public static void Run(ServerProfile profile,Action<bool,string> check,string label)
    {
        if(Application.Current==null){var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};SettingsStore.Initialize(true);L10n.Initialize(app);UiTheme.Initialize(app);}
        var window=new Window{Title="Synthetic SSH terminal regression",Width=960,Height=640,ShowInTaskbar=false};
        using var authentication=SshAuthentication.Create(profile,window).GetAwaiter().GetResult();
        using var pane=new TerminalPane(SshTools.Executable,authentication.Arguments(false).Concat(["cmd.exe /d /q /k"]).ToArray(),_=>{},environment:authentication.Environment,remote:true,logging:SessionLogging.Never);
        window.Content=pane;var frame=new DispatcherFrame();Exception? failure=null;
        window.Closed+=(_,_)=>frame.Continue=false;
        window.Loaded+=async(_,_)=>{
            try{
                DesktopInput.RequireDesktop();await DesktopInput.Activate(window);await DesktopInput.Click(pane);
                async Task Until(Func<Task<bool>> predicate,string reason){using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(20));while(!await predicate()){if(deadline.IsCancellationRequested)throw new Exception(reason+"; "+pane.DiagnosticState+"; "+pane.InitializationError);await Task.Delay(100);}}
                await Until(()=>Task.FromResult(authentication.IsAuthenticated&&pane.Running),"Target terminal authentication did not complete");
                await Until(async()=>Regex.IsMatch(await pane.ReadScreen(),@"(?m)>\s*$"),"Fixture shell prompt did not become ready");await DesktopInput.Click(pane);
                // Actual input goes to the default remote shell, with a line-only
                // assertion to distinguish executed output from terminal input echo.
                var marker="MYTERM_INTERACTIVE_"+Guid.NewGuid().ToString("N");
                await DesktopInput.Text("echo "+marker);await DesktopInput.Keys(0x0D);
                await Until(async()=>Regex.IsMatch(await pane.ReadScreen(),@"(?m)^\s*"+marker+@"\s*$"),"Terminal did not execute interactive input");
                check(true,label+" renders output from actual terminal input");
                await DesktopInput.Text("exit");await DesktopInput.Keys(0x0D);await Until(()=>Task.FromResult(pane.Stopped),"Terminal did not close after remote shell exit");
                check(!pane.Running,label+" exits and drains the terminal");
            }catch(Exception ex){failure=ex;}
            finally{pane.Dispose();window.Close();}
        };
        window.Show();Dispatcher.PushFrame(frame);if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
