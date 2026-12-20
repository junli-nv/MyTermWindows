using System.IO;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
namespace MyTerm.Windows;

internal sealed record StoredSshCredential(string Account,Guid ProfileId,string Label,string Endpoint,string Encrypted,DateTimeOffset Updated);

// App-owned storage, separate from exported SSH profiles. Windows protects the
// encryption key through DPAPI CurrentUser; account identity is authenticated data.
internal sealed class SshCredentialStore
{
    public static SshCredentialStore Default {get;}=new(Path.Combine(ProfileStore.DirectoryPath,"Credentials"));
    private readonly string directory;
    private static readonly object gate=new();
    public SshCredentialStore(string directory)=>this.directory=Path.GetFullPath(directory);
    public static string Scope(ServerProfile profile,string host,string user,int port,string jump)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{profile.Id,Host=host,User=user,Port=port,Jump=jump,Config=profile.ConfigFile,Route=profile.DetailedJumps.Select(hop=>new{hop.Id,hop.Host,hop.User,hop.Port,hop.ConfigFile})}))).ToLowerInvariant();
    private string FilePath(string account)=>Path.Combine(directory,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account))).ToLowerInvariant()+".json");
    private void Prepare()
    {
        Directory.CreateDirectory(directory);
        if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new IOException("密码目录不能是符号链接或目录联接。");
        var sid=WindowsIdentity.GetCurrent().User!;var security=new DirectorySecurity();security.SetOwner(sid);security.SetAccessRuleProtection(true,false);
        foreach(var identity in new[]{sid,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null)})security.AddAccessRule(new FileSystemAccessRule(identity,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        new DirectoryInfo(directory).SetAccessControl(security);
    }
    private StoredSshCredential? Read(string account)
    {
        var path=FilePath(account);if(!File.Exists(path))return null;
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||new FileInfo(path).Length>65536)throw new InvalidDataException("密码记录无效，原文件已保留。");
        var value=JsonSerializer.Deserialize<StoredSshCredential>(File.ReadAllText(path))??throw new InvalidDataException("密码记录为空。");
        if(value.Account!=account)throw new InvalidDataException("密码记录身份不匹配。");return value;
    }
    public string? Get(string account)
    {
        lock(gate){var entry=Read(account);if(entry==null)return null;try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(entry.Encrypted),Encoding.UTF8.GetBytes(account),DataProtectionScope.CurrentUser));}catch(Exception ex) when(ex is CryptographicException or FormatException){throw new InvalidDataException("无法解密此 SSH 密码，请在密码管理中重新保存。",ex);}}
    }
    public void Save(string account,Guid profileId,string label,string endpoint,string password)
    {
        if(string.IsNullOrEmpty(password)||password.Length>4096||password.Contains('\0')||password.Contains('\r')||password.Contains('\n'))throw new ArgumentException("密码不能为空、超过 4096 字符或包含换行。");
        lock(gate){
            Prepare();var target=FilePath(account);if(File.Exists(target)&&(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("密码记录不能是符号链接。");
            var encrypted=Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(password),Encoding.UTF8.GetBytes(account),DataProtectionScope.CurrentUser));
            var value=new StoredSshCredential(account,profileId,label,endpoint,encrypted,DateTimeOffset.UtcNow);var temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllBytes(temp,JsonSerializer.SerializeToUtf8Bytes(value));AtomicFileCommit.Replace(temp,target);}finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
    public IReadOnlyList<StoredSshCredential> List()
    {
        lock(gate){
            if(!Directory.Exists(directory))return [];
            if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new IOException("密码目录不能是符号链接。");
            var result=new List<StoredSshCredential>();
            foreach(var path in Directory.EnumerateFiles(directory,"*.json").Take(10000)){
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||new FileInfo(path).Length>65536)throw new InvalidDataException("密码记录无效。");
                var entry=JsonSerializer.Deserialize<StoredSshCredential>(File.ReadAllText(path))??throw new InvalidDataException("密码记录为空。");
                if(!FilePath(entry.Account).Equals(path,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("密码记录身份不匹配。");result.Add(entry);
            }return result.OrderBy(entry=>entry.Label).ToArray();
        }
    }
    public void Delete(string account){lock(gate){var path=FilePath(account);if(File.Exists(path)){if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("密码记录不能是符号链接。");File.Delete(path);}}}
    public void DeleteProfile(Guid profileId){foreach(var entry in List().Where(entry=>entry.ProfileId==profileId))Delete(entry.Account);}
}
