using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace MyTerm.Windows;

// Deliberate allowlist: no terminal text, key values, names, paths, hosts or configuration.
internal enum DiagnosticEvent { Started,Stopped,Marker,Input,Output,Focus,Blur,Resize,Scroll,SessionStarted,SessionExited,SessionClosed,McpRequest,McpReply,McpError }
internal sealed record TerminalDiagnosticState(bool Ready,bool Running,bool Stopped,bool Visible,bool Focused,int Columns,int Rows,double Width,double Height,double ScrollPosition,double ScrollMaximum);
internal sealed record DiagnosticEntry(DateTimeOffset Time,DiagnosticEvent Event,Guid? Terminal,int? ByteCount,TerminalDiagnosticState? State);
internal sealed record DiagnosticSnapshot(bool Recording,DateTimeOffset? Started,DateTimeOffset? Expires,int Dropped,DiagnosticEntry[] Entries);
internal sealed class DiagnosticLog(int capacity=5000,Func<DateTimeOffset>? clock=null)
{
    internal static readonly DiagnosticLog Current=new();
    private readonly object gate=new();
    private readonly Queue<DiagnosticEntry> entries=new();
    private readonly Func<DateTimeOffset> now=clock??(()=>DateTimeOffset.UtcNow);
    private bool enabled;
    private DateTimeOffset? started,expires;
    private int dropped;
    internal void Start(){lock(gate){entries.Clear();dropped=0;started=now();expires=started.Value.AddMinutes(15);enabled=true;Record(DiagnosticEvent.Started);}}
    internal void Stop(){lock(gate){Record(DiagnosticEvent.Stopped);enabled=false;}}
    internal void Clear(){lock(gate){entries.Clear();enabled=false;started=expires=null;dropped=0;}}
    internal bool Recording{get{lock(gate)return enabled&&now()<expires;}}
    internal void Record(DiagnosticEvent kind,Guid? terminal=null,int? bytes=null,TerminalDiagnosticState? state=null){
        lock(gate){if(!enabled)return;var time=now();if(time>=expires){enabled=false;return;}
            if(entries.Count>=capacity){entries.Dequeue();dropped++;}entries.Enqueue(new(time,kind,terminal,bytes,state));}
    }
    internal DiagnosticSnapshot Snapshot(){lock(gate)return new(Recording,started,expires,dropped,entries.ToArray());}
}
internal sealed record DiagnosticTerminal(Guid Id,string Kind,TerminalDiagnosticState State);
internal sealed record DiagnosticReport(int Schema,string Version,string Windows,string Runtime,bool NativeExtension,long WorkingSetBytes,int SessionCount,int SftpPanelCount,DiagnosticTerminal[] Terminals,DiagnosticSnapshot Trace)
{
    internal string Json=>JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true,Converters={new JsonStringEnumConverter()}});
    internal void Archive(string path){
        using var stream=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None);using var zip=new ZipArchive(stream,ZipArchiveMode.Create);
        Write("diagnostic.json",Json);
        Write("codex-interface.json",JsonSerializer.Serialize(CodexServices.LastHealth,new JsonSerializerOptions{WriteIndented=true}));
        const string summary="MyTerm Windows {0}\n已记录事件：{1}；已淘汰旧事件：{2}。\n会话数：{3}；SFTP 面板数：{4}。\n不采集终端输入/输出正文、凭据、主机名、路径或配置文件。\n没有事件不等于没有故障，本报告不会自动确定故障原因。\n反馈时请附问题发生时间、预期/实际行为及复现步骤，分享前请检查附件。\n";
        Write("summary.en.txt",Summary(true));Write("summary.zh-CN.txt",Summary(false));
        string Summary(bool english)=>string.Format(L10n.Translate(summary,english),Version,Trace.Entries.Length,Trace.Dropped,SessionCount,SftpPanelCount);
        void Write(string name,string text){using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));writer.Write(text);}
    }
}
