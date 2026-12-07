using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
namespace MyTerm.NativePrototype;
internal static class Program
{
    [DllImport("kernel32.dll")]private static extern bool FreeConsole();
    [DllImport("kernel32.dll")]private static extern bool SetStdHandle(int id,IntPtr value);
    [STAThread]public static int Main(string[] args)
    {
        FreeConsole();SetStdHandle(-10,0);SetStdHandle(-11,0);SetStdHandle(-12,0);
        var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
        if(args.Contains("--check"))foreach(string name in new[]{"prototype-failure.txt","native-raw-failure.json","native-uia.json","native-checks.txt"})File.Delete(Path.Combine(AppContext.BaseDirectory,name));
        app.DispatcherUnhandledException+=(_,e)=>{File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"prototype-failure.txt"),e.Exception.ToString());app.Shutdown(1);e.Handled=true;};
        var window=new PrototypeWindow();
        window.Loaded+=async(_,_)=>{
            try{
                var fixture=args.FirstOrDefault(arg=>arg.StartsWith("--fixture="));
                if(fixture!=null){await SshPrototypeChecks.Run(window,fixture[10..]);return;}
                var codex=args.FirstOrDefault(arg=>arg.StartsWith("--codex="));var cygwin=args.FirstOrDefault(arg=>arg.StartsWith("--cygwin="));
                if(codex!=null&&cygwin!=null){await ShellPrototypeChecks.Run(window,codex[8..],cygwin[9..]);return;}
                var first=window.AddCmd();
                if(args.Contains("--check"))try{await PrototypeChecks.Run(window,first);}catch{File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"native-raw-failure.json"),System.Text.Json.JsonSerializer.Serialize(first.RawOutput));throw;}
                var bench=args.FirstOrDefault(arg=>arg.StartsWith("--bench="));
                if(bench!=null){
                    int count=int.Parse(bench[8..]);if(count is <1 or >10)throw new ArgumentOutOfRangeException(nameof(count));
                    var sessions=new List<NativeSession>{first};await PrototypeChecks.Until(()=>Task.FromResult(first.Running),10);
                    for(int i=1;i<count;i++){var session=window.AddCmd();sessions.Add(session);await PrototypeChecks.Until(()=>Task.FromResult(session.Running),10);}
                    foreach(var session in sessions)session.WriteInput("echo BENCH_READY_123\r");
                    await PrototypeChecks.Until(()=>Task.FromResult(sessions.All(session=>System.Text.RegularExpressions.Regex.Matches(session.RawOutput,"BENCH_READY_123").Count>=2)),10);
                    File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"bench-ready.json"),System.Text.Json.JsonSerializer.Serialize(new{backend="native",count,window.FirstReadyMilliseconds}));
                    var deadline=DateTime.UtcNow.AddSeconds(45);while(!File.Exists(Path.Combine(AppContext.BaseDirectory,"bench-stop"))&&DateTime.UtcNow<deadline)await Task.Delay(100);app.Shutdown(0);
                }
            }catch(Exception e){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"prototype-failure.txt"),e.ToString());app.Shutdown(1);}
        };
        return app.Run(window);
    }
}
