namespace MyTerm.Windows;

public sealed record CodexExecutionPreferences
{
    public bool AlwaysAllow{get;init;}
    public int Minutes{get;init;}=60;
    public int Commands{get;init;}=300;
    public int CommandBytes{get;init;}=4096;
    public int TimeoutSeconds{get;init;}=60;
    public int OutputMiB{get;init;}=1;
    public void Validate(){if(Minutes is <1 or >1440||Commands is <1 or >10000||CommandBytes is <256 or >32768||TimeoutSeconds is <1 or >3600||OutputMiB is <1 or >8)throw new ArgumentException("Codex 执行限制无效：时长 1–1440 分钟，额度 1–10000，命令 256–32768 字节，超时 1–3600 秒，输出 1–8 MiB。");}
}
