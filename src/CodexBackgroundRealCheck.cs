using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
namespace MyTerm.Windows;

internal static class CodexBackgroundRealCheck
{
    internal static int Run(){var report=new StringBuilder();void Check(bool condition,string text){if(!condition)throw new IOException(text);report.AppendLine("PASS "+text);}try{Execute(Check).GetAwaiter().GetResult();report.AppendLine("PASS real CLI background metadata and renewal complete; no model turn requested");File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"codex-background-real-result.txt"),report.ToString());return 0;}catch(Exception ex){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"codex-background-real-result.txt"),report+"FAIL "+ex.GetType().Name+": "+ex.Message);return 1;}}
    private static async Task Execute(Action<bool,string> check){
        var owner=new Window();SettingsStore.Initialize(true);var original=SettingsStore.Current;string? previousHome=Environment.GetEnvironmentVariable("CODEX_HOME");string root=Path.Combine(AppContext.BaseDirectory,"codex-real-metadata-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(70));
        try{Environment.SetEnvironmentVariable("CODEX_HOME",Path.Combine(root,"home"));Directory.CreateDirectory(Path.Combine(root,"home"));string executable=CodexIntegration.ResolveExecutable("");SettingsStore.Save(original with{CodexExecutable=executable,CodexProxyMode=CodexProxyMode.Inherited});string id;using(var threads=await CodexThreadClient.Open(deadline.Token)){id=await threads.Create(root,"Synthetic metadata only",deadline.Token);}var record=new CodexConversation(id,"Synthetic metadata only",root,DateTimeOffset.UtcNow,[]);
            using var association=new CodexSshAssociation(owner,new(){Host="fixture.invalid"},new(Guid.NewGuid(),"Synthetic metadata target","fixture.invalid"),()=>Task.FromResult(""),()=>true,"",false,true);
            using var environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,root);environment.Variables["MYTERM_CODEX_PIPE"]=association.PipeName;environment.Variables["MYTERM_CODEX_TOKEN"]=association.Token;
            using var server=new CodexBackgroundServer();await server.Start(executable,environment.Variables,association.Arguments(root),record,deadline.Token);association.AttachBackground(server);check(server.Connected&&server.ThreadId==id,"real installed Codex CLI initializes authenticated loopback and resumes exact synthetic thread/cwd");
            async Task<JsonElement> Sessions(){var response=await server.Rpc("mcpServer/tool/call",new{threadId=id,server="myterm",tool="list_sessions",arguments=new{}},deadline.Token);if(response.TryGetProperty("isError",out var error)&&error.GetBoolean())throw new IOException("Real App Server rejected the synthetic MyTerm binding");return response;}
            string initial=(await Sessions()).GetRawText();check(initial.Contains(association.Target.Id.ToString())&&initial.Contains("commands_remaining"),"real App Server calls the actual MyTerm MCP helper under this association");association.Renew(new(){Commands=77,Minutes=10});string renewed=(await Sessions()).GetRawText();check(renewed.Contains(association.Target.Id.ToString())&&renewed.Contains("77"),"real App Server retains the bound helper and observes renewed execution limits");
        }finally{Environment.SetEnvironmentVariable("CODEX_HOME",previousHome);SettingsStore.Save(original);if(Path.GetFullPath(root).StartsWith(Path.GetFullPath(AppContext.BaseDirectory)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(root))Directory.Delete(root,true);}
    }
}
