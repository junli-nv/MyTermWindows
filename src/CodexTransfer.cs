using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MyTerm.Windows;

internal sealed class CodexTransfer
{
    public required bool Upload;public required string[] Sources,Exclude;public required string Destination,Conflict;
    public long Total,Done,Current,Resumed,Transferred;public int Completed,Skipped,Failed;public string Phase="awaiting_approval",CurrentFile="";public readonly List<string> Failures=[];public DateTimeOffset Started=DateTimeOffset.UtcNow;
    public string Summary{get{lock(this)return L10n.T(Phase switch{"scanning"=>"正在扫描文件","transferring"=>"正在传输","completed"=>"传输已完成","failed"=>"传输失败",_=>"文件传输待确认"})+$" · {Done+Current}/{Total} B · {CurrentFile}";}}
    public object Status(string id,string state){lock(this)return new{job_id=id,state,operation=Upload?"upload":"download",phase=Phase,current_file=CurrentFile,progress_bytes=Done+Current,total_bytes=Total,processed_bytes=Done,resumed_bytes=Resumed,transferred_bytes=Transferred,average_bytes_per_second=Transferred/Math.Max(.001,(DateTimeOffset.UtcNow-Started).TotalSeconds),completed=Completed,skipped=Skipped,failed=Failed,failures=Failures.ToArray(),failures_truncated=Failed>Failures.Count};}
    public void Failure(string error){lock(this){Failed++;if(Failures.Count<50&&Failures.Sum(f=>f.Length)<4096)Failures.Add(error[..Math.Min(error.Length,512)]);}}
    private sealed record Item(string Source,string Target,bool Directory,ulong Size);
    private static void Local(string path){path=Path.GetFullPath(path);for(string? current=path;current!=null;current=Path.GetDirectoryName(current)){if((File.Exists(current)||System.IO.Directory.Exists(current))&&(File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new IOException("文件传输不允许符号链接或重解析点。");}}
    private static string Remote(string path){if(!path.StartsWith('/')||path.Contains('\\')||path.Any(char.IsControl)||path.Split('/').Any(p=>p is "." or ".."))throw new IOException("远端路径必须是绝对路径，不能包含相对路径段。");return path.TrimEnd('/') is{Length:>0} value?value:"/";}
    private static async Task RemoteParents(SftpClient client,string path,CancellationToken token){string current="";foreach(var part in Remote(path).Split('/',StringSplitOptions.RemoveEmptyEntries).SkipLast(1)){current+="/"+part;var entry=await client.Stat(current,token);if(entry is not{IsDirectory:true,IsLink:false})throw new IOException("远端路径包含链接或无效父目录。");}}
    private bool Excluded(string relative){foreach(var pattern in Exclude){string expression="\\A"+Regex.Escape(pattern).Replace("\\*","[^/]*").Replace("\\?","[^/]")+"\\z";if(pattern.Contains('/')?Regex.IsMatch(relative,expression):relative.Split('/').Any(part=>Regex.IsMatch(part,expression)))return true;}return false;}
    public async Task Run(ServerProfile profile,System.Windows.Window owner,CancellationToken token)
    {
        using var client=await SftpClient.Connect(profile,owner,token);using var stop=token.Register(client.Dispose);
        var manifest=new List<Item>();lock(this){Phase="scanning";Started=DateTimeOffset.UtcNow;}
        string destination=Upload?Remote(Destination):Path.GetFullPath(ServerProfile.ExpandPath(Destination));
        if(Upload){await RemoteParents(client,destination+"/placeholder",token);if(await client.Stat(destination,token) is not{IsDirectory:true,IsLink:false})throw new IOException("上传目标目录必须已存在。");}
        else{Local(destination);if(!System.IO.Directory.Exists(destination))throw new IOException("下载目标目录必须已存在。");}
        async Task Scan(string source,string target,string relative,int depth){
            token.ThrowIfCancellationRequested();if(depth>128||manifest.Count>=100000)throw new IOException("传输目录超过 128 层或 100,000 个项目。");if(Excluded(relative))return;
            bool directory;ulong size;
            if(Upload){Local(source);var attr=File.GetAttributes(source);directory=attr.HasFlag(FileAttributes.Directory);size=directory?0:(ulong)new FileInfo(source).Length;var existing=await client.Stat(target,token);if(existing?.IsLink==true||existing!=null&&existing.IsDirectory!=directory)throw new IOException("目标类型冲突或包含链接。");}
            else{await RemoteParents(client,source,token);var entry=await client.Stat(source,token)??throw new IOException("下载源不存在。");if(entry.IsLink||entry.Permissions is not uint mode||(mode&0xf000) is not (0x4000 or 0x8000))throw new IOException("不支持符号链接或特殊文件。");directory=entry.IsDirectory;size=entry.Size??0;Local(target);if(File.Exists(target)&&directory||System.IO.Directory.Exists(target)&&!directory)throw new IOException("目标类型冲突。");}
            manifest.Add(new(source,target,directory,size));lock(this)Total+=checked((long)size);
            if(!directory)return;
            if(Upload){foreach(var child in System.IO.Directory.EnumerateFileSystemEntries(source)){string name=Path.GetFileName(child);await Scan(child,SftpClient.Join(target,name),relative+"/"+name,depth+1);}}
            else foreach(var child in await client.List(source,token)){string name=child.Name;if(name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.EndsWith('.')||name.EndsWith(' ')||Regex.IsMatch(name,@"\A(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\.|\z)",RegexOptions.IgnoreCase))throw new IOException("远端文件名不符合 Windows 文件名规则。");await Scan(SftpClient.Join(source,name),Path.Combine(target,name),relative+"/"+name,depth+1);}
        }
        foreach(var source in Sources){var normalized=Upload?Path.GetFullPath(ServerProfile.ExpandPath(source)):Remote(source);string name=Upload?Path.GetFileName(normalized.TrimEnd(Path.DirectorySeparatorChar)):normalized.Split('/').Last();if(string.IsNullOrEmpty(name))throw new IOException("不能传输整个根目录。");await Scan(normalized,Upload?SftpClient.Join(destination,name):Path.Combine(destination,name),name,0);}
        if(manifest.Select(i=>i.Target).Distinct(Upload?StringComparer.Ordinal:StringComparer.OrdinalIgnoreCase).Count()!=manifest.Count)throw new IOException("多个源项目使用相同目标名称，请分开传输。");
        lock(this)Phase="transferring";
        foreach(var item in manifest){token.ThrowIfCancellationRequested();try{
            if(Upload){Local(item.Source);await RemoteParents(client,item.Target,token);var existing=await client.Stat(item.Target,token);if(existing?.IsLink==true)throw new IOException("目标变成链接，传输已停止。");if(item.Directory){if(existing==null)await client.Mkdir(item.Target,token);else if(!existing.IsDirectory)throw new IOException("目标类型冲突。");continue;}
                if(existing!=null&&Conflict!="overwrite"){if(Conflict=="skip"){lock(this){Skipped++;Done+=checked((long)item.Size);}continue;}using var local=File.OpenRead(item.Source);var hash=await SHA256.HashDataAsync(local,token);if(existing.Size==item.Size&&Enumerable.SequenceEqual(hash,await client.Hash(item.Target,token))){lock(this){Skipped++;Done+=checked((long)item.Size);}continue;}throw new IOException("目标文件已存在且内容不同。");}}
            else{await RemoteParents(client,item.Source,token);Local(item.Target);if(item.Directory){System.IO.Directory.CreateDirectory(item.Target);continue;}if(File.Exists(item.Target)&&Conflict!="overwrite"){if(Conflict=="skip"){lock(this){Skipped++;Done+=checked((long)item.Size);}continue;}using var local=File.OpenRead(item.Target);if((ulong)local.Length==item.Size&&Enumerable.SequenceEqual(await SHA256.HashDataAsync(local,token),await client.Hash(item.Source,token))){lock(this){Skipped++;Done+=checked((long)item.Size);}continue;}throw new IOException("目标文件已存在且内容不同。");}}
            lock(this){CurrentFile=item.Source;Current=0;}long previous=0;bool first=true;
            var progress=new InlineProgress<(ulong Done,ulong Total)>(value=>{lock(this){long current=checked((long)value.Done);if(first){Resumed+=current;first=false;}else Transferred+=Math.Max(0,current-previous);previous=current;Current=current;}});
            if(Upload)await client.Upload(item.Source,item.Target,progress,token,Conflict=="overwrite");else await client.Download(item.Source,item.Target,item.Size,progress,token,Conflict=="overwrite");
            lock(this){Done+=checked((long)item.Size);Current=0;Completed++;}
        }catch(OperationCanceledException){throw;}catch(Exception ex){Failure(CodexProxy.SafeDiagnostic(ex.Message));lock(this)Current=0;}}
        token.ThrowIfCancellationRequested();lock(this)Phase=Failed==0?"completed":"failed";
    }
    private sealed class InlineProgress<T>(Action<T> report):IProgress<T>{public void Report(T value)=>report(value);}
}
internal sealed partial class SftpClient
{
    internal async Task<byte[]> Hash(string path,CancellationToken token){var handle=await Handle(3,w=>{w.Text(path);w.UInt(1);w.UInt(0);},token);try{using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);ulong offset=0;while(true){var block=await ReadBlock(handle,offset,32768,token);if(block.Length==0)break;hash.AppendData(block);offset+=(uint)block.Length;}return hash.GetHashAndReset();}finally{if(!token.IsCancellationRequested&&!disposed)await Close(handle,token);}}
}
internal sealed partial class CodexSshAssociation
{
    private object SubmitTransfer(string name,JsonElement args)
    {
        string Text(string key)=>args.TryGetProperty(key,out var p)?p.GetString()??"":"";string[] Paths(string key)=>args.TryGetProperty(key,out var p)&&p.ValueKind==JsonValueKind.Array?p.EnumerateArray().Select(v=>v.GetString()??"").ToArray():[];
        bool upload=name=="upload_items";var sources=Paths(upload?"local_paths":"remote_paths");string destination=Text(upload?"remote_directory":"local_directory"),reason=Text("reason"),conflict=Text("conflict");if(conflict=="")conflict="error";var exclude=Paths("exclude");
        if(sources.Length is <1 or >64||sources.Any(string.IsNullOrWhiteSpace)||destination.Length==0||string.IsNullOrWhiteSpace(reason)||reason.Length>1024||conflict is not ("error" or "skip" or "overwrite")||exclude.Length>64||exclude.Any(p=>p.Length>512||p.Contains("**")||p.Any(char.IsControl))||sources.Sum(s=>s.Length)+destination.Length>16000)throw new IOException("文件传输参数无效或超过大小限制。");
        var requestKey=JsonSerializer.Serialize(new{upload,sources,destination,conflict,exclude});
        lock(jobsGate){if(!UserPaused&&execution&&Connected&&Now<Expires){var duplicate=jobs.Values.LastOrDefault(j=>j.Authorization==authorization&&j.TransferKey==requestKey&&j.State is "running" or "queued" or "awaiting_approval");if(duplicate!=null)return TransferSnapshot(duplicate);}}
        EnsureGrant("file transfer");
        if(UserPaused)throw new IOException("用户已暂停执行，请在 MyTerm 中恢复。");lock(jobsGate){EnsureGrant("file transfer");var previous=jobs.Values.LastOrDefault(j=>j.Authorization==authorization&&j.State!="rejected");if(previous!=null&&previous.State is not ("running" or "queued" or "awaiting_approval")&&!(previous.AllDelivered||previous.RetainedDelivered&&Recoverable(previous)))throw new IOException("请先读完上条操作的输出；输出不完整时须先续期。");PruneJobs();if(jobs.Values.Any(j=>j.Authorization==authorization&&j.State is "running" or "queued" or "awaiting_approval"))throw new IOException("当前接入已有待审批或执行中的操作。");if(jobs.Count>=50)throw new IOException("任务记录已满，请重新授权。");var transfer=new CodexTransfer{Upload=upload,Sources=sources,Destination=destination,Conflict=conflict,Exclude=exclude};var job=new CommandJob{TransferKey=requestKey,CompletionPending=BackgroundConnected,Transfer=transfer,Authorization=authorization,Reason=reason,Command=(upload?"上传":"下载")+"\n"+string.Join('\n',sources)+"\n→ "+destination+"\n"+conflict,Limits=executionPreferences};jobs.Add(job.Id,job);Notify();return TransferSnapshot(job);}
    }
    private object TransferSnapshot(CommandJob job){var result=JsonSerializer.Deserialize<Dictionary<string,object?>>(JsonSerializer.Serialize(job.Transfer!.Status(job.Id,job.State)))!;result["approval_state"]=job.State=="awaiting_approval"?"required":"decided";result["next_action"]=job.CompletionPending&&BackgroundConnected?"await_notification":"query_transfer_status";if(job.CompletionPending&&BackgroundConnected)result["completion_delivery"]="turn/start";return result;}
    private object RecentTransfers(){lock(jobsGate)return new{transfers=jobs.Values.Where(j=>j.Transfer!=null).Reverse().Take(10).Select(TransferSnapshot).ToArray()};}
    private async Task RunTransfer(CommandJob job)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token,job.Cancel.Token);bool entered=false;
        try{await EnterExecution(job,deadline.Token);entered=true;var remaining=Expires-Now;if(UserPaused||!available()||remaining<=TimeSpan.Zero||job.Authorization!=authorization)throw new OperationCanceledException();deadline.CancelAfter(remaining<TimeSpan.FromSeconds(job.Limits.TransferTimeoutSeconds)?remaining:TimeSpan.FromSeconds(job.Limits.TransferTimeoutSeconds));lock(job)job.State="running";Notify();await job.Transfer!.Run(profile,owner,deadline.Token);lock(job){job.State=job.Transfer.Failed==0?"completed":"failed";job.AllDelivered=job.Transfer.Failed==0;if(job.Transfer.Failed>0)job.IncompleteReason="transfer_failed";}}
        catch(OperationCanceledException){lock(job){job.State="cancelled";job.IncompleteReason=job.Cancel.IsCancellationRequested?"cancelled":"timeout";}}
        catch(Exception ex){job.Transfer!.Failure(ex.Message);lock(job){job.State="failed";job.IncompleteReason="transfer_failed";}}
        finally{if(entered)LeaveExecution(job);Notify();ScheduleCompletion(job);}
    }
}
