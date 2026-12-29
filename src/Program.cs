using System.IO;
using System.Windows;
namespace MyTerm.Windows;
public static class Program
{
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool FreeConsole();
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] private static extern bool SetStdHandle(int id,IntPtr handle);
    [STAThread] public static int Main(string[] args)
    {
        if(string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath),"MyTerm.Askpass",StringComparison.OrdinalIgnoreCase))return args.FirstOrDefault() switch{"--ssh-proxy"=>SshProxy.Run(args[1..]),"--ssh-jump"=>SshJumpProxy.Run(args[1..]),_=>SshAskpass.Run(args)};
        if(CodexProtocolFixture.IsActive)return CodexProtocolFixture.Run(args);
        if(args.Length==1&&args[0]=="--myterm-mcp")return CodexMcp.Run();
        if(args.Length==2&&args[0]=="--input-fixture")return InputFixture.Run(int.Parse(args[1]));
        if(args.Length==2&&args[0]=="--keyboard-fixture")return InputFixture.RunKeyboard(args[1]);
        if(args.Length==2&&args[0]=="--mouse-fixture")return InputFixture.RunMouse(args[1]);
        if(args.Length==2&&args[0]=="--pty-fixture")return InputFixture.RunPty(args[1]);
        // A GUI app launched by dotnet/SSH must not pass the caller's redirected handles into ConPTY children.
        FreeConsole();
        SetStdHandle(-10,IntPtr.Zero);SetStdHandle(-11,IntPtr.Zero);SetStdHandle(-12,IntPtr.Zero);
        if(args.Length==3&&args[0]=="--file-drag-fixture")return FileDragFixture.Run(args[1]);
        if(args.Length==2&&args[0]=="--provision-linux-test")return LinuxNodeChecks.Provision(args[1]);
        bool interactive=args.Contains("--interactive-ui");
        if(args.Contains("--session-exit-ui-test")&&(!interactive||!args.Contains("--smoke-test")))return 2;
        if(args.Contains("--wsl-ui-test")&&(!interactive||!args.Contains("--smoke-test")))return 2;
        if(args.Contains("--performance-test")&&(!interactive||!args.Contains("--smoke-test")))return 2;
        if(interactive&&!args.Contains("--smoke-test"))return 2; // Never drive a customer's settings/session instance.
        if(!interactive&&args.Contains("--smoke-test")){AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable",true);System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;}
        Directory.CreateDirectory(ProfileStore.DirectoryPath);
        if(args.Contains("--ssh-integration"))return SshIntegrationChecks.Run(args.Last());
        if(args.Contains("--self-test")&&args.Contains("--codex-background-real-check"))return CodexBackgroundRealCheck.Run();
        if(args.Contains("--self-test"))return CoreChecks.Run();
        if(args.Contains("--codex-mcp-live-test"))return CodexMcpLiveCheck.Run();
        using var watchdog=args.Contains("--smoke-test")?new System.Threading.Timer(_=>{File.AppendAllText(Path.Combine(AppContext.BaseDirectory,args.Contains("--mouse-ui-test")?"mouse-ui-result.txt":args.Contains("--tmux-ui-test")?"tmux-ui-result.txt":interactive?"interactive-ui-result.txt":"smoke-result.txt"),"\nFAIL process watchdog expired");Environment.Exit(124);},null,interactive?((args.Contains("--mouse-ui-test")||args.Contains("--tmux-ui-test"))?1200000:900000):40000,Timeout.Infinite):null;
        var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
        SettingsStore.Initialize(args.Contains("--smoke-test"));
        if(interactive)SettingsStore.Save(SettingsStore.Current with{LocalShell=LocalShell.CommandPrompt,Theme=AppTheme.Dark,Language=InterfaceLanguage.Chinese});
        L10n.Initialize(app);
        UiTheme.Initialize(app);
        app.DispatcherUnhandledException+=(_,e)=>{
            File.AppendAllText(Path.Combine(ProfileStore.DirectoryPath,"error.log"),DateTimeOffset.Now+" "+e.Exception+Environment.NewLine);
            if(args.Contains("--smoke-test")){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"smoke-result.txt"),"FAIL dispatcher: "+e.Exception);Environment.Exit(1);}
            AppDialog.Show(e.Exception.Message,"MyTerm",MessageBoxButton.OK,MessageBoxImage.Error);e.Handled=true;
        };
        if(args.Length==2&&args[0]=="--profile-connectivity-check"&&Guid.TryParse(args[1],out var profileId)){var profile=ProfileStore.Load().FirstOrDefault(item=>item.Id==profileId);if(profile==null)return 2;return app.Run(new SshConnectionTestWindow(profile,automated:true));}
        return app.Run(new MainWindow(args.Contains("--smoke-test")));
    }
}
