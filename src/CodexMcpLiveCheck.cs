using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
namespace MyTerm.Windows;

// Explicit developer probe. The only shared output is this synthetic marker;
// no user terminal, password or private key is exposed to the model.
internal static class CodexMcpLiveCheck
{
    public static int Run()
    {
        var report=Path.Combine(AppContext.BaseDirectory,"codex-mcp-live-result.json");
        try{
            SettingsStore.Initialize();var executable=CodexIntegration.ResolveExecutable();var target=new CodexSshTarget(Guid.NewGuid(),"Synthetic MCP test","fixture.invalid");
            using var association=new CodexSshAssociation(new Window(),new(){Host="fixture.invalid"},target,()=>Task.FromResult("MYTERM_MCP_LIVE_OK\n"),()=>true,"",true,false);
            using var environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,Path.GetTempPath());
            var configuration=association.Arguments(Path.GetTempPath()).Single(argument=>argument.StartsWith("mcp_servers.myterm=",StringComparison.Ordinal));
            var info=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            foreach(var argument in new[]{"--no-daemon","-c","cli_auth_credentials_store=\"file\"","-c",configuration,"-a","never","exec","--json","--skip-git-repo-check","--sandbox","read-only","-C",Path.GetTempPath(),"-"})info.ArgumentList.Add(argument);
            foreach(var pair in environment.Variables)info.Environment[pair.Key]=pair.Value;info.Environment["MYTERM_CODEX_PIPE"]=association.PipeName;info.Environment["MYTERM_CODEX_TOKEN"]=association.Token;
            using var process=Process.Start(info)??throw new IOException("Could not start Codex");var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
            process.StandardInput.Write("Use ONLY the registered myterm MCP tools: list_sessions, capture_history for the listed session_id, then read_history_page until next_cursor is null. Reply with exactly the marker found in that history. Do not use a local shell or any other tools.");process.StandardInput.Close();
            if(!process.WaitForExit(80000)){process.Kill(true);throw new TimeoutException("Codex MCP live probe exceeded 80 seconds");}
            Task.WhenAll(output,error).GetAwaiter().GetResult();bool answer=false,mcp=false;int events=0;var observations=new List<string>();
            foreach(var line in output.Result.Split('\n',StringSplitOptions.RemoveEmptyEntries)){using var document=JsonDocument.Parse(line);var root=document.RootElement;events++;if(root.TryGetProperty("item",out var item)){var type=item.TryGetProperty("type",out var value)?value.GetString():"";if(type=="agent_message"&&item.TryGetProperty("text",out var text)&&text.GetString()?.Trim()=="MYTERM_MCP_LIVE_OK")answer=true;if(type?.Contains("mcp",StringComparison.OrdinalIgnoreCase)==true)mcp=true;if(type=="agent_message"||type?.Contains("mcp",StringComparison.OrdinalIgnoreCase)==true)observations.Add(CodexProxy.SafeDiagnostic(item.GetRawText()));}}
            var result=new{exit_code=process.ExitCode,answer_verified=answer,mcp_tool_event_observed=mcp,json_events=events,stderr_characters=error.Result.Length,observations,shared_data="synthetic test marker only"};File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return process.ExitCode==0&&answer&&mcp?0:1;
        }catch(Exception ex){File.WriteAllText(report,JsonSerializer.Serialize(new{success=false,error=CodexProxy.SafeDiagnostic(ex.Message)}));return 1;}
    }
}
