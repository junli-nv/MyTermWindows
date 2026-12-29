using System.IO;
using System.Text;
using System.Text.Json;
namespace MyTerm.Windows;

internal sealed class CodexQuestion
{
    public string Id{get;}=Guid.NewGuid().ToString("D");
    public required string Text;public string[] Options=[];public bool Blocking;public string? Answer;public bool Sending,Failed;
}

// One FIFO fence per SSH target. Only explicitly independent jobs belonging to
// the same association may overlap; sibling associations never borrow its slots.
internal sealed class CodexJobScheduler
{
    private sealed class Ticket(object owner,bool independent){public readonly object Owner=owner;public readonly bool Independent=independent;public readonly TaskCompletionSource Ready=new(TaskCreationOptions.RunContinuationsAsynchronously);}
    private readonly object gate=new();private readonly List<Ticket> pending=[],active=[];
    private void Pump(){while(pending.Count>0){var next=pending[0];if(active.Count>0&&(!next.Independent||active.Count>=3||active.Any(a=>!a.Independent||!ReferenceEquals(a.Owner,next.Owner))))return;pending.RemoveAt(0);active.Add(next);next.Ready.TrySetResult();}}
    public async Task<IDisposable> Enter(object owner,bool independent,CancellationToken token){var ticket=new Ticket(owner,independent);lock(gate){pending.Add(ticket);Pump();}try{await ticket.Ready.Task.WaitAsync(token);token.ThrowIfCancellationRequested();return new Lease(this,ticket);}catch{Release(ticket);throw;}}
    private void Release(Ticket ticket){lock(gate){pending.Remove(ticket);active.Remove(ticket);Pump();}}
    private sealed class Lease(CodexJobScheduler scheduler,Ticket ticket):IDisposable{private int disposed;public void Dispose(){if(Interlocked.Exchange(ref disposed,1)==0)scheduler.Release(ticket);}}
}

internal sealed partial class CodexSshAssociation
{
    private static readonly Dictionary<Guid,WeakReference<CodexJobScheduler>> schedulers=[];
    private CodexJobScheduler? scheduler;
    private readonly Dictionary<string,IDisposable> jobLeases=[];
    private async Task EnterExecution(CommandJob job,CancellationToken token){lock(queuesGate){if(scheduler==null){if(schedulers.TryGetValue(Target.Id,out var reference)&&reference.TryGetTarget(out var existing))scheduler=existing;else{scheduler=new();schedulers[Target.Id]=new(scheduler);}if(schedulers.Count>64)foreach(var key in schedulers.Where(p=>!p.Value.TryGetTarget(out _)).Select(p=>p.Key).ToArray())schedulers.Remove(key);}}var lease=await scheduler.Enter(this,job.Independent&&BackgroundConnected,token);lock(jobLeases)jobLeases.Add(job.Id,lease);}
    private void LeaveExecution(CommandJob job){IDisposable? lease;lock(jobLeases){jobLeases.Remove(job.Id,out lease);}lease?.Dispose();}
    private readonly List<CodexQuestion> questions=[];
    private readonly SemaphoreSlim completionSerial=new(1,1);
    public IReadOnlyList<CodexQuestion> Questions{get{lock(jobsGate)return questions.ToArray();}}
    public bool BackgroundConnected=>background?.Connected==true;
    internal int PendingBackgroundResults{get{lock(jobsGate)return jobs.Values.Count(j=>j.CompletionPending);}}
    private CodexBackgroundServer? background;
    internal void AttachBackground(CodexBackgroundServer server){if(Revoked)throw new ObjectDisposedException(nameof(CodexSshAssociation));background=server;server.Disconnected+=Notify;Notify();}
    private object AskUser(JsonElement arguments){if(!BackgroundConnected)throw new IOException("后台通道不可用，请在 Codex 终端中提问。");string text=arguments.GetProperty("question").GetString()??"";string[] options=arguments.TryGetProperty("options",out var values)?values.EnumerateArray().Select(v=>v.GetString()??"").ToArray():[];if(string.IsNullOrWhiteSpace(text)||Encoding.UTF8.GetByteCount(text)>8192||options.Length>8||options.Any(v=>v.Length>200||v.Any(char.IsControl)))throw new IOException("问题或选项无效。");lock(jobsGate){if(questions.Count(q=>q.Answer==null)>=16)throw new IOException("请先处理待回答问题。");if(questions.Count>=50)questions.RemoveAt(0);var question=new CodexQuestion{Text=text,Options=options,Blocking=arguments.TryGetProperty("blocking",out var blocking)&&blocking.GetBoolean()};questions.Add(question);Notify();return new{question_id=question.Id,state="awaiting_answer",notice="A reply is a decision only, never SSH execution or file approval."};}}
    public async Task AnswerQuestion(string id,string answer){if(string.IsNullOrWhiteSpace(answer)||Encoding.UTF8.GetByteCount(answer)>8192)throw new IOException("回答不能为空或超过大小限制。");CodexQuestion question;lock(jobsGate){question=questions.Single(q=>q.Id==id);if(question.Answer!=null||question.Sending)throw new IOException("问题已回答或正在发送。");question.Sending=true;}Notify();bool accepted=false;try{accepted=background!=null&&await background.Answer(id,answer,lifetime.Token);}finally{lock(jobsGate){question.Sending=false;question.Failed=!accepted;if(accepted)question.Answer=answer;}Notify();}if(!accepted)throw new IOException("回答未获确认，请检查后台连接；未自动重发。");}
    public void PauseExecution(){Interlocked.Exchange(ref userPaused,1);CancelAll();Notify();}
    private object DiscardOutput(CommandJob job){lock(jobsGate)lock(job){if(!execution||!Connected||Now>=Expires||job.Authorization!=authorization||job.State is "running" or "queued" or "awaiting_approval")throw new IOException("只能跳过当前有效授权下已结束命令的输出。");job.CompletionPending=false;if(!job.OutputDiscarded&&job.Delivered<job.Output.Length){job.OutputDiscarded=true;job.SkippedBytes=Encoding.UTF8.GetByteCount(job.Output.ToString(job.Delivered,job.Output.Length-job.Delivered));}var result=(Dictionary<string,object?>)Snapshot(job,job.Delivered,false);result["output"]="";result["next_offset"]=job.Delivered;result["delivered_characters"]=job.Delivered;result["all_retained_output_delivered"]=job.RetainedDelivered;result["all_output_delivered"]=job.AllDelivered;return result;}}
    internal object InspectCommand(string id,int offset){lock(jobsGate)return Snapshot(jobs.GetValueOrDefault(id)??throw new IOException("命令任务不存在。"),offset,false,true);}
    public void DiscardCommandOutput(string id){lock(jobsGate)DiscardOutput(jobs.GetValueOrDefault(id)??throw new IOException("Unknown command job"));Notify();}
    public void StopJob(string id){lock(jobsGate){if(jobs.TryGetValue(id,out var job)){job.UserStopped=true;job.CompletionPending=false;}}Cancel(id,true);}
    private void ScheduleCompletion(CommandJob job){if(!job.CompletionPending||!BackgroundConnected||Revoked||UserPaused||job.UserStopped||job.Authorization!=authorization)return;_=DeliverCompletion(job);}
    private async Task DeliverCompletion(CommandJob job){try{await completionSerial.WaitAsync(lifetime.Token);}catch(OperationCanceledException){return;}try{await DeliverCompletionCore(job);}finally{completionSerial.Release();}}
    private async Task DeliverCompletionCore(CommandJob job){try{await serial.WaitAsync(lifetime.Token);object result;int next=0;try{if(!job.CompletionPending||Revoked||UserPaused||job.UserStopped||job.Authorization!=authorization)return;result=job.Transfer==null?Snapshot(job,job.Delivered,false):TransferSnapshot(job);if(result is Dictionary<string,object?> dict&&dict.TryGetValue("next_offset",out var offset))next=Convert.ToInt32(offset);}finally{serial.Release();}bool accepted=background!=null&&await background.Deliver(result,lifetime.Token);if(accepted){lock(jobsGate)lock(job){if(job.Authorization==authorization&&!UserPaused){job.Delivered=Math.Max(job.Delivered,next);job.RetainedDelivered=job.Delivered>=job.Output.Length;job.AllDelivered=job.RetainedDelivered&&!job.Truncated&&job.IncompleteReason.Length==0;}}}lock(job)job.CompletionPending=false;Notify();}catch(Exception ex)when(ex is IOException or OperationCanceledException or System.Net.WebSockets.WebSocketException or JsonException){lock(job)job.CompletionPending=false;Notify();}}
}
