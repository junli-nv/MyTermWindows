namespace MyTerm.Windows;

public sealed record CodexAgent
{
    public string Id{get;init;}="general";
    public string Name{get;init;}="通用助手";
    public string Note{get;init;}="";
    public bool ReadOnly{get;init;}
    public bool AskOnFailure{get;init;}
    public bool AskOnTimeout{get;init;}
    public int Reporting{get;init;}=1;
    [System.Text.Json.Serialization.JsonIgnore] public string Guidance=>"[Current MyTerm Agent preferences] "+(Reporting switch{0=>"Describe the exact command, purpose and target before execution. ",2=>"Summarize milestones, blockers and results only. ",_=>"Briefly describe the goal; avoid repeating long scripts. "})+(AskOnFailure?"Ask before continuing after a command failure. ":"Continue independent work after individual failures when allowed. ")+(AskOnTimeout?"Ask before continuing after a timeout. ":"Verify remote state before retrying timed-out work. ")+(ReadOnly?"Read only; do not execute or transfer. ":"Use ask_user for decisions when supported; an answer never approves SSH commands. ")+"Preferences never expand authorization or override explicit user restrictions.\n"+Note;
    public override string ToString()=>L10n.T(Name);
}

public sealed record CodexAgentSettings
{
    public CodexAgent[] Profiles{get;init;}=[new(),new(){Id="ops",Name="自主运维",Note="Isolate failed nodes, keep large logs on the host, verify fixes and summarize outstanding issues."},new(){Id="dev",Name="软件开发",Note="Inspect code, implement the requested change, build, test and report remaining gaps."},new(){Id="read",Name="只读分析",ReadOnly=true}];
    public string Preferred{get;init;}="ops";
    public Dictionary<Guid,string> Bindings{get;init;}=[];
    public bool Background{get;init;}=true;
    public bool Badge{get;init;}=true;
    public bool Equals(CodexAgentSettings? other)=>other!=null&&Preferred==other.Preferred&&Background==other.Background&&Badge==other.Badge&&Profiles.SequenceEqual(other.Profiles)&&Bindings.Count==other.Bindings.Count&&Bindings.All(pair=>other.Bindings.TryGetValue(pair.Key,out var value)&&value==pair.Value);
    public override int GetHashCode(){var hash=new HashCode();hash.Add(Preferred);hash.Add(Background);hash.Add(Badge);foreach(var profile in Profiles)hash.Add(profile);foreach(var binding in Bindings.OrderBy(p=>p.Key)){hash.Add(binding.Key);hash.Add(binding.Value);}return hash.ToHashCode();}
    public CodexAgent Selected(Guid? profile,string? once=null)=>Profiles.FirstOrDefault(p=>p.Id==(once??(profile.HasValue?Bindings.GetValueOrDefault(profile.Value):null)??Preferred))??Profiles.FirstOrDefault(p=>p.Id==Preferred)??Profiles[0];
    public void Validate(){if(Profiles is null||Profiles.Length is <1 or >16||Profiles.Any(p=>p is null||string.IsNullOrWhiteSpace(p.Id)||p.Id.Length>64||p.Id.Any(char.IsControl)||string.IsNullOrWhiteSpace(p.Name)||p.Name.Length>100||p.Name.Any(char.IsControl)||p.Note is null||p.Note.Length>8192||p.Note.Contains('\0')||p.Reporting is <0 or >2)||Profiles.Select(p=>p.Id).Distinct().Count()!=Profiles.Length||!Profiles.Any(p=>p.Id==Preferred)||Bindings is null||Bindings.Count>256||Bindings.Values.Any(v=>!Profiles.Any(p=>p.Id==v)))throw new ArgumentException("Agent 模板设置无效。");}
}
internal sealed record CodexAgentSelection(CodexAgent Agent,bool Background=true);
