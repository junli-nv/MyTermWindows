using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
namespace MyTerm.Windows;
public static class SshIntegrationChecks
{
    public static int Run(string user)
    {
        var report=new StringBuilder();var servers=new List<Process>();var logs=new List<Task<string>>();
        string directory=Path.Combine(AppContext.BaseDirectory,"ssh-fixture-"+Guid.NewGuid().ToString("N"));
        void Check(bool ok,string name){if(!ok)throw new Exception(name);report.AppendLine("PASS "+name);}
        try{
            if(!WindowsIdentity.GetCurrent().IsSystem)throw new Exception("Isolated Windows sshd checks require SYSTEM; run via the temporary test task.");
            Directory.CreateDirectory(directory);
            var acl=new DirectorySecurity();acl.SetAccessRuleProtection(true,false);
            foreach(var sid in new[]{WellKnownSidType.LocalSystemSid,WellKnownSidType.BuiltinAdministratorsSid})acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid,null),FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
            new DirectoryInfo(directory).SetAccessControl(acl);
            string bin=Path.Combine(Environment.SystemDirectory,"OpenSSH"),hostKey=Path.Combine(directory,"host"),key=Path.Combine(directory,"client"),authorized=Path.Combine(directory,"authorized_keys");
            static string Q(string value)=>"\""+value.Replace('\\','/')+"\"";
            foreach(var file in new[]{hostKey,key}){
                var generated=SshTools.Run(Path.Combine(bin,"ssh-keygen.exe"),["-q","-t","ed25519","-N","","-f",file]).GetAwaiter().GetResult();
                Check(generated.Code==0,"ephemeral key generation");
            }
            File.Copy(key+".pub",authorized);
            int Port(){var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int p=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();return p;}
            var ports=new[]{Port(),Port(),Port()};
            while(ports.Distinct().Count()!=3)ports=[Port(),Port(),Port()];
            bool Listening(int port){try{using var client=new TcpClient();var task=client.ConnectAsync(IPAddress.Loopback,port);return task.Wait(100)&&client.Connected;}catch{return false;}}
            for(int i=0;i<3;i++){
                string config=Path.Combine(directory,"sshd-"+i+".conf");
                File.WriteAllText(config,"Port "+ports[i]+"\nListenAddress 127.0.0.1\nHostKey "+Q(hostKey)+"\nAuthorizedKeysFile "+Q(authorized)+"\nPidFile "+Q(Path.Combine(directory,"pid-"+i))+"\nStrictModes no\nPubkeyAuthentication yes\nPasswordAuthentication yes\nAllowTcpForwarding yes\nAllowUsers "+user+"\nLogLevel ERROR\n");
                var info=new ProcessStartInfo(Path.Combine(bin,"sshd.exe")){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
                foreach(var a in new[]{"-D","-e","-f",config})info.ArgumentList.Add(a);
                var process=Process.Start(info)!;servers.Add(process);logs.Add(process.StandardError.ReadToEndAsync());logs.Add(process.StandardOutput.ReadToEndAsync());
                var wait=Stopwatch.StartNew();while(!Listening(ports[i])&&!process.HasExited&&wait.ElapsedMilliseconds<7000)Thread.Sleep(60);
                Check(Listening(ports[i]),"isolated loopback sshd "+i);
            }
            string known=Path.Combine(directory,"known_hosts");
            var hostPublic=File.ReadAllText(hostKey+".pub").Split(' ',StringSplitOptions.RemoveEmptyEntries);
            File.WriteAllLines(known,ports.Select(p=>"[127.0.0.1]:"+p+" "+hostPublic[0]+" "+hostPublic[1]));
            string clientConfig=Path.Combine(directory,"config");
            File.WriteAllText(clientConfig,"Host gate-a\n HostName 127.0.0.1\n Port "+ports[0]+"\nHost gate-b\n HostName 127.0.0.1\n Port "+ports[1]+"\nHost test-target\n HostName 127.0.0.1\n Port "+ports[2]+"\nHost *\n User "+user+"\n IdentityFile "+Q(key)+"\n IdentitiesOnly yes\n UserKnownHostsFile "+Q(known)+"\n StrictHostKeyChecking yes\n BatchMode yes\n ConnectTimeout 5\n ConnectionAttempts 1\n LogLevel ERROR\n");
            var alias=new ServerProfile{Host="test-target",ConfigFile=clientConfig,Authentication=AuthenticationMode.Key};
            var direct=alias with{Host="127.0.0.1",User=user,Port=ports[2],KeyFile=key};
            void Echo(ServerProfile p,string name){
                var args=p.SshOptions(false).Concat(["--",p.Host,"echo MYTERM_SSH_OK"]);
                var result=SshTools.Run(SshTools.Executable,args,25).GetAwaiter().GetResult();
                if(result.Code!=0)throw new Exception(name+": "+result.Error);
                Check(result.Output.Contains("MYTERM_SSH_OK"),name);
            }
            Echo(direct,"real key direct connection");
            Echo(alias,"real SSH config alias connection");
            Echo(alias with{JumpHost="gate-a"},"real single ProxyJump");
            Echo(alias with{JumpHost="gate-a,gate-b"},"real two-level ProxyJump");
            Echo(alias,"real reconnect after completed session");
            var output=new StringBuilder();using var exited=new ManualResetEventSlim();
            using(var interactive=new ConPtySession()){
                interactive.Output+=bytes=>{lock(output)output.Append(Encoding.UTF8.GetString(bytes));};
                interactive.Exited+=_=>exited.Set();
                interactive.Start(SshTools.Executable,alias.SshArguments().Concat(["echo MYTERM_INTERACTIVE_OK"]).ToArray());
                Check(exited.Wait(15000),"interactive SSH process exit");
                var wait=Stopwatch.StartNew();bool found=false;while(wait.ElapsedMilliseconds<3000){lock(output)found=output.ToString().Contains("MYTERM_INTERACTIVE_OK");if(found)break;Thread.Sleep(30);}
                Check(found,"SSH through ConPTY terminal");
            }
            output.Clear();
            using(var password=new ConPtySession()){
                password.Output+=bytes=>{lock(output)output.Append(Encoding.UTF8.GetString(bytes));};
                var p=alias with{Authentication=AuthenticationMode.Password};
                password.Start(SshTools.Executable,new[]{"-o","BatchMode=no","-o","NumberOfPasswordPrompts=1"}.Concat(p.SshArguments()).ToArray());
                var wait=Stopwatch.StartNew();bool prompt=false;while(wait.ElapsedMilliseconds<10000){lock(output)prompt=output.ToString().Contains("password:",StringComparison.OrdinalIgnoreCase);if(prompt)break;Thread.Sleep(50);}
                Check(prompt,"real password challenge, cancelled before submitting any password");
                password.Dispose();Check(!password.IsRunning,"cancel authentication cleans SSH process");
            }
            report.AppendLine("ALL LIVE SSH CHECKS PASSED");
            return 0;
        }catch(Exception ex){report.AppendLine("FAIL "+ex);return 1;}
        finally{
            foreach(var process in servers){try{if(!process.HasExited)process.Kill(true);process.WaitForExit(5000);}catch{}process.Dispose();}
            foreach(var log in logs){try{if(log.Wait(2000)&&log.Result.Length>0)report.AppendLine("SSHD diagnostic: "+log.Result[..Math.Min(5000,log.Result.Length)]);}catch{}}
            try{Directory.Delete(directory,true);}catch(Exception ex){report.AppendLine("Fixture cleanup: "+ex.Message);}
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"ssh-integration-result.txt"),report.ToString());
        }
    }
}
