using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
namespace MyTerm.Windows;
public static class SshConfigChecks
{
    public static void Run(Action<bool,string> check)
    {
        var directory=Path.Combine(Path.GetTempPath(),"MyTerm SSH Checks "+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try{
            // OpenSSH rejects inherited access from unrelated local sandbox accounts.
            // Restrict only this disposable fixture, never the user's SSH directory.
            var identity=WindowsIdentity.GetCurrent().User!;
            var security=new DirectorySecurity();security.SetOwner(identity);security.SetAccessRuleProtection(true,false);
            security.AddAccessRule(new FileSystemAccessRule(identity,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
            new DirectoryInfo(directory).SetAccessControl(security);
            var config=Path.Combine(directory,"config");
            var include=Path.Combine(directory,"included.conf");
            static string Quote(string p)=>"\""+p.Replace('\\','/')+"\"";
            File.WriteAllText(include,"Host included-alias\n HostName 127.0.0.2\n User included-user\n Port 2203\nHost=equals-alias\n HostName 127.0.0.3\n");
            File.WriteAllText(config,"Include "+Quote(include)+"\nHost test-alias\n HostName 127.0.0.1\n User config-user\n Port 2202\n ProxyJump gate-a,gate-b\nHost *\n Compression yes\n");
            var alias=new ServerProfile{Host="test-alias",ConfigFile=config};
            var args=alias.SshArguments();
            check(!args.Contains("-l")&&!args.Contains("-p")&&!args.Contains("-i"),"alias preserves unspecified user/port/key");
            var evaluated=SshTools.Evaluate(alias).GetAwaiter().GetResult();
            check(evaluated.Contains("hostname 127.0.0.1")&&evaluated.Contains("user config-user")&&evaluated.Contains("port 2202"),"OpenSSH resolves alias user/host/port");
            check(evaluated.Contains("proxyjump gate-a,gate-b"),"OpenSSH preserves configured multi-hop path");
            var explicitProfile=alias with{User="override-user",Port=2299,JumpHost="other-a,user@other-b:2200"};
            var overridden=SshTools.Evaluate(explicitProfile).GetAwaiter().GetResult();
            check(overridden.Contains("user override-user")&&overridden.Contains("port 2299")&&overridden.Contains("proxyjump other-a,user@other-b:2200"),"explicit overrides have correct precedence");
            var included=SshTools.Evaluate(alias with{Host="included-alias"}).GetAwaiter().GetResult();
            check(included.Contains("hostname 127.0.0.2")&&included.Contains("port 2203"),"OpenSSH Include resolution");
            var catalog=SshTools.Aliases(config);
            check(catalog.Contains("equals-alias"),"alias discovery accepts Host=alias syntax");
            var equalsConfig=Path.Combine(directory,"equals.conf");
            File.WriteAllText(equalsConfig,"Include="+Quote(include)+"\n");
            check(SshTools.Aliases(equalsConfig).Contains("equals-alias"),"alias discovery accepts Include=path syntax");
            check(catalog.Contains("included-alias")&&catalog.Contains("test-alias")&&!catalog.Contains("*"),"alias discovery follows Include and skips patterns");
            var password=alias with{Authentication=AuthenticationMode.Password,KeyFile=Path.Combine(directory,"missing-key")};
            var passwordArgs=password.SshArguments();
            check(!passwordArgs.Contains("-i")&&passwordArgs.Contains("PubkeyAuthentication=no"),"password mode ignores retained key path");
            var keyPath=Path.Combine(directory,"key file");File.WriteAllText(keyPath,"test fixture");
            var key=alias with{Authentication=AuthenticationMode.Key,KeyFile=keyPath};
            check(key.SshArguments().Contains(keyPath)&&key.SshArguments().Contains("PasswordAuthentication=no"),"key-only authentication policy");
            (key with{KeyFile=""}).Validate();check(true,"key mode supports configured identities or agent");
            foreach(var value in new[]{"a,,b","a:0","a:65536","a -oProxyCommand=bad","a;bad","-x",string.Join(",",Enumerable.Repeat("a",11))}){
                bool rejected=false;try{ServerProfile.ValidateJump(value);}catch(ArgumentException){rejected=true;}check(rejected,"reject invalid jump path");
            }
            ServerProfile.ValidateJump("alice@one:22,bob@[::1]:2200,alias");
            check(true,"multi-hop IPv6 and explicit ports");
            var saved=Path.Combine(directory,"profiles.json");
            ProfileStore.Save([explicitProfile with{Authentication=AuthenticationMode.Key,KeyFile=keyPath,Group="生产"}],saved);
            var restored=ProfileStore.Load(saved).Single();
            check(restored.Authentication==AuthenticationMode.Key&&restored.JumpHost==explicitProfile.JumpHost&&restored.Group=="生产","SSH options persist across reload");
        }finally{Directory.Delete(directory,true);}
    }
}
