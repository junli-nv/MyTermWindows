using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
namespace MyTerm.Windows;

internal static class SshClientChecks
{
    public static async Task Transfer(ServerProfile profile,string directory,Action<bool,string> check,string route)
    {
        var payload=RandomNumberGenerator.GetBytes(131131);
        var source=Path.Combine(directory,"cli-source-"+route+".bin");File.WriteAllBytes(source,payload);
        var remote=Path.Combine(directory,"cli-remote-"+route+".bin").Replace('\\','/');
        var downloaded=Path.Combine(directory,"cli-downloaded-"+route+".bin");
        var batch=Path.Combine(directory,"cli-batch-"+route+".txt");
        static string Q(string value)=>"\""+value.Replace('\\','/')+"\"";
        File.WriteAllText(batch,"put "+Q(source)+" "+Q(remote)+"\nget "+Q(remote)+" "+Q(downloaded)+"\n",new System.Text.UTF8Encoding(false));
        var options=new List<string>{"-S",SshTools.Executable,"-F",profile.ConfigFile};
        if(profile.JumpHost.Length>0)options.AddRange(["-o","ProxyCommand="+SshJumpProxy.Command(profile.JumpHost,profile.ConfigFile)]);
        var sftp=await SshTools.Run(Path.Combine(SshTools.ClientDirectory,"sftp.exe"),options.Concat(["-b",batch,profile.Host]),60);
        check(sftp.Code==0&&File.Exists(downloaded)&&File.ReadAllBytes(downloaded).SequenceEqual(payload),"bundled SFTP CLI real upload/download SHA256 "+route);
        File.Delete(downloaded);
        var scp=await SshTools.Run(Path.Combine(SshTools.ClientDirectory,"scp.exe"),options.Concat([profile.Host+":"+remote,downloaded]),60);
        check(scp.Code==0&&File.Exists(downloaded)&&File.ReadAllBytes(downloaded).SequenceEqual(payload),"bundled SCP CLI real download SHA256 "+route);
    }
    public static void Run(Action<bool,string> check)
    {
        var root=Path.Combine(AppContext.BaseDirectory,"OpenSSH");
        check(SshTools.Executable==Path.Combine(root,"ssh.exe"),"SSH uses bundled absolute path, independent of system client/PATH");
        check(SshTools.KeygenExecutable==Path.Combine(root,"ssh-keygen.exe"),"key tooling uses bundled client");
        using var metadata=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"openssh-client-info.json")));
        foreach(var file in metadata.RootElement.GetProperty("files").EnumerateObject()){
            check(Path.GetFileName(file.Name)==file.Name,"client provenance filename is bounded");
            var hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,file.Name))));
            check(hash.Equals(file.Value.GetString(),StringComparison.OrdinalIgnoreCase),"bundled client SHA256: "+file.Name);
        }
        check(!File.Exists(Path.Combine(root,"sshd.exe"))&&!File.Exists(Path.Combine(root,"ssh-agent.exe")),"portable client excludes server and agent services");
        // The child receives no system OpenSSH or inherited PATH. Do not uninstall/rename OS components.
        foreach(var name in new[]{"ssh.exe","sftp.exe","scp.exe"}){
            var start=new ProcessStartInfo(Path.Combine(root,name)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true};
            start.Environment["PATH"]=Environment.SystemDirectory;
            start.ArgumentList.Add(name=="ssh.exe"?"-V":"-h");
            using var process=Process.Start(start)??throw new IOException("Cannot start bundled client");
            process.StandardInput.Close();var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();
            if(!process.WaitForExit(15000)){process.Kill(true);throw new TimeoutException("Bundled client startup timed out");}
            var output=stdout.GetAwaiter().GetResult()+stderr.GetAwaiter().GetResult();
            check(name=="ssh.exe"?process.ExitCode==0&&output.Contains("OpenSSH_for_Windows_10.4p1"):process.ExitCode!=0&&output.Contains("usage:"),"bundled client starts without system OpenSSH/PATH: "+name);
        }
        check(SshTools.DefaultConfig==Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh","config"),"bundling preserves user SSH configuration location");
        var parentPath=Environment.GetEnvironmentVariable("PATH");
        var text=new System.Text.StringBuilder();using var done=new ManualResetEventSlim();
        using(var terminal=new ConPtySession()){
            terminal.Output+=bytes=>{lock(text)text.Append(System.Text.Encoding.UTF8.GetString(bytes));};terminal.Exited+=_=>done.Set();
            terminal.Start(Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"],environment:new Dictionary<string,string>{{"PATH",Environment.SystemDirectory}});
            terminal.Write("where ssh\rssh -V\rsftp -h\rscp -h\recho MYTERM_CLIENT_PATH_OK\rexit\r");
            check(done.Wait(15000),"local shell with isolated PATH exits");
            lock(text){
                check(text.ToString().Contains(SshTools.Executable,StringComparison.OrdinalIgnoreCase),"real local shell where resolves bundled SSH");
                check(text.ToString().Contains("OpenSSH_for_Windows_10.4p1"),"real local shell runs bundled SSH by name");
                check(text.ToString().Contains("usage: sftp")&&text.ToString().Contains("usage: scp")&&text.ToString().Contains("MYTERM_CLIENT_PATH_OK"),"real local terminal runs bundled SFTP/SCP commands without system client PATH");
            }
        }
        check(Environment.GetEnvironmentVariable("PATH")==parentPath,"bundled terminal commands leave parent PATH unchanged");
    }
}
