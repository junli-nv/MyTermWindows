using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Windows;

namespace MyTerm.Windows;

internal static class CodexMetadataChecks
{
    internal static async Task Run(Action<bool,string> check)
    {
        var owner=new Window();SettingsStore.Initialize(true);var original=SettingsStore.Current;string? previous=Environment.GetEnvironmentVariable(CodexProtocolFixture.Variable);string root=Path.Combine(AppContext.BaseDirectory,"codex-metadata-fixture-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            CodexConversations.Save([]);Environment.SetEnvironmentVariable(CodexProtocolFixture.Variable,root);string host=InputFixture.ConsoleHost();SettingsStore.Save(original with{CodexExecutable=host,CodexConversationRoot=Path.Combine(root,"conversations")});
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(35));
            check(!await CodexServices.LoggedIn(timeout.Token),"synthetic CLI reports missing login without accessing a real account");File.WriteAllText(Path.Combine(root,"logged-in"),"synthetic");check(await CodexServices.LoggedIn(timeout.Token),"synthetic login status uses Codex CLI protocol");
            using(var client=await CodexThreadClient.Open(timeout.Token)){
                string directory=Path.Combine(CodexConversations.Root,"one");Directory.CreateDirectory(directory);string id=await client.Create(directory,"Synthetic conversation",timeout.Token);var record=new CodexConversation(id,"Synthetic conversation",directory,DateTimeOffset.MinValue,[]);CodexConversations.Upsert(record);
                check(await client.Read(record,timeout.Token)==record.Title,"thread/start and thread/read preserve conversation cwd without model turns");await client.Rename(id,"Renamed 中文",timeout.Token);check(await client.Read(record,timeout.Token)=="Renamed 中文","thread/name/set updates native Codex metadata");
                bool missing=false;string absent=Guid.NewGuid().ToString();try{await client.Read(record with{Id=absent},timeout.Token);}catch(CodexThreadException ex){missing=ex.Missing(absent);}check(missing,"only explicit thread/read rollout-not-found is classified as missing");
                bool mismatch=false;try{await client.Read(record with{Directory=root},timeout.Token);}catch(IOException){mismatch=true;}check(mismatch,"conversation cwd mismatch cannot silently resume another directory");
                Guid first=Guid.NewGuid(),second=Guid.NewGuid();record=record with{Servers=[first,second],LastOpened=DateTimeOffset.UtcNow};CodexConversations.Upsert(record);check(CodexConversations.Load().Single().Servers.SequenceEqual(new[]{first,second}),"conversation SSH identities persist across reconnects and target changes");
                SettingsStore.Save(SettingsStore.Current with{CodexConversationRoot=Path.Combine(root,"future")});check(CodexConversations.Load().Single().Directory==directory,"changing future conversation storage never moves an existing cwd");CodexConversations.Save([]);check(Directory.Exists(directory),"removing an index record preserves conversation work files");
            }
            string registration=await CodexServices.Registration(true,timeout.Token);check(registration.Contains(Path.Combine(AppContext.BaseDirectory,"MyTerm.Windows.exe")),"external MCP registration is read back against this exact executable using a synthetic CLI");
            var health=await CodexServices.CheckInterface(timeout.Token);check(health.Success&&health.Stage=="complete","real bundled MCP helper initializes and discovers command and transfer tools");
            var methods=File.ReadAllLines(Path.Combine(root,"methods.txt"));check(methods.All(m=>m is "initialize" or "thread/start" or "thread/read" or "thread/name/set"),"conversation management never requests a model turn");
            using var association=new CodexSshAssociation(owner,new(){Host="fixture.invalid"},new(Guid.NewGuid(),"Synthetic external","fixture.invalid"),()=>Task.FromResult("SYNTHETIC_EXTERNAL_OUTPUT"),()=>true,"",false,false);
            using var bridge=new CodexExternalBridge(()=>Task.FromResult(new[]{association}));var descriptor=CodexExternalBridge.Discover();
            async Task<CodexSshAssociation.McpBridgeReply> Call(string name,object arguments){using var pipe=new NamedPipeClientStream(".",descriptor.Pipe,PipeDirection.InOut,PipeOptions.Asynchronous);await pipe.ConnectAsync(3000,timeout.Token);await AuthWire.Write(pipe,new CodexSshAssociation.McpBridgeRequest(descriptor.Token,name,JsonSerializer.SerializeToElement(arguments)),timeout.Token);return await AuthWire.Read<CodexSshAssociation.McpBridgeReply>(pipe,timeout.Token);}
            var sessions=await Call("list_sessions",new{});check(sessions.Error==null&&JsonSerializer.Serialize(sessions.Value).Contains(association.Target.Id.ToString()),"external discovery includes explicitly associated read-only SSH targets");check((await Call("read_output",new{session_id=association.Target.Id})).Error==null,"external MCP routes authorized read requests through a same-user private pipe");check((await Call("execute_command",new{session_id=association.Target.Id,command="echo NO",reason="synthetic"})).Error!=null,"external clients cannot borrow an internal execution grant");
        }finally{Environment.SetEnvironmentVariable(CodexProtocolFixture.Variable,previous);SettingsStore.Save(original);if(Path.GetFullPath(root).StartsWith(Path.GetFullPath(AppContext.BaseDirectory),StringComparison.OrdinalIgnoreCase))Directory.Delete(root,true);}
    }
}
