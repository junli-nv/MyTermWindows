using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
namespace MyTerm.NativePrototype;
internal static class ShellPrototypeChecks
{
    internal static async Task Run(PrototypeWindow window,string codex,string cygwin)
    {
        var lines=new List<string>();void Check(bool ok,string name){if(!ok)throw new Exception(name);lines.Add("PASS "+name);File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"native-shell-checks.txt"),lines);}
        using(var session=window.Add(codex,["--help"],"Codex CLI")){
            await PrototypeChecks.Until(()=>Task.FromResult(session.RawOutput.Contains("Usage:")),10);
            var hwnd=NativeScreen.Handle(window.Terminals[^1].View);
            Check((await NativeScreen.Read(hwnd)).Contains("Usage:"),"installed Codex CLI help executes and renders in native terminal without a network task");
        }
        string codexHome=Path.Combine(AppContext.BaseDirectory,"isolated-codex-home-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(codexHome);
        using(var session=window.Add(codex,["--no-alt-screen","--cd",codexHome,"--sandbox","read-only"],"Codex isolated TUI",new Dictionary<string,string>{{"CODEX_HOME",codexHome}})){
            await PrototypeChecks.Until(()=>Task.FromResult(session.Running),8);var hwnd=NativeScreen.Handle(window.Terminals[^1].View);
            await PrototypeChecks.Until(async()=>{var screen=await NativeScreen.Read(hwnd);return screen.Contains("Welcome to Codex")||screen.Contains("Sign in with")||screen.Contains("Sign in to Codex");},15);
            Check(true,"installed Codex interactive sign-in TUI renders with an isolated empty CODEX_HOME; no account loaded or task submitted");
        }
        string home=Path.Combine(AppContext.BaseDirectory,"isolated-cygwin-home");Directory.CreateDirectory(home);
        using(var session=window.Add(cygwin,["--noprofile","--norc","-i"],"Cygwin",new Dictionary<string,string>{{"HOME",home.Replace('\\','/')},{"LANG","C.UTF-8"},{"LC_ALL","C.UTF-8"}})){
            await PrototypeChecks.Until(()=>Task.FromResult(session.Running),8);await Task.Delay(400);
            session.WriteInput("printf 'NATIVE_CYGWIN_中文_46\\n'\r");var hwnd=NativeScreen.Handle(window.Terminals[^1].View);
            await PrototypeChecks.Until(async()=>Regex.IsMatch(await NativeScreen.Read(hwnd),@"(?m)^NATIVE_CYGWIN_中文_46\s*$"),10);
            Check(true,"installed Cygwin bash executes Unicode input and returns actual rendered output");
        }
        lines.Add("SCOPE no Codex login/task was performed. Existing SSH association, approvals and network execution are not yet migrated to the prototype.");
        File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"native-shell-checks.txt"),lines);Application.Current.Shutdown(0);
    }
}
