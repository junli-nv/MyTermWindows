using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Windows;
namespace MyTerm.Windows;
public static class SshIntegrationChecks
{
    public static int Run(string user)
    {
        var report=new StringBuilder();var servers=new List<Process>();var logs=new List<Task<string>>();
        string directory=Path.Combine(AppContext.BaseDirectory,"ssh-fixture-"+Guid.NewGuid().ToString("N"));
        void Check(bool ok,string name){if(!ok)throw new Exception(name);report.AppendLine("PASS "+name);File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"ssh-integration-result.txt"),report.ToString());}
        try{
            // The fixture is loopback-only and runs under the invoking account; no service or scheduled task is installed.
            Directory.CreateDirectory(directory);
            var acl=new DirectorySecurity();acl.SetAccessRuleProtection(true,false);
            foreach(var sid in new[]{WellKnownSidType.LocalSystemSid,WellKnownSidType.BuiltinAdministratorsSid})acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid,null),FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
            new DirectoryInfo(directory).SetAccessControl(acl);
            string bin=Path.Combine(Environment.SystemDirectory,"OpenSSH"),hostKey=Path.Combine(directory,"host"),key=Path.Combine(directory,"client"),authorized=Path.Combine(directory,"authorized_keys");
            static string Q(string value)=>"\""+value.Replace('\\','/')+"\"";
            foreach(var file in new[]{hostKey,key}){
                var generated=SshTools.Run(SshTools.KeygenExecutable,["-q","-t","ed25519","-N","","-f",file]).GetAwaiter().GetResult();
                Check(generated.Code==0,"ephemeral key generation");
            }
            File.Copy(key+".pub",authorized);
            int Port(){var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();int p=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();return p;}
            var ports=new[]{Port(),Port(),Port(),Port()};
            while(ports.Distinct().Count()!=4)ports=[Port(),Port(),Port(),Port()];
            bool Listening(int port){try{using var client=new TcpClient();var task=client.ConnectAsync(IPAddress.Loopback,port);return task.Wait(100)&&client.Connected;}catch{return false;}}
            for(int i=0;i<ports.Length;i++){
                string config=Path.Combine(directory,"sshd-"+i+".conf");
                File.WriteAllText(config,"Port "+ports[i]+"\nListenAddress 127.0.0.1\nHostKey "+Q(hostKey)+"\nAuthorizedKeysFile "+Q(authorized)+"\nPidFile "+Q(Path.Combine(directory,"pid-"+i))+"\nStrictModes no\nPubkeyAuthentication yes\nPasswordAuthentication yes\nAllowTcpForwarding yes\nSubsystem sftp internal-sftp\nAllowUsers "+user+"\nLogLevel ERROR\n");
                var info=new ProcessStartInfo(Path.Combine(bin,"sshd.exe")){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
                foreach(var a in new[]{"-D","-e","-f",config})info.ArgumentList.Add(a);
                var process=Process.Start(info)!;servers.Add(process);logs.Add(process.StandardError.ReadToEndAsync());logs.Add(process.StandardOutput.ReadToEndAsync());
                var wait=Stopwatch.StartNew();while(!Listening(ports[i])&&!process.HasExited&&wait.ElapsedMilliseconds<7000)Thread.Sleep(60);
                Check(Listening(ports[i]),"isolated loopback sshd "+i);
            }
            string known=Path.Combine(directory,"known_hosts");
            var hostPublic=File.ReadAllText(hostKey+".pub").Split(' ',StringSplitOptions.RemoveEmptyEntries);
            File.WriteAllLines(known,ports.Select(p=>"[127.0.0.1]:"+p+" "+hostPublic[0]+" "+hostPublic[1]));
            string clientConfig=Path.Combine(directory,"SSH config with spaces");
            File.WriteAllText(clientConfig,"Host gate-a\n HostName 127.0.0.1\n Port "+ports[0]+"\nHost gate-b\n HostName 127.0.0.1\n Port "+ports[1]+"\nHost test-target\n HostName 127.0.0.1\n Port "+ports[2]+"\nHost *\n User "+user+"\n IdentityFile "+Q(key)+"\n IdentitiesOnly yes\n UserKnownHostsFile "+Q(known)+"\n StrictHostKeyChecking yes\n BatchMode yes\n ConnectTimeout 5\n ConnectionAttempts 1\n LogLevel ERROR\n");
            File.AppendAllText(clientConfig,"\nHost inherited-target\n HostName 127.0.0.1\n Port "+ports[2]+"\n ProxyJump gate-a,gate-b\n");
            File.AppendAllText(clientConfig,"\nHost gate-c\n HostName 127.0.0.1\n Port "+ports[3]+"\n");
            File.AppendAllText(clientConfig,"\nHost *\n ProxyJump none\n ProxyCommand none\n IdentityAgent none\n");
            var alias=new ServerProfile{Host="test-target",ConfigFile=clientConfig,Authentication=AuthenticationMode.Key};
            var direct=alias with{Host="127.0.0.1",User=user,Port=ports[2],KeyFile=key};
            void CheckExitedSshRoutes(){
                var bash=CygwinIntegration.Executable("");Check(bash.Length>0,"Cygwin remote Bash fixture exists for actual SSH Ctrl+D");
                string home=Path.Combine(directory,"SSH EOF home");Directory.CreateDirectory(home);string posixHome="/cygdrive/"+char.ToLowerInvariant(home[0])+home[2..].Replace('\\','/');
                string env=Path.Combine(Path.GetDirectoryName(bash)!,"env.exe");Check(File.Exists(env),"isolated Cygwin environment launcher exists");
                string exitCommand="cmd.exe /d /s /c \""+WindowsCommandLine.Build(env.Replace('\\','/'),["HOME="+posixHome,"HISTFILE=/dev/null","/bin/bash","--noprofile","--norc","-i"])+"\"";
                string exitConfig=Path.Combine(directory,"SSH EOF config with spaces");File.WriteAllText(exitConfig,"Host exit-target\n HostName 127.0.0.1\n Port "+ports[2]+"\n RemoteCommand "+exitCommand+"\n"+File.ReadAllText(clientConfig));
                MainWindow.CheckSshExitWorkspace(alias with{Host="exit-target",ConfigFile=exitConfig},Check,"direct");
                MainWindow.CheckSshExitWorkspace(alias with{Host="exit-target",ConfigFile=exitConfig,JumpHost="gate-a,gate-b,gate-c"},Check,"three-hop");
            }
            if(Environment.GetCommandLineArgs().Contains("--ssh-exit-ui-test")){CheckExitedSshRoutes();Check(true,"focused SSH EOF/R reconnect walkthrough complete");return 0;}
            if(Environment.GetCommandLineArgs().Any(arg=>arg is "--ssh-codex2-ui-test" or "--codex-jobs-uia-test")){MainWindow.CheckCodex2Workspace(alias with{JumpHost="gate-a,gate-b,gate-c"},directory,Check);Check(true,"focused Codex 2 desktop workflow complete");return 0;}
            if(Environment.GetCommandLineArgs().Contains("--ssh-background-test")){CodexBackgroundChecks.Run(new Window(),alias with{JumpHost="gate-a,gate-b,gate-c"},directory,Check).GetAwaiter().GetResult();Check(true,"focused background protocol complete");return 0;}
            if(Environment.GetCommandLineArgs().Contains("--ssh-codex2-test")){CodexWorkflowChecks.Run(new Window(),alias with{JumpHost="gate-a,gate-b,gate-c"},directory,Check).GetAwaiter().GetResult();Check(true,"focused Codex 2 protocol workflow complete");return 0;}
            if(Environment.GetCommandLineArgs().Contains("--ssh-grants-test")){MainWindow.CheckCodexGrantWorkspace(alias with{JumpHost="gate-a,gate-b,gate-c"},Check);Check(true,"focused Codex grants footer regression complete");return 0;}
            if(Environment.GetCommandLineArgs().Any(arg=>arg is "--codex-launch-ui-test" or "--codex-agent-ui-test")){MainWindow.CheckCodexLaunchWorkspace(Check);Check(true,"focused Codex launch isolation complete");return 0;}
            if(Environment.GetCommandLineArgs().Contains("--ssh-workspace-test")){
                var workspaceRoute=alias with{JumpHost="gate-a,gate-b,gate-c"};SshTerminalDesktopCheck.Run(workspaceRoute,Check,"workspace fixture route");MainWindow.CheckSftpWorkspace(workspaceRoute,directory,Check);return 0;
            }
            if(Environment.GetCommandLineArgs().Contains("--ssh-keyboard-test")){MainWindow.CheckSshKeyboard(alias,directory,Check,"direct");MainWindow.CheckSshKeyboard(alias with{JumpHost="gate-a,gate-b,gate-c"},directory,Check,"three-hop");Check(true,"focused SSH keyboard regression complete");return 0;}
            if(Environment.GetCommandLineArgs().Contains("--trzsz-ui-test")){TrzszDesktopCheck.Run(alias,directory,Check,"direct");TrzszDesktopCheck.Run(alias with{JumpHost="gate-a,gate-b,gate-c"},directory,Check,"three-hop");Check(true,"focused trzsz desktop regression complete");return 0;}
            void AuthenticationChecks(){
                using var account=new LoopbackPasswordAccount();var owned=new List<WindowsSystemSshFixture>();var authPortsForCleanup=new List<int>();
                try{
                    string systemHost=Path.Combine(directory,"system-host");File.Copy(hostKey,systemHost);var security=new FileSecurity();var administrators=new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null);security.SetOwner(administrators);security.SetAccessRuleProtection(true,false);foreach(var sid in new[]{administrators,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null)})security.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,AccessControlType.Allow));new FileInfo(systemHost).SetAccessControl(security);
                    var authPorts=new[]{Port(),Port()};while(authPorts.Distinct().Count()!=2)authPorts=[Port(),Port()];
                    authPortsForCleanup.AddRange(authPorts);for(int index=0;index<2;index++){
                        string path=Path.Combine(directory,"password-sshd-"+index+".conf");File.WriteAllText(path,"Port "+authPorts[index]+"\nListenAddress 127.0.0.1\nHostKey "+Q(systemHost)+"\nAuthorizedKeysFile none\nStrictModes no\nPubkeyAuthentication yes\nPasswordAuthentication yes\nMaxAuthTries "+(index==0?1:6)+"\nAllowUsers "+account.Name.ToLowerInvariant()+"\nLogLevel ERROR\n");
                        var daemon=new WindowsSystemSshFixture(Path.Combine(bin,"sshd.exe"),path);owned.Add(daemon);var wait=Stopwatch.StartNew();while(!Listening(authPorts[index])&&wait.ElapsedMilliseconds<12000)Thread.Sleep(60);if(!Listening(authPorts[index]))File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"ssh-auth-fixture-failure.txt"),daemon.State+"\n"+(File.Exists(daemon.Log)?File.ReadAllText(daemon.Log):"No daemon log"));Check(Listening(authPorts[index]),"isolated SYSTEM Windows password sshd "+index);
                    }
                    File.AppendAllLines(known,authPorts.Select(port=>"[127.0.0.1]:"+port+" "+hostPublic[0]+" "+hostPublic[1]));string config=Path.Combine(directory,"password-client.conf");File.WriteAllText(config,"Host *\n BatchMode no\n NumberOfPasswordPrompts 3\nInclude "+Q(clientConfig)+"\n");
                    var fallback=new ServerProfile{Host="127.0.0.1",User=account.Name,Port=authPorts[0],KeyFile=key,ConfigFile=config,Authentication=AuthenticationMode.Automatic};var rotation=fallback with{Port=authPorts[1]};
                    using(var authentication=SshAuthentication.Create(rotation with{Authentication=AuthenticationMode.Password},new Window(),initialPassword:account.Password).GetAwaiter().GetResult()){
                        var launch=new ProcessStartInfo(SshTools.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var argument in authentication.OptionsFor(false).Concat(new[]{"--","127.0.0.1","echo MYTERM_WINDOWS_PASSWORD_ACCOUNT_OK"}))launch.ArgumentList.Add(argument);foreach(var pair in authentication.Environment)launch.Environment[pair.Key]=pair.Value;using var process=Process.Start(launch)!;var output=process.StandardOutput.ReadToEndAsync();var errors=process.StandardError.ReadToEndAsync();if(!process.WaitForExit(20000)){process.Kill(true);throw new IOException("Password account preflight timed out");}Check(process.ExitCode==0&&output.GetAwaiter().GetResult().Contains("MYTERM_WINDOWS_PASSWORD_ACCOUNT_OK"),"Windows built-in sshd authenticates the disposable password account; exit="+process.ExitCode+" "+(process.ExitCode==0?"":errors.GetAwaiter().GetResult()));
                    }
                    MainWindow.CheckAuthenticationWorkspace(fallback,rotation,account,Check);
                }finally{foreach(var daemon in owned){daemon.Dispose();}foreach(var port in authPortsForCleanup){var wait=Stopwatch.StartNew();while(Listening(port)&&wait.ElapsedMilliseconds<5000)Thread.Sleep(100);Check(!Listening(port),"owned SYSTEM SSH fixture stopped");}}
            }
            if(Environment.GetCommandLineArgs().Contains("--ssh-authentication-test")){AuthenticationChecks();Check(true,"focused SSH authentication regression complete");return 0;}
            int linuxArg=Array.IndexOf(Environment.GetCommandLineArgs(),"--linux-tmux-profile");
            if(linuxArg>=0){
                var spec=System.Text.Json.JsonSerializer.Deserialize<LinuxNodeChecks.ProvisionSpec>(File.ReadAllText(Environment.GetCommandLineArgs()[linuxArg+1]))??throw new IOException("Missing authorized Linux fixture specification");
                string fixtureRoot=Path.GetDirectoryName(spec.PublicKeyFile)!;File.AppendAllText(known,"\n"+File.ReadAllText(Path.Combine(fixtureRoot,"known_hosts")));
                var linux=spec.Profile with{Authentication=AuthenticationMode.Key,KeyFile=Path.Combine(fixtureRoot,"id_ed25519"),ConfigFile=clientConfig,JumpHost="",DetailedJumps=[],Forwards=[]};
                TmuxDesktopCheck.RunSsh(linux,Check,"linux-direct");TmuxDesktopCheck.RunSsh(linux with{JumpHost="gate-a,gate-b,gate-c"},Check,"linux-three-hop");Check(true,"authorized Linux tmux direct and Windows three-hop full-row acceptance complete");
                if(Environment.GetCommandLineArgs().Contains("--linux-tmux-only"))return 0;
            }
            var owner=new Window();
            CodexWorkflowChecks.Run(owner,alias with{JumpHost="gate-a,gate-b,gate-c"},directory,Check).GetAwaiter().GetResult();
            if(Environment.GetCommandLineArgs().Contains("--ssh-transfer-test")){SshTransferChecks.Run(alias,owner,directory,Check).GetAwaiter().GetResult();Check(true,"focused native transfer protocol regression complete");return 0;}
            if(Environment.GetCommandLineArgs().Contains("--sftp-delete-test")){using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(40));using var sftp=SftpClient.Connect(alias,owner,timeout.Token).GetAwaiter().GetResult();var remote=sftp.RealPath(directory.Replace('\\','/'),timeout.Token).GetAwaiter().GetResult();SftpDeleteChecks.Run(sftp,directory,remote,Check,timeout.Token).GetAwaiter().GetResult();Check(true,"focused recursive deletion protocol regression complete");return 0;}
            void Echo(ServerProfile p,string name){EchoAuthenticated(p,name);}
            Echo(direct,"real key direct connection");
            Echo(alias,"real SSH config alias connection");
            Echo(alias with{JumpHost="gate-a"},"real single ProxyJump");
            Echo(alias with{JumpHost="gate-a,gate-b"},"real two-level ProxyJump");
            Echo(alias with{JumpHost="gate-a,gate-b,gate-c"},"real three-level ProxyJump");
            Echo(alias,"real reconnect after completed session");
            SshClientChecks.Transfer(alias,directory,Check,"direct").GetAwaiter().GetResult();
            SshClientChecks.Transfer(alias with{JumpHost="gate-a,gate-b,gate-c"},directory,Check,"three-hop").GetAwaiter().GetResult();
            Echo(alias with{Host="inherited-target"},"real inherited ProxyJump with space-containing configuration path");
            var identity=SshIdentity.Resolve(alias).GetAwaiter().GetResult();
            void EchoAuthenticated(ServerProfile profile,string name){using var authentication=SshAuthentication.Create(profile,owner).GetAwaiter().GetResult();var start=new ProcessStartInfo(SshTools.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(var arg in authentication.OptionsFor(false).Concat(["--",profile.Host.Trim('[',']'),"echo MYTERM_ROUTE_OK"]))start.ArgumentList.Add(arg);foreach(var pair in authentication.Environment)start.Environment[pair.Key]=pair.Value;using var process=Process.Start(start)!;var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();if(!process.WaitForExit(20000)){process.Kill(true);process.WaitForExit(3000);Task.WhenAll(stdout,stderr).Wait(2000);throw new Exception(name+" timed out: "+(stderr.IsCompletedSuccessfully?stderr.Result:"stderr still pending")+" output="+(stdout.IsCompletedSuccessfully?stdout.Result:"pending"));}Task.WhenAll(stdout,stderr).GetAwaiter().GetResult();if(process.ExitCode!=0)throw new Exception(name+": "+stderr.Result);Check(stdout.Result.Contains("MYTERM_ROUTE_OK"),name);}
            foreach(bool socks in new[]{false,true}){
                using var proxy=new LoopbackProxyFixture(socks,ports);var proxied=alias with{Proxy=socks?SshNetworkProxy.Socks5:SshNetworkProxy.Http,ProxyHost="127.0.0.1",ProxyPort=proxy.Port};EchoAuthenticated(proxied,"real SSH over "+(socks?"SOCKS5":"HTTP")+" proxy");Check(proxy.Destinations.Contains(ports[2]),"proxy reaches target SSH endpoint");
                EchoAuthenticated(proxied with{JumpHost="gate-a,gate-b"},"real proxied two-hop SSH route");Check(proxy.Destinations.Contains(ports[0]),"SSH proxy applies to first ProxyJump host");
                EchoAuthenticated(proxied with{Host="inherited-target"},"real proxy combined with inherited jump route");
            }
            EchoAuthenticated(alias with{DetailedJumps=new([JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-a"}),JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-b"})])},"real detailed jump route preserves hop identities/configured keys");
            void TerminalEcho(ServerProfile profile,string name){
                using var authentication=SshAuthentication.Create(profile,owner).GetAwaiter().GetResult();
                var arguments=authentication.Arguments(false).Concat(["echo MYTERM_TERMINAL_ROUTE_OK"]).ToArray();
                using var terminal=new ConPtySession();using var exited=new ManualResetEventSlim();var output=new StringBuilder();terminal.Output+=bytes=>{lock(output)output.Append(Encoding.UTF8.GetString(bytes));};terminal.Exited+=_=>exited.Set();
                terminal.Start(SshTools.Executable,arguments,directory,authentication.Environment,transferFilter:true);
                if(!exited.Wait(20000))throw new Exception(name+" timed out: "+output);
                lock(output){if(!output.ToString().Contains("MYTERM_TERMINAL_ROUTE_OK"))throw new Exception(name+": "+output);}
                Check(authentication.IsAuthenticated,name);
            }
            TerminalEcho(alias with{JumpHost="gate-a",DebugLogging=true},"trzsz terminal with authenticated single jump");
            TerminalEcho(alias with{JumpHost="gate-a,gate-b"},"trzsz terminal with authenticated two-level jump");
            TerminalEcho(alias with{JumpHost="gate-a,gate-b,gate-c"},"trzsz terminal with authenticated three-level jump");
            TerminalEcho(alias with{DetailedJumps=new([JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-a"})]),DebugLogging=true},"trzsz terminal with detailed single jump");
            TerminalEcho(alias with{DetailedJumps=new([JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-a"}),JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-b"})])},"trzsz terminal with detailed two-level jump");
            TerminalEcho(alias with{DetailedJumps=new([JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-a"}),JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-b"}),JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-c"})])},"trzsz terminal with detailed three-level jump");
            foreach(bool socks in new[]{false,true}){using var proxy=new LoopbackProxyFixture(socks,ports);TerminalEcho(alias with{JumpHost="gate-a,gate-b,gate-c",Proxy=socks?SshNetworkProxy.Socks5:SshNetworkProxy.Http,ProxyHost="127.0.0.1",ProxyPort=proxy.Port},"trzsz three-level terminal over "+(socks?"SOCKS5":"HTTP"));Check(proxy.Destinations.Contains(ports[0]),"terminal proxy reaches the first hop");}
            int ActiveFixtureConnections()=>System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections().Count(connection=>ports.Contains(connection.RemoteEndPoint.Port)&&connection.State==System.Net.NetworkInformation.TcpState.Established);
            int baseline=ActiveFixtureConnections();
            using(var authentication=SshAuthentication.Create(alias with{JumpHost="gate-a,gate-b,gate-c"},owner).GetAwaiter().GetResult()){
                using var terminal=new ConPtySession();terminal.Start(SshTools.Executable,authentication.Arguments(false),directory,authentication.Environment,transferFilter:true);
                var wait=Stopwatch.StartNew();while(!authentication.IsAuthenticated&&terminal.IsRunning&&wait.Elapsed<TimeSpan.FromSeconds(15))Thread.Sleep(50);
                Check(authentication.IsAuthenticated&&terminal.IsRunning,"three-level terminal authenticates before cancellation");terminal.Dispose();
                wait.Restart();while(ActiveFixtureConnections()>baseline&&wait.Elapsed<TimeSpan.FromSeconds(8))Thread.Sleep(80);
                Check(ActiveFixtureConnections()<=baseline,"cancelling terminal closes all fixture jump TCP connections");
            }
            TerminalEcho(alias with{JumpHost="gate-a,gate-b,gate-c"},"three-level terminal reconnects after cancellation");
            var connected=SshConnectionProbe.Run(alias,owner,CancellationToken.None).GetAwaiter().GetResult();Check(connected.Success&&connected.Authenticated,"connection test authenticates without executing a remote command");
            var forwarded=SshConnectionProbe.Run(alias with{Host="gate-a"},owner,CancellationToken.None,"127.0.0.1",ports[2]).GetAwaiter().GetResult();Check(forwarded.Success&&forwarded.Forwarded,"jump test verifies authenticated forwarding and target SSH banner");
            using(var authentication=new SshAuthentication(alias,identity,owner)){
                var start=new ProcessStartInfo(SshTools.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
                foreach(var arg in authentication.Options.Concat(alias.SshOptions(false)).Concat(["--",alias.Host,"echo AUTH_CHANNEL_OK"]))start.ArgumentList.Add(arg);
                foreach(var pair in authentication.Environment)start.Environment[pair.Key]=pair.Value;
                using var process=Process.Start(start)!;var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
                if(!process.WaitForExit(15000)){process.Kill(true);throw new Exception("SSH local authentication hook timed out");}
                Task.WhenAll(stdout,stderr).GetAwaiter().GetResult();Check(process.ExitCode==0&&stdout.Result.Contains("AUTH_CHANNEL_OK"),"real SSH with private authentication environment");
                Check(authentication.IsAuthenticated,"real SSH LocalCommand confirms login through authenticated named pipe");
            }
            using(var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25)))
            using(var sftp=SftpClient.Connect(alias,owner,timeout.Token).GetAwaiter().GetResult()){
                var ct=timeout.Token;var remote=sftp.RealPath(directory.Replace('\\','/'),ct).GetAwaiter().GetResult();
                var folder=SftpClient.Join(remote,"SFTP 中文目录");sftp.Mkdir(folder,ct).GetAwaiter().GetResult();
                Check(sftp.List(remote,ct).GetAwaiter().GetResult().Any(entry=>entry.Name=="SFTP 中文目录"&&entry.IsDirectory),"real SFTP mkdir and Unicode directory listing");
                var source=Path.Combine(directory,"upload-source.bin");var downloaded=Path.Combine(directory,"download-result.bin");var payload=System.Security.Cryptography.RandomNumberGenerator.GetBytes(120123);File.WriteAllBytes(source,payload);var destination=SftpClient.Join(folder,"测试 file 😀.bin");
                var progress=new Progress<(ulong,ulong)>();sftp.Upload(source,destination,progress,ct).GetAwaiter().GetResult();var info=sftp.Stat(destination,ct).GetAwaiter().GetResult();Check(info?.Size==(ulong)payload.Length,"real SFTP upload closes and atomically commits file");
                sftp.Download(destination,downloaded,(ulong)payload.Length,progress,ct).GetAwaiter().GetResult();Check(File.ReadAllBytes(downloaded).SequenceEqual(payload),"real SFTP binary upload/download hash round-trip");
                var changed=payload.Concat(Encoding.UTF8.GetBytes("replace 中文")).ToArray();File.WriteAllBytes(source,changed);sftp.Upload(source,destination,progress,ct).GetAwaiter().GetResult();sftp.Download(destination,downloaded,(ulong)changed.Length,progress,ct).GetAwaiter().GetResult();Check(File.ReadAllBytes(downloaded).SequenceEqual(changed),"real SFTP atomic overwrite preserves complete replacement");
                var renamed=SftpClient.Join(folder,"renamed.bin");sftp.Rename(destination,renamed,ct).GetAwaiter().GetResult();Check(sftp.Stat(renamed,ct).GetAwaiter().GetResult()!=null,"real SFTP rename");sftp.Delete(renamed,false,ct).GetAwaiter().GetResult();sftp.Delete(folder,true,ct).GetAwaiter().GetResult();Check(sftp.Stat(folder,ct).GetAwaiter().GetResult()==null,"real SFTP remove file and empty directory");
                SftpDeleteChecks.Run(sftp,directory,remote,Check,ct).GetAwaiter().GetResult();
            }
            SshTransferChecks.Run(alias,owner,directory,Check).GetAwaiter().GetResult();
            McpExecution(alias,owner,Check).GetAwaiter().GetResult();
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
            if(Environment.UserInteractive&&Process.GetCurrentProcess().SessionId>0){
                SshTerminalDesktopCheck.Run(alias with{JumpHost="gate-a,gate-b"},Check,"two-level alias");
                var desktopRoute=alias with{DetailedJumps=new([JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-a"}),JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-b"}),JumpServer.From(alias with{Id=Guid.NewGuid(),Host="gate-c"})])};
                SshTerminalDesktopCheck.Run(desktopRoute,Check,"three-level library");
                SshTerminalDesktopCheck.Run(desktopRoute,Check,"three-level reconnect");
                TrzszDesktopCheck.Run(alias,directory,Check,"direct");
                TrzszDesktopCheck.Run(desktopRoute,directory,Check,"three-hop");
                MainWindow.CheckSshKeyboard(alias,directory,Check,"direct");
                MainWindow.CheckSshKeyboard(desktopRoute,directory,Check,"three-hop");
                CheckExitedSshRoutes();
                MainWindow.CheckSftpWorkspace(desktopRoute,directory,Check);
                MainWindow.CheckCodexGrantWorkspace(desktopRoute,Check);
                MainWindow.CheckCodex2Workspace(desktopRoute,directory,Check);
            }else report.AppendLine("SKIP rendered SSH terminal requires an interactive user session");
            AuthenticationChecks();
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
    private static async Task McpExecution(ServerProfile profile,Window owner,Action<bool,string> check)
    {
        var target=new CodexSshTarget(Guid.NewGuid(),"test",profile.Endpoint);int approvals=0;bool pauseApproval=false;var approvalReady=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var approvalGate=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);using var association=new CodexSshAssociation(owner,profile,target,()=>Task.FromResult(""),()=>true,"",false,true,async(command,reason)=>{approvals++;if(pauseApproval){approvalReady.TrySetResult();return await approvalGate.Task;}return command=="echo MYTERM_MCP_EXEC_OK";});
        async Task<CodexSshAssociation.McpBridgeReply> Call(string name,object arguments){using var timeout=new CancellationTokenSource(20000);using var pipe=new System.IO.Pipes.NamedPipeClientStream(".",association.PipeName,System.IO.Pipes.PipeDirection.InOut,System.IO.Pipes.PipeOptions.Asynchronous);await pipe.ConnectAsync(3000,timeout.Token);await AuthWire.Write(pipe,new CodexSshAssociation.McpBridgeRequest(association.Token,name,System.Text.Json.JsonSerializer.SerializeToElement(arguments)),timeout.Token);return await AuthWire.Read<CodexSshAssociation.McpBridgeReply>(pipe,timeout.Token);}
        var rejected=await Call("execute_command",new{session_id=target.Id,command="echo REJECTED_TEST",reason="test"});check(System.Text.Json.JsonSerializer.Serialize(rejected.Value).Contains("rejected")&&approvals==1,"MCP execution respects explicit command rejection");
        var started=await Call("execute_command",new{session_id=target.Id,command="echo MYTERM_MCP_EXEC_OK",reason="test approved fixture command"});if(started.Error!=null)throw new Exception(started.Error);var value=(System.Text.Json.JsonElement)started.Value!;var job=value.GetProperty("job_id").GetString();var clock=Stopwatch.StartNew();bool completed=false;
        while(clock.Elapsed<TimeSpan.FromSeconds(15)){var result=await Call("command_status",new{session_id=target.Id,job_id=job,offset=0});if(result.Error!=null)throw new Exception(result.Error);var status=(System.Text.Json.JsonElement)result.Value!;if(status.GetProperty("state").GetString() is not ("running" or "queued")){check(status.GetProperty("state").GetString()=="completed"&&status.GetProperty("output").GetString()!.Contains("MYTERM_MCP_EXEC_OK")&&status.GetProperty("all_output_delivered").GetBoolean()&&approvals==2,"MCP approved SSH command delivers complete output through private capability channel");completed=true;break;}await Task.Delay(80);}
        if(!completed)throw new Exception("MCP execution fixture timed out");
        association.UpdateExecutionPreferences(new(){Commands=1,Minutes=2});check(association.ExecutionState.Used==1&&association.ExecutionState.Remaining==0,"lowering live execution quota preserves consumed commands");
        var denied=await Call("execute_command",new{session_id=target.Id,command="echo MYTERM_MCP_EXEC_OK",reason="exhausted quota fixture"});check(denied.Error!=null&&approvals==2,"live lowered quota rejects execution before approval");
        association.UpdateExecutionPreferences(new(){Commands=3,Minutes=30});check(association.ExecutionState.Used==1&&association.ExecutionState.Remaining==2,"raising live quota immediately adds remaining budget without resetting consumption");
        var second=await Call("execute_command",new{session_id=target.Id,command="echo MYTERM_MCP_EXEC_OK",reason="updated quota fixture"});check(second.Error==null&&approvals==3&&association.ExecutionState.Used==2,"live increased quota accepts an independently approved SSH command");
        var secondJob=System.Text.Json.JsonSerializer.SerializeToElement(second.Value).GetProperty("job_id").GetString();clock.Restart();completed=false;
        while(clock.Elapsed<TimeSpan.FromSeconds(15)){var result=await Call("command_status",new{session_id=target.Id,job_id=secondJob,offset=0});var status=System.Text.Json.JsonSerializer.SerializeToElement(result.Value);if(status.GetProperty("state").GetString() is not ("running" or "queued")){check(status.GetProperty("state").GetString()=="completed"&&status.GetProperty("output").GetString()!.Contains("MYTERM_MCP_EXEC_OK"),"updated quota command returns real SSH output");completed=true;break;}await Task.Delay(80);}
        if(!completed)throw new Exception("Updated-quota SSH execution timed out");
        pauseApproval=true;var pending=Call("execute_command",new{session_id=target.Id,command="echo MYTERM_MCP_EXEC_OK",reason="approval race fixture"});await approvalReady.Task.WaitAsync(TimeSpan.FromSeconds(5));association.UpdateExecutionPreferences(new(){Commands=2});approvalGate.TrySetResult(true);var changed=await pending;check(changed.Error!=null&&association.ExecutionState.Used==2,"quota changes during pending approval are rechecked before SSH execution");
        association.Renew(new(){Commands=5});check(association.ExecutionState.Used==0&&association.ExecutionState.Remaining==5,"explicit renewal separately resets consumed commands");
    }
}
