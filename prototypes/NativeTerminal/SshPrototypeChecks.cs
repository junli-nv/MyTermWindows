using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using MyTerm.Windows;
namespace MyTerm.NativePrototype;
internal static class SshPrototypeChecks
{
    internal static async Task Run(PrototypeWindow window,string fixtureFile)
    {
        using var document=JsonDocument.Parse(File.ReadAllText(fixtureFile));var fixture=document.RootElement;
        string Get(string name)=>fixture.GetProperty(name).GetString()!;
        string config=Get("config"),helper=Get("helper"),trzsz=Get("trzsz"),directory=Get("directory"),source=Get("source"),uploadDirectory=Get("uploads"),home=Get("home"),downloads=Get("downloads"),sender=Get("sender");
        var report=new List<string>();void Check(bool ok,string name){if(!ok)throw new Exception(name);report.Add("PASS "+name);File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"native-ssh-checks.txt"),report);}
        var ssh=Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh.exe");
        string[] Arguments(int hops,string? command=null){var result=new List<string>{"--dragfile",ssh,"-F",config,"-tt","-e","none","-o","ProxyCommand="+WindowsCommandLine.Build(helper.Replace('\\','/'),["--ssh-jump",string.Join(',',new[]{"gate-a","gate-b","gate-c"}.Take(hops)),config.Replace('\\','/'),"%h","%p"]),"--","test-target"};if(command!=null)result.Add(command);return result.ToArray();}
        NativeSession? current=null;
        try{
            foreach(int hops in new[]{1,2,3,3}){
                current=window.Add(trzsz,Arguments(hops),hops+" hops / 跳板");
                await PrototypeChecks.Until(()=>Task.FromResult(current.Running),8);await Task.Delay(400);
                var hwnd=NativeScreen.Handle(window.Terminals[^1].View);string marker="NATIVE_HOP_"+hops+"_"+Guid.NewGuid().ToString("N");
                current.WriteInput("echo "+marker+"\r");
                await PrototypeChecks.Until(async()=>Regex.IsMatch(await NativeScreen.Read(hwnd),@"(?m)^\s*"+marker+@"\s*$"),20);
                Check(true,hops+"-hop production trzsz/ConPTY/Askpass-helper route executes real target input and exposes rendered output");
                if(hops==3)NativeScreen.Capture(new System.Windows.Interop.WindowInteropHelper(window).Handle,Path.Combine(AppContext.BaseDirectory,"native-ssh-smoke.png"));
                current.Dispose();Check(!current.Running,"cancel closes native "+hops+"-hop terminal process");current=null;
            }
            string remoteCommand=WindowsCommandLine.Build("powershell.exe",["-NoProfile","-NonInteractive","-Command","& '"+sender.Replace("'","''")+"' -q -y '"+source.Replace("'","''")+"'"]);
            current=window.Add(trzsz,Arguments(3,remoteCommand),"trzsz download / 下载",new Dictionary<string,string>{{"USERPROFILE",home}});
            string received=Path.Combine(downloads,Path.GetFileName(source));var expected=File.ReadAllBytes(source);
            await PrototypeChecks.Until(()=>Task.FromResult(File.Exists(received)&&TryEqual(received,expected)),25);
            Check(true,"native-rendered three-hop trzsz download preserves Unicode filename and complete binary payload");current.Dispose();current=null;
            current=window.Add(trzsz,Arguments(3,"cmd.exe /d /q /k"),"trzsz upload / 上传");await PrototypeChecks.Until(()=>Task.FromResult(current.Running),8);await Task.Delay(500);
            string sentinel=Path.Combine(directory,"upload-shell-ready.txt");
            current.WriteInput("set \"PATH="+Path.GetDirectoryName(sender)+";%PATH%\"\rcd /d \""+uploadDirectory+"\"\recho READY > \""+sentinel+"\"\r");
            await PrototypeChecks.Until(()=>Task.FromResult(File.Exists(sentinel)),15);await Task.Delay(200);
            current.WriteInput("\""+source+"\" ");string uploaded=Path.Combine(uploadDirectory,Path.GetFileName(source));
            await PrototypeChecks.Until(()=>Task.FromResult(File.Exists(uploaded)&&TryEqual(uploaded,expected)),25);
            Check(true,"native-rendered three-hop trzsz upload preserves Unicode filename and complete binary payload");
            await PrototypeChecks.Until(()=>Task.FromResult(current.RawOutput.Contains("Saved 1 file/directory")),10);await Task.Delay(400);
            current.WriteInput("exit\r");await PrototypeChecks.Until(()=>Task.FromResult(!current.Running),8);
            Check(true,"upload shell exits cleanly before fixture teardown");
        }catch{if(current!=null)File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"native-ssh-failure-output.json"),JsonSerializer.Serialize(current.RawOutput));throw;}
        finally{current?.Dispose();}
        Application.Current.Shutdown(0);
    }
    private static bool TryEqual(string path,byte[] expected){try{return File.ReadAllBytes(path).SequenceEqual(expected);}catch(IOException){return false;}}
}
