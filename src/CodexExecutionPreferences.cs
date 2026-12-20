using System.Text.Json;
using System.Text.Json.Serialization;
namespace MyTerm.Windows;

[JsonConverter(typeof(CodexExecutionPreferencesConverter))]
public sealed record CodexExecutionPreferences
{
    public bool AlwaysAllow{get;init;}
    public int Minutes{get;init;}=60;
    public int Commands{get;init;}=300;
    public int CommandBytes{get;init;}=16384;
    public int TimeoutSeconds{get;init;}=600;
    public int? SoftTimeoutSeconds{get;init;}
    public int TransferTimeoutSeconds{get;init;}=60;
    [JsonIgnore] public int ReminderSeconds=>SoftTimeoutSeconds??(TimeoutSeconds>60?60:Math.Max(1,TimeoutSeconds/2));
    public int OutputMiB{get;init;}=4;
    public void Validate(){if(Minutes is <1 or >1440||Commands is <1 or >10000||CommandBytes is <256 or >32768||TimeoutSeconds is <1 or >3600||OutputMiB is <1 or >8)throw new ArgumentException("Codex 执行限制无效：时长 1–1440 分钟，额度 1–10000，命令 256–32768 字节，超时 1–3600 秒，输出 1–8 MiB。");if(TransferTimeoutSeconds is <1 or >3600||ReminderSeconds<1||!(ReminderSeconds<TimeoutSeconds||TimeoutSeconds==1&&ReminderSeconds==1))throw new ArgumentException("软提醒须早于硬超时；硬超时为 1 秒时两项均为 1。文件传输超时须为 1–3600 秒。");}
}

internal sealed class CodexExecutionPreferencesConverter : JsonConverter<CodexExecutionPreferences>
{
    public override CodexExecutionPreferences Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options){
        using var doc=JsonDocument.ParseValue(ref reader);var root=doc.RootElement;
        bool Find(string name,out JsonElement value){if(root.TryGetProperty(name,out value))return true;if(options.PropertyNameCaseInsensitive)foreach(var property in root.EnumerateObject())if(property.Name.Equals(name,StringComparison.OrdinalIgnoreCase)){value=property.Value;return true;}return false;}
        int Number(string name,int fallback)=>Find(name,out var value)?value.GetInt32():fallback;
        // Missing fields inside an existing settings object inherit the old
        // defaults. Brand-new configurations use the record's factory values.
        int hard=Number("TimeoutSeconds",60);
        return new(){AlwaysAllow=Find("AlwaysAllow",out var allow)&&allow.GetBoolean(),Minutes=Number("Minutes",60),Commands=Number("Commands",300),CommandBytes=Number("CommandBytes",4096),TimeoutSeconds=hard,OutputMiB=Number("OutputMiB",1),SoftTimeoutSeconds=Find("SoftTimeoutSeconds",out var soft)&&soft.ValueKind!=JsonValueKind.Null?soft.GetInt32():null,TransferTimeoutSeconds=Number("TransferTimeoutSeconds",hard)};
    }
    public override void Write(Utf8JsonWriter writer,CodexExecutionPreferences value,JsonSerializerOptions options){writer.WriteStartObject();writer.WriteBoolean("AlwaysAllow",value.AlwaysAllow);writer.WriteNumber("Minutes",value.Minutes);writer.WriteNumber("Commands",value.Commands);writer.WriteNumber("CommandBytes",value.CommandBytes);writer.WriteNumber("TimeoutSeconds",value.TimeoutSeconds);writer.WriteNumber("OutputMiB",value.OutputMiB);if(value.SoftTimeoutSeconds is int soft)writer.WriteNumber("SoftTimeoutSeconds",soft);else writer.WriteNull("SoftTimeoutSeconds");writer.WriteNumber("TransferTimeoutSeconds",value.TransferTimeoutSeconds);writer.WriteEndObject();}
}
