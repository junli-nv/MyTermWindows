using System.IO;
using System.Windows;
namespace MyTerm.Windows;
public static class Program
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool FreeConsole();
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool SetStdHandle(int id,IntPtr handle);
    [STAThread] public static int Main(string[] args)
    {
        if(args.Length==2&&args[0]=="--input-fixture")return InputFixture.Run(int.Parse(args[1]));
        // A GUI app launched by dotnet/SSH must not pass the caller's redirected handles into ConPTY children.
        FreeConsole();
        SetStdHandle(-10,IntPtr.Zero);SetStdHandle(-11,IntPtr.Zero);SetStdHandle(-12,IntPtr.Zero);
        Directory.CreateDirectory(ProfileStore.DirectoryPath);
        if(args.Contains("--ssh-integration"))return SshIntegrationChecks.Run(args.Last());
        if(args.Contains("--self-test"))return CoreChecks.Run();
        Environment.SetEnvironmentVariable("PATH",Path.Combine(Environment.SystemDirectory,"OpenSSH")+";"+Environment.GetEnvironmentVariable("PATH"));
        using var watchdog=args.Contains("--smoke-test")?new System.Threading.Timer(_=>{File.AppendAllText(Path.Combine(AppContext.BaseDirectory,"smoke-result.txt"),"\nFAIL process watchdog expired after 40s");Environment.Exit(124);},null,40000,Timeout.Infinite):null;
        var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
        SettingsStore.Initialize(args.Contains("--smoke-test"));
        UiTheme.Initialize(app);
        app.DispatcherUnhandledException+=(_,e)=>{
            File.AppendAllText(Path.Combine(ProfileStore.DirectoryPath,"error.log"),DateTimeOffset.Now+" "+e.Exception+Environment.NewLine);
            if(args.Contains("--smoke-test")){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"smoke-result.txt"),"FAIL dispatcher: "+e.Exception);Environment.Exit(1);}
            MessageBox.Show(e.Exception.Message,"MyTerm",MessageBoxButton.OK,MessageBoxImage.Error);e.Handled=true;
        };
        return app.Run(new MainWindow(args.Contains("--smoke-test")));
    }
}
