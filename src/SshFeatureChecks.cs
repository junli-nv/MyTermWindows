using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Windows;
namespace MyTerm.Windows;

internal static class SshFeatureChecks
{
    public static void Run(Action<bool,string> check)
    {
        var directory=Path.Combine(Path.GetTempPath(),"MyTermCredentialChecks-"+Guid.NewGuid().ToString("N"));var store=new SshCredentialStore(directory);var profile=new ServerProfile{Name="测试服务器",Host="host.example",User="alice",Port=2222};var identity=new SshIdentity(profile.Host,profile.User,profile.Port,"");var account=identity.Scope(profile)+":password";var secret="测试 SSH 密码 🔑 "+Guid.NewGuid();
        try{
            store.Save(account,profile.Id,profile.DisplayName,profile.Endpoint,secret);check(store.Get(account)==secret,"app-owned SSH password storage round-trips Unicode");
            var files=Directory.GetFiles(directory,"*.json");check(files.All(path=>!File.ReadAllText(path).Contains(secret)),"SSH password never appears in plaintext credential files");
            check(identity.Scope(profile with{Name="重命名",Group="other",Authentication=AuthenticationMode.Password})==identity.Scope(profile),"presentation/authentication edits preserve SSH credential identity");
            check(identity.Scope(profile)!=new SshIdentity(identity.Host,identity.User,22,"").Scope(profile)&&identity.Scope(profile)!=identity.Scope(profile with{Id=Guid.NewGuid()}),"SSH password identity isolates ports and profile IDs");
            check(store.Get("different-account")==null,"unrelated account cannot retrieve saved SSH password");
            var other="other-account";store.Save(other,Guid.NewGuid(),"other","other",secret+"other");var first=store.List().Single(value=>value.Account==account);var second=store.List().Single(value=>value.Account==other);var firstPath=files.Single();var original=File.ReadAllBytes(firstPath);File.WriteAllBytes(firstPath,JsonSerializer.SerializeToUtf8Bytes(first with{Encrypted=second.Encrypted}));bool rejected=false;try{store.Get(account);}catch(InvalidDataException){rejected=true;}check(rejected,"DPAPI account binding rejects swapped credential ciphertext");File.WriteAllBytes(firstPath,original);
            var owner=new Window();using(var authentication=new SshAuthentication(profile,identity,owner,store)){
                var result=Helper(authentication.Environment,profile.User+"@"+profile.Host+"'s password:");check(result.Code==0&&result.Output==secret+"\n","native askpass helper returns saved password over private named pipe");
                var invalid=new Dictionary<string,string>(authentication.Environment){["MYTERM_ASKPASS_TOKEN"]="invalid"};var denied=Helper(invalid,"prompt");check(denied.Code!=0&&denied.Output.Length==0,"askpass helper rejects invalid capability token without leaking password");
                var authenticated=Helper(authentication.Environment,"--authenticated");check(authenticated.Code==0&&authentication.IsAuthenticated,"authenticated local helper confirms successful SSH login");
            }
            foreach(var prompt in new[]{"alice@host's password:","(alice@host) Password:"})check(SshAuthentication.IsPassword(prompt),"recognize ordinary OpenSSH password prompt");
            foreach(var prompt in new[]{"Password:","Verification code:","Enter passphrase for key '/key':","banner\nalice@host's password:","New password:"})check(!SshAuthentication.IsPassword(prompt),"OTP/passphrase/ambiguous prompts are not reusable passwords");
            store.DeleteProfile(profile.Id);check(store.Get(account)==null&&store.Get(other)!=null,"delete connection password preserves unrelated credentials");
            var wire=new SftpWire();wire.UInt(0x12345678);wire.ULong(0x123456789abcdef0);wire.Text("中文 😀 file");var parsed=new SftpWire(wire.ToArray());check(parsed.ReadUInt()==0x12345678&&parsed.ReadULong()==0x123456789abcdef0&&parsed.ReadText()=="中文 😀 file","SFTP wire preserves network byte order, 64-bit offsets and Unicode");
            foreach(var name in new[]{"..","../outside","a/b","a\\b","bad\0name"}){bool invalid=false;try{SftpClient.Join("/safe",name);}catch(ArgumentException){invalid=true;}check(invalid,"SFTP joining rejects traversal and control path names");}
            check(CodexSshAssociation.Utf8Head("中😀tail",6)=="中"&&CodexSshAssociation.Utf8Head("中😀tail",7)=="中😀","MCP byte limits preserve complete Unicode characters");
            var plain=new PlainTerminalText();var clean=plain.Decode(Encoding.UTF8.GetBytes("\x1b[31m中文\x1b[0m\r\nhello \x1b]0;secret title\a"))+plain.Decode(Encoding.UTF8.GetBytes("world\n"));check(clean=="中文\nhello world\n","history logs strip CSI/OSC controls and preserve Unicode text");
            var logDirectory=Path.Combine(directory,"history");using(var log=new SessionHistory(new(){Compressed=true,FileMiB=1,TotalMiB=2},message=>throw new Exception(message),logDirectory)){log.Append(Encoding.UTF8.GetBytes("\x1b[31mHISTORY_中文_OK\x1b[0m\r\n"));log.Dispose();log.Completion.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();}
            using(var raw=File.OpenRead(Directory.GetFiles(logDirectory,"*.gz").Single()))using(var zip=new System.IO.Compression.GZipStream(raw,System.IO.Compression.CompressionMode.Decompress))using(var reader=new StreamReader(zip,Encoding.UTF8))check(reader.ReadToEnd()=="HISTORY_中文_OK\n","background gzip history writer drains accepted output on close");
            foreach(var kind in Enum.GetValues<ForwardKind>()){var forward=new PortForward{Kind=kind};check(forward.Arguments()[0]==(kind==ForwardKind.Local?"-L":kind==ForwardKind.Remote?"-R":"-D"),"native SSH forwarding option: "+kind);}
            var jumpProfile=profile with{DetailedJumps=new([JumpServer.From(profile with{Id=Guid.NewGuid(),Host="hop.example"})])};var temporaryProfiles=Path.Combine(directory,"route.json");ProfileStore.Save([jumpProfile],temporaryProfiles);check(ProfileStore.Load(temporaryProfiles).Single()==jumpProfile,"detailed jump definitions preserve structural profile equality across export");
            check(L10n.Translate("Codex 接入",true)=="Codex integration"&&L10n.Translate("Password manager",false)=="密码管理","interface resources support English and Chinese");
            check(L10n.Translate("配置读取失败，原文件保留：fixture.json",true).Contains("fixture.json")&&!L10n.Translate("配置读取失败，原文件保留：fixture.json",true).Contains("配置"),"localized dynamic diagnostics preserve path content");
            Mcp(owner,profile,check).GetAwaiter().GetResult();
        }finally{if(Directory.Exists(directory))Directory.Delete(directory,true);}
    }
    private static (int Code,string Output) Helper(IReadOnlyDictionary<string,string> environment,string argument)
    {
        var start=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"MyTerm.Askpass.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=new UTF8Encoding(false)};start.ArgumentList.Add(argument);foreach(var pair in environment)start.Environment[pair.Key]=pair.Value;
        using var process=Process.Start(start)!;var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();if(!process.WaitForExit(8000)){process.Kill(true);throw new Exception("Askpass helper timed out");}Task.WhenAll(output,error).GetAwaiter().GetResult();return(process.ExitCode,output.Result);
    }
    private static async Task Mcp(Window owner,ServerProfile profile,Action<bool,string> check)
    {
        var target=new CodexSshTarget(Guid.NewGuid(),"shared SSH",profile.Endpoint);const string old="EARLIER_PRIVATE_HISTORY\n";using var association=new CodexSshAssociation(owner,profile,target,()=>Task.FromResult(old+"NEW_OUTPUT\n"),()=>true,old,false,false);
        async Task<CodexSshAssociation.McpBridgeReply> Call(string name,object arguments){using var deadline=new CancellationTokenSource(5000);using var pipe=new NamedPipeClientStream(".",association.PipeName,PipeDirection.InOut,PipeOptions.Asynchronous);await pipe.ConnectAsync(3000,deadline.Token);await AuthWire.Write(pipe,new CodexSshAssociation.McpBridgeRequest(association.Token,name,JsonSerializer.SerializeToElement(arguments)),deadline.Token);return await AuthWire.Read<CodexSshAssociation.McpBridgeReply>(pipe,deadline.Token);}
        var configuration=association.Arguments(Path.GetTempPath()).Single(value=>value.StartsWith("mcp_servers.myterm=",StringComparison.Ordinal));
        check(configuration.Contains("env_vars=[\"MYTERM_CODEX_PIPE\",\"MYTERM_CODEX_TOKEN\"]")&&!configuration.Contains(association.Token)&&!configuration.Contains(association.PipeName),"Codex explicitly forwards MCP capability variables without embedding secret values in arguments");
        var listed=await Call("list_sessions",new{});check(listed.Error==null&&JsonSerializer.Serialize(listed.Value).Contains(target.Id.ToString()),"MCP lists only its explicit SSH binding");
        var output=await Call("read_output",new{session_id=target.Id});var text=JsonSerializer.Serialize(output.Value);check(output.Error==null&&text.Contains("NEW_OUTPUT")&&!text.Contains("EARLIER_PRIVATE_HISTORY"),"MCP initial cursor skips earlier SSH history by default");
        check((await Call("capture_history",new{session_id=target.Id})).Error==null,"MCP explicit history request remains available after startup skipped history");
        check((await Call("read_output",new{session_id=Guid.NewGuid()})).Error!=null,"MCP rejects other SSH session IDs");
        check((await Call("execute_command",new{session_id=target.Id,command="echo should-not-run",reason="test"})).Error!=null,"read-only MCP binding cannot execute SSH commands");
        association.Dispose();check(association.Revoked,"revocation closes MCP association capability");
        var info=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"MyTerm.Windows.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};info.ArgumentList.Add("--myterm-mcp");using var process=Process.Start(info)!;var lines=process.StandardOutput.ReadToEndAsync();var errors=process.StandardError.ReadToEndAsync();
        await process.StandardInput.WriteLineAsync("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\"}}");await process.StandardInput.WriteLineAsync("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}");process.StandardInput.Close();using var timeout=new CancellationTokenSource(5000);try{await process.WaitForExitAsync(timeout.Token);}catch{process.Kill(true);throw;}await errors;var replies=(await lines).Split('\n',StringSplitOptions.RemoveEmptyEntries);check(process.ExitCode==0&&replies.Length==2&&replies[0].Contains("2025-06-18")&&replies[1].Contains("execute_command")&&!replies[1].Contains("password"),"real stdio MCP helper initializes and discovers tools without credential API");
    }
}
