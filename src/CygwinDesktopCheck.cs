using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
namespace MyTerm.Windows;

internal static class CygwinDesktopCheck
{
    public static async Task Run(Window owner,Action<bool,string> check)
    {
        var root=CygwinIntegration.ResolveRoot();if(root.Length==0){check(true,"Cygwin not installed; real-shell check skipped");return;}
        var directory=Path.Combine(AppContext.BaseDirectory,"cygwin fixture 中文 "+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        var settings=SettingsStore.Current with{LocalShell=LocalShell.Cygwin,CygwinRoot=root,LocalDirectory=directory};settings.Validate();
        var environment=CygwinIntegration.EnvironmentFor(settings);environment["HOME"]=directory;environment["HISTFILE"]="/dev/null";environment["MYTERM_CYGWIN_EXPECTED_CWD"]=directory;
        var window=new Window{Owner=owner,Title="Synthetic Cygwin terminal regression",Width=960,Height=640,ShowInTaskbar=false};
        using var pane=new TerminalPane(settings.ShellPath,settings.ShellArguments,_=>{},settings.WorkingDirectory,environment,logging:SessionLogging.Never);window.Content=pane;
        var finished=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);Exception? failure=null;
        window.Loaded+=async(_,_)=>{
            try{
                async Task Until(Func<Task<bool>> condition){using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(15));while(!await condition()){if(deadline.IsCancellationRequested)throw new Exception("Cygwin terminal check timed out: "+pane.DiagnosticState+"; "+pane.InitializationError);await Task.Delay(100);}}
                await Until(()=>Task.FromResult(pane.Running));
                DesktopInput.RequireDesktop();await DesktopInput.Activate(window);await DesktopInput.Click(pane);
                async Task Command(string text){await DesktopInput.Text(text.TrimEnd('\r'));await DesktopInput.Keys(0x0D);}
                var marker="MYTERM_CYGWIN_"+Guid.NewGuid().ToString("N");var cwdMarker="CWD_OK_"+Guid.NewGuid().ToString("N");await Command("printf '\\n"+marker+"\\n'; /usr/bin/uname -s; [ \"$(/usr/bin/cygpath -w \"$PWD\")\" = \"$MYTERM_CYGWIN_EXPECTED_CWD\" ] && printf '\\n"+cwdMarker+"\\n'\r");
                await Until(async()=>{var text=await pane.ReadScreen();return Regex.IsMatch(text,@"(?m)^\s*"+marker+@"\s*$")&&Regex.IsMatch(text,@"(?m)^CYGWIN_NT-[^\r\n]+")&&Regex.IsMatch(text,@"(?m)^\s*"+cwdMarker+@"\s*$");});
                check(true,"real embedded Cygwin Bash executes input, reports CYGWIN and preserves a Unicode/space working directory");
                await Task.Delay(150);
                await Command("exit\r");await Until(()=>Task.FromResult(pane.Stopped));check(!pane.Running,"Cygwin shell exits cleanly");
            }catch(Exception ex){failure=ex;try{File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"cygwin-terminal-failure.txt"),await pane.ReadScreen());}catch{}}
            finally{pane.Dispose();window.Close();finished.TrySetResult();}
        };
        try{window.Show();await finished.Task;if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();}finally{try{Directory.Delete(directory,true);}catch(IOException){}}
    }
}
