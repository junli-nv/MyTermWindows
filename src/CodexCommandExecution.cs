using System.Diagnostics;
using System.IO;
using System.Text;

namespace MyTerm.Windows;

internal sealed record CodexCommandView(string Id,string Command,string Reason,string State,bool Incomplete,bool Transfer=false,string Progress="",bool SoftTimeoutReached=false);

internal sealed partial class CodexSshAssociation
{
    public string ApprovalMode=>execution&&Now<Expires&&Volatile.Read(ref executionPreferences).AlwaysAllow?"always_allow":"per_command";
    public IReadOnlyList<CodexCommandView> Commands {get{lock(jobsGate)return jobs.Values.Select(j=>{lock(j)return new CodexCommandView(j.Id,j.Command,j.Reason,j.State,j.IncompleteReason.Length>0,j.Transfer!=null,j.Transfer?.Summary??"",ReminderDue(j));}).ToArray();}}
    private int userPaused;
    public bool UserPaused=>Volatile.Read(ref userPaused)!=0;
    public void ResumeAfterUserStop(){if(Commands.Any(j=>j.State is "running" or "queued" or "awaiting_approval"))throw new InvalidOperationException("请等待当前操作结束后恢复。");Interlocked.Exchange(ref userPaused,0);Notify();}
    public void StopByUser(string id){bool command;lock(jobsGate){if(!jobs.TryGetValue(id,out var job))return;command=job.Transfer==null;if(command)Interlocked.Exchange(ref userPaused,1);}if(command){foreach(var active in Commands.Where(j=>j.State is "running" or "queued" or "awaiting_approval"))Cancel(active.Id,true);}else Cancel(id,true);Notify();}
    private static bool Recoverable(CommandJob job)=>job.IncompleteReason.Length==0&&!job.Truncated||job.IncompleteReason is "timeout" or "output_limit" or "cancelled";
    private static double Elapsed(CommandJob job)=>job.Started==0?0:Stopwatch.GetElapsedTime(job.Started,job.Ended==0?Stopwatch.GetTimestamp():job.Ended).TotalSeconds;
    private static bool ReminderDue(CommandJob job)=>job.Transfer==null&&job.State=="running"&&job.Limits.ReminderSeconds<job.EffectiveTimeout&&Elapsed(job)>=job.Limits.ReminderSeconds;
    public void SetApprovalMode(bool always){if(!ExecutionState.Available||Now>=Expires)throw new InvalidOperationException("请先续期当前执行授权。");Volatile.Write(ref executionPreferences,executionPreferences with{AlwaysAllow=always});if(always){foreach(var j in Commands.Where(j=>j.State=="awaiting_approval"&&!j.Transfer))Approve(j.Id);}Notify();}
    public void Approve(string id){CommandJob job;lock(jobsGate){if(!jobs.TryGetValue(id,out job!))return;}lock(jobsGate)lock(job){if(job.State!="awaiting_approval")return;EnsureGrant(job.Transfer==null?job.Command:"file transfer");if(job.Authorization!=Volatile.Read(ref authorization))throw new IOException("命令所属授权已失效。");job.Limits=Volatile.Read(ref executionPreferences);job.Queued=Stopwatch.GetTimestamp();job.State="queued";Interlocked.Increment(ref commandCount);}_=job.Transfer==null?Run(job):RunTransfer(job);Notify();}
    public void Cancel(string id,bool force=false){CommandJob? job;lock(jobsGate)job=jobs.GetValueOrDefault(id);if(job==null)return;lock(job){if(job.State=="awaiting_approval"){job.State="rejected";job.AllDelivered=true;job.RetainedDelivered=true;}else if(job.State is "queued" or "running"){job.IncompleteReason="cancelled";job.Cancel.Cancel();if(force)Kill(job.Process);}}Notify();if(job.State=="rejected")ScheduleCompletion(job);}
    private void CancelAll(){foreach(var j in Commands.Where(j=>j.State is "queued" or "running" or "awaiting_approval"))Cancel(j.Id,true);}
    private static void Kill(Process? process){try{if(process!=null&&!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}}
    private void EnsureGrant(string command){var limits=Volatile.Read(ref executionPreferences);if(Questions.Any(q=>q.Blocking&&q.Answer==null))throw new IOException("Answer the blocking question first; the answer does not approve execution.");if(UserPaused)throw new IOException("用户已暂停执行，请在 MyTerm 中恢复。");if(!execution||Revoked||!available()||Now>=Expires||Volatile.Read(ref commandCount)>=limits.Commands)throw new IOException("执行授权已关闭、到期或额度已用尽。请在当前 Codex 标签续期。");if(string.IsNullOrWhiteSpace(command)||Encoding.UTF8.GetByteCount(command)>limits.CommandBytes||command.Any(c=>char.IsControl(c)&&c is not ('\n' or '\t')))throw new IOException("命令无效或超过长度限制；多行脚本请使用 LF 换行。");}
    private void PruneJobs()
    {
        lock(jobsGate){while(jobs.Count>40||Interlocked.Read(ref outputBytes)>16*1048576){var candidate=jobs.FirstOrDefault(p=>p.Value.State is not ("queued" or "running" or "awaiting_approval")&&(p.Value.AllDelivered||(p.Value.RetainedDelivered||p.Value.OutputDiscarded)&&Recoverable(p.Value)||p.Value.Authorization!=authorization));if(candidate.Key==null)break;Interlocked.Add(ref outputBytes,-candidate.Value.Bytes);candidate.Value.Cancel.Dispose();jobs.Remove(candidate.Key);}}
    }
    private async Task<object> Submit(string command,string reason,int? requestedTimeout=null,string outputMode="direct",bool independent=false)
    {
        command=CodexCommandPolicy.Prepare(command,outputMode,executionPreferences.CommandBytes);
        EnsureGrant(command);if(independent&&!BackgroundConnected)throw new IOException("Independent jobs require an active background channel.");if(requestedTimeout is int cap&&(cap<1||cap>executionPreferences.TimeoutSeconds))throw new IOException("单条超时须为正整数且不超过当前授权上限。");if(string.IsNullOrWhiteSpace(reason)||Encoding.UTF8.GetByteCount(reason)>1024||reason.Contains('\0'))throw new IOException("请提供有效的命令执行原因。");
        lock(jobsGate){
            var current=jobs.Values.Where(j=>j.Authorization==authorization).ToArray();
            var active=current.Where(j=>j.State is "queued" or "running" or "awaiting_approval").ToArray();
            if(active.Length>0&&(!independent||active.Length>=3||active.Any(j=>!j.Independent||j.Transfer!=null||j.State=="awaiting_approval")))throw new IOException("当前接入已有待审批或执行中的命令，请查询原任务。");
            foreach(var previous in current.Where(j=>j.State is not ("rejected" or "running" or "queued" or "awaiting_approval"))){lock(previous){if(!Recoverable(previous))throw new IOException("上条命令输出不完整，请说明缺失原因、调整查询或执行限制，然后在当前标签续期。");if(!previous.OutputDiscarded&&!previous.RetainedDelivered&&!previous.AllDelivered)throw new IOException("请先按 next_offset 读完上条命令的全部输出。");}}
            PruneJobs();
            if(jobs.Count>=50)throw new IOException("命令记录已满，请先读取完成任务的输出。");
        }
        // A supplied approval callback exists only in the isolated regression fixture.
        if(approve!=null){if(!await approve(command,reason))return new{state="rejected",notice="The user rejected this command. Do not retry."};EnsureGrant(command);}
        var job=new CommandJob{OutputMode=outputMode,Independent=independent,CompletionPending=BackgroundConnected,RequestedTimeout=requestedTimeout,Command=command,Reason=reason,Authorization=Volatile.Read(ref authorization),Limits=Volatile.Read(ref executionPreferences)};
        lock(jobsGate){EnsureGrant(command);jobs.Add(job.Id,job);}
        if(approve!=null||ApprovalMode=="always_allow")Approve(job.Id);
        Notify();return Snapshot(job,0);
    }
    private async Task WaitForOutput(System.Text.Json.JsonElement args)
    {
        if(!args.TryGetProperty("job_id",out var id))return;CommandJob? job;lock(jobsGate)job=jobs.GetValueOrDefault(id.GetString()??"");if(job==null)return;
        int offset=args.TryGetProperty("offset",out var value)&&value.TryGetInt32(out int parsed)?parsed:0;
        bool initialReminder;lock(job)initialReminder=ReminderDue(job);
        for(int n=0;n<200;n++){lock(job){if(job.State is not ("queued" or "running")||job.Output.Length!=offset||ReminderDue(job)!=initialReminder)return;}await Task.Delay(100,lifetime.Token);}
    }
    private object Snapshot(CommandJob job,int offset,bool commit=true,bool peek=false)
    {
        lock(jobsGate)lock(job){
            if(!peek&&offset>job.Delivered||offset>job.Output.Length||offset>0&&offset<job.Output.Length&&char.IsLowSurrogate(job.Output[offset]))throw new IOException("不能跳过输出页，请使用上次返回的 next_offset。");
            int savedDelivered=job.Delivered;bool savedRetained=job.RetainedDelivered,savedAll=job.AllDelivered;
            var page=Utf8Head(job.Output.ToString(offset,job.Output.Length-offset),8192);int next=offset+page.Length;job.Delivered=Math.Max(job.Delivered,next);
            bool done=job.State is not ("running" or "queued" or "awaiting_approval");job.RetainedDelivered=done&&job.Delivered>=job.Output.Length;job.AllDelivered=job.RetainedDelivered&&!job.Truncated&&job.IncompleteReason.Length==0;
            var result=new Dictionary<string,object?>{{"job_id",(object?)(job.Id)},{"state",(object?)(job.State)},{"output",(object?)(page)},{"elapsed_seconds",(object?)((int)Elapsed(job))},{"queued_seconds",(object?)(job.Queued==0?0:(int)Stopwatch.GetElapsedTime(job.Queued,job.Started==0?Stopwatch.GetTimestamp():job.Started).TotalSeconds)},{"soft_timeout_reached",(object?)(ReminderDue(job))},{"effective_timeout_seconds",(object?)(job.EffectiveTimeout)},{"all_retained_output_delivered",(object?)(job.RetainedDelivered)},{"output_complete",(object?)(done&&job.State=="completed"&&!job.Truncated&&job.IncompleteReason.Length==0)},{"can_execute_next_command",(object?)(job.RetainedDelivered&&Recoverable(job)&&!UserPaused&&Connected&&execution&&Now<Expires&&commandCount<executionPreferences.Commands&&job.Authorization==authorization&&jobs.Values.LastOrDefault(j=>j.Authorization==authorization)==job&&!jobs.Values.Any(j=>j.Authorization==authorization&&j.State is "running" or "queued" or "awaiting_approval"))},{"user_stopped",(object?)(UserPaused||job.UserStopped)},{"next_offset",(object?)(next)},{"total_characters",(object?)(job.Output.Length)},{"delivered_characters",(object?)(job.Delivered)},{"exit_code",(object?)(job.ExitCode)},{"truncated",(object?)(job.Truncated)},{"incomplete",(object?)(job.IncompleteReason.Length>0)},{"incomplete_reason",(object?)(job.IncompleteReason)},{"all_output_delivered",(object?)(job.AllDelivered)},{"remote_process_state",(object?)(job.IncompleteReason is "cancelled" or "timeout"?"unknown":null)},{"execution_authorization",(object?)(AuthorizationStatus())},{"notice",(object?)("Read needed retained pages in order or explicitly discard finished output; report gaps. Follow can_execute_next_command under the current grant. A user stop requires explicit UI resume. Remote processes may continue after local cancellation; check their state before retrying side effects.")}};
            bool consumed=job.RetainedDelivered||job.OutputDiscarded;
            bool allowed=consumed&&Recoverable(job)&&!UserPaused&&Connected&&execution&&Now<Expires&&commandCount<executionPreferences.Commands&&job.Authorization==authorization&&jobs.Values.Where(j=>j.Authorization==authorization&&j.State is not ("rejected" or "running" or "queued" or "awaiting_approval")).All(j=>(j.AllDelivered||j.RetainedDelivered||j.OutputDiscarded)&&Recoverable(j))&&!jobs.Values.Any(j=>j.Authorization==authorization&&j.State is "running" or "queued" or "awaiting_approval")&&!Questions.Any(q=>q.Blocking&&q.Answer==null);
            result["can_execute_next_command"]=allowed;result["output_discarded"]=job.OutputDiscarded;result["skipped_bytes"]=job.SkippedBytes;result["output_mode"]=job.OutputMode;result["next_action"]=CodexCommandPolicy.NextAction(job.State,consumed,allowed,UserPaused||job.UserStopped,job.Truncated,job.IncompleteReason);
            if(job.CompletionPending&&BackgroundConnected){result["completion_delivery"]="turn/start";if(!done)result["next_action"]=job.State=="awaiting_approval"?"wait_for_approval":"await_notification";}
            if(!commit){job.Delivered=savedDelivered;job.RetainedDelivered=savedRetained;job.AllDelivered=savedAll;}
            return result;
        }
    }
    private async Task Run(CommandJob job)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token,job.Cancel.Token);using var drainStop=new CancellationTokenSource();
        Process? process=null;bool entered=false;
        try{
            await EnterExecution(job,deadline.Token);entered=true;
            var remaining=Expires-Now;if(UserPaused||remaining<=TimeSpan.Zero||job.Authorization!=Volatile.Read(ref authorization)||!available())throw new OperationCanceledException();
            job.Started=Stopwatch.GetTimestamp();job.EffectiveTimeout=Math.Min(remaining.TotalSeconds,Math.Min(job.RequestedTimeout??job.Limits.TimeoutSeconds,job.Limits.TimeoutSeconds));deadline.CancelAfter(TimeSpan.FromSeconds(job.EffectiveTimeout));
            lock(job)job.State="running";Notify();
            using var authentication=await SshAuthentication.Create(profile,owner);deadline.Token.ThrowIfCancellationRequested();
            var info=new ProcessStartInfo(SshTools.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            foreach(var arg in new[]{"-o","ClearAllForwardings=yes"}.Concat(authentication.OptionsFor(false)).Concat(["--",profile.Host.Trim('[',']'),job.Command]))info.ArgumentList.Add(arg);
            foreach(var pair in authentication.Environment)info.Environment[pair.Key]=pair.Value;
            process=Process.Start(info)??throw new IOException("无法启动 SSH 执行通道。");lock(job)job.Process=process;process.StandardInput.Close();
            using var registration=deadline.Token.Register(()=>Kill(process));
            async Task Drain(StreamReader reader){var data=new char[4096];int count;while((count=await reader.ReadAsync(data.AsMemory(),drainStop.Token))>0){lock(job){var chunk=new string(data,0,count);int room=(int)Math.Max(0,Math.Min(job.Limits.OutputMiB*1048576L-job.Bytes,33554432L-Interlocked.Read(ref outputBytes)));if(Encoding.UTF8.GetByteCount(chunk)>room){chunk=Utf8Head(chunk,room);job.Truncated=true;job.IncompleteReason="output_limit";}int stored=Encoding.UTF8.GetByteCount(chunk);job.Output.Append(chunk);job.Bytes+=stored;Interlocked.Add(ref outputBytes,stored);}}}
            var draining=Task.WhenAll(Drain(process.StandardOutput),Drain(process.StandardError));
            try{await process.WaitForExitAsync(deadline.Token);try{await draining.WaitAsync(TimeSpan.FromSeconds(1),deadline.Token);}catch(TimeoutException){lock(job)job.IncompleteReason="output_drain_timeout";drainStop.Cancel();}lock(job){job.ExitCode=process.ExitCode;job.State="completed";}}
            finally{drainStop.Cancel();try{await draining.WaitAsync(TimeSpan.FromSeconds(1));}catch(OperationCanceledException){}catch(TimeoutException){}catch(IOException){lock(job)job.IncompleteReason="output_read_error";}}
            deadline.Token.ThrowIfCancellationRequested();
        }catch(OperationCanceledException){lock(job){job.State=job.Cancel.IsCancellationRequested||Revoked||UserPaused?"cancelled":"timed_out";if(job.IncompleteReason.Length==0)job.IncompleteReason=job.State=="cancelled"?"cancelled":"timeout";}}
        catch(Exception ex){lock(job){job.State="failed";job.IncompleteReason="execution_failed";job.Output.Append('\n').Append(ex.Message);}}
        finally{Kill(process);lock(job){job.Process=null;job.Ended=Stopwatch.GetTimestamp();}process?.Dispose();if(entered)LeaveExecution(job);Notify();ScheduleCompletion(job);}
    }
}
