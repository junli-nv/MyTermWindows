using System.IO;
using System.Text;
using System.Text.Json;

namespace MyTerm.Windows;

// Metadata-only CLI double, available solely through the explicitly generated
// console fixture host. Never reads Codex credentials or starts inference.
internal static class CodexProtocolFixture
{
    internal const string Variable="MYTERM_CODEX_PROTOCOL_FIXTURE";
    internal static bool IsActive=>string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath),"MyTerm.InputFixture",StringComparison.OrdinalIgnoreCase)&&Environment.GetEnvironmentVariable(Variable) is{Length:>0};
    private sealed record Thread(string Id,string Cwd,string Name);
    public static int Run(string[] args)
    {
        string root=Path.GetFullPath(Environment.GetEnvironmentVariable(Variable)!);Directory.CreateDirectory(root);Console.InputEncoding=new UTF8Encoding(false);Console.OutputEncoding=new UTF8Encoding(false);
        string threads=Path.Combine(root,"threads.json");Dictionary<string,Thread> Load()=>File.Exists(threads)?JsonSerializer.Deserialize<Dictionary<string,Thread>>(File.ReadAllText(threads))! :new();void Save(Dictionary<string,Thread> data)=>File.WriteAllText(threads,JsonSerializer.Serialize(data));
        if(args.Contains("login")){if(args.Contains("status"))return File.Exists(Path.Combine(root,"logged-in"))?0:1;Console.WriteLine("SYNTHETIC_CODEX_LOGIN: press Enter");Console.ReadLine();File.WriteAllText(Path.Combine(root,"logged-in"),"synthetic");return 0;}
        if(args.Contains("mcp")){if(args.Contains("add")){File.WriteAllText(Path.Combine(root,"registered"),args[Array.IndexOf(args,"--")+1]);return 0;}if(!File.Exists(Path.Combine(root,"registered")))return 1;Console.WriteLine(JsonSerializer.Serialize(new{transport=new{command=File.ReadAllText(Path.Combine(root,"registered"))}}));return 0;}
        if(args.Contains("resume")){Console.WriteLine("SYNTHETIC_CODEX_RESUMED "+args[Array.IndexOf(args,"resume")+1]);while(Console.ReadLine() is{} line&&line!="exit")Console.WriteLine("SYNTHETIC "+line);return 0;}
        if(args.Contains("app-server")&&args.Contains("--ws-token-file"))return CodexBackgroundFixture.Run(root,args);
        if(!args.Contains("app-server"))return 2;
        string? input;while((input=Console.ReadLine())!=null){using var doc=JsonDocument.Parse(input);var request=doc.RootElement;if(!request.TryGetProperty("id",out var id))continue;string method=request.GetProperty("method").GetString()!;var parameters=request.GetProperty("params");File.AppendAllText(Path.Combine(root,"methods.txt"),method+"\n");try{
            object result;var data=Load();string Text(string key)=>parameters.GetProperty(key).GetString()!;
            if(method=="initialize")result=new{serverInfo="synthetic"};
            else if(method=="thread/start"){var value=new Thread(Guid.NewGuid().ToString(),Text("cwd"),"");data[value.Id]=value;Save(data);result=new{thread=new{id=value.Id,cwd=value.Cwd,name=value.Name}};}
            else if(method=="thread/read"){string key=Text("threadId");if(!data.TryGetValue(key,out var value)){Console.WriteLine(JsonSerializer.Serialize(new{id=id.Clone(),error=new{code=-32600,message="no rollout found for thread id "+key}}));continue;}result=new{thread=new{id=value.Id,cwd=value.Cwd,name=value.Name}};}
            else if(method=="thread/name/set"){string key=Text("threadId");data[key]=data[key] with{Name=Text("name")};Save(data);result=new{};}
            else throw new IOException("Fixture never permits model turns: "+method);
            Console.WriteLine(JsonSerializer.Serialize(new{id=id.Clone(),result}));
        }catch(Exception ex){Console.WriteLine(JsonSerializer.Serialize(new{id=id.Clone(),error=new{code=-32603,message=ex.Message}}));}}
        return 0;
    }
}
