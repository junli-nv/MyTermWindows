using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
namespace MyTerm.Windows;
// Explicit, one-time development invocation only. Never loads saved profiles.
internal static class LinuxNodeChecks
{
    internal sealed record ProvisionSpec(ServerProfile Profile,string PublicKeyFile);
    internal static int Provision(string path)
    {
        var spec=JsonSerializer.Deserialize<ProvisionSpec>(File.ReadAllText(path))??throw new IOException("Missing isolated node specification");
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};SettingsStore.Initialize(true);L10n.Initialize(app);UiTheme.Initialize(app);
        var owner=new Window{Title="One-time Linux test authentication",Width=500,Height=180,Content=new System.Windows.Controls.TextBlock{Text="One-time SSH regression node authentication",Margin=new Thickness(24)}};
        var frame=new DispatcherFrame();int code=1;owner.Closed+=(_,_)=>frame.Continue=false;
        owner.Loaded+=async(_,_)=>{
            try{
                var dialog=new SshPasswordWindow("Linux regression",spec.Profile.User+"@"+spec.Profile.Host,false){Owner=owner};if(dialog.ShowDialog()!=true)return;
                using var auth=await SshAuthentication.Create(spec.Profile,owner,dialog.Answer);
                string key=File.ReadAllText(spec.PublicKeyFile).Trim();if(!key.StartsWith("ssh-ed25519 ")||key.Contains('\n')||!key.EndsWith("MyTerm-one-time-regression"))throw new IOException("Unexpected regression public key");
                static string Q(string value)=>"'"+value.Replace("'","'\"'\"'")+"'";
                string command="umask 077; mkdir -p ~/.ssh; touch ~/.ssh/authorized_keys; grep -Fqx -- "+Q(key)+" ~/.ssh/authorized_keys || printf '%s\\n' "+Q(key)+" >> ~/.ssh/authorized_keys; command -v tmux; tmux -V";
                using var process=new Process{StartInfo=new ProcessStartInfo(SshTools.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true}};
                foreach(var arg in auth.OptionsFor(false).Concat(["--",spec.Profile.Host,command]))process.StartInfo.ArgumentList.Add(arg);foreach(var pair in auth.Environment)process.StartInfo.Environment[pair.Key]=pair.Value;
                process.Start();process.StandardInput.Close();var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(40));
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(path)!,"provision-result.txt"),(process.ExitCode==0?"PASS":"FAIL")+" one-time native Windows SSH authentication and temporary public key\n"+await stdout+(process.ExitCode==0?"":await stderr));code=process.ExitCode;
            }catch(Exception e){File.WriteAllText(Path.Combine(Path.GetDirectoryName(path)!,"provision-result.txt"),"FAIL "+e.GetType().Name+": "+e.Message);}
            finally{owner.Close();}
        };
        owner.Show();Dispatcher.PushFrame(frame);return code;
    }
}
