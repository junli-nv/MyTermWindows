using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
namespace MyTerm.Windows;

internal sealed record SshKeyPermissionReport(string Path,string Account,string Owner,bool Recommended,string Details);
internal static class SshKeyPermissions
{
    public static string BackupDirectory=>System.IO.Path.Combine(ProfileStore.DirectoryPath,"KeyPermissionBackups");
    private static string Validate(string path)
    {
        path=System.IO.Path.GetFullPath(ServerProfile.ExpandPath(path));
        if(!File.Exists(path)||(File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)throw new IOException("请选择实际的私钥文件，不支持符号链接。");
        for(var parent=new FileInfo(path).Directory;parent!=null;parent=parent.Parent)if((parent.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("不修复目录联接中的私钥，请选择实际路径。");
        using var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);ValidateHeader(file);return path;
    }
    private static void ValidateHeader(Stream file){var bytes=new byte[(int)Math.Min(512,file.Length)];file.ReadExactly(bytes);var first=Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split('\n')[0].Trim();if(!first.StartsWith("-----BEGIN ",StringComparison.Ordinal)||!first.EndsWith("PRIVATE KEY-----",StringComparison.Ordinal))throw new IOException("请选择 OpenSSH 或 PEM 格式的私钥文件。");}
    public static SshKeyPermissionReport Inspect(string path)
    {
        path=Validate(path);var current=WindowsIdentity.GetCurrent();var sid=current.User!;var acl=new FileInfo(path).GetAccessControl(AccessControlSections.Access|AccessControlSections.Owner|AccessControlSections.Group);
        var owner=(SecurityIdentifier)acl.GetOwner(typeof(SecurityIdentifier))!;var rules=acl.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
        bool recommended=owner==sid&&acl.AreAccessRulesProtected&&rules.Any(rule=>rule.IdentityReference.Equals(sid)&&rule.AccessControlType==AccessControlType.Allow&&(rule.FileSystemRights&FileSystemRights.ReadData)!=0)&&rules.All(rule=>rule.IdentityReference.Equals(sid)&&rule.AccessControlType==AccessControlType.Allow);
        string Name(IdentityReference identity){try{return identity.Translate(typeof(NTAccount)).Value;}catch(IdentityNotMappedException){return identity.Value;}}
        var details=new StringBuilder().AppendLine(L10n.T("文件：")+path).AppendLine(L10n.T("当前账户：")+current.Name).AppendLine(L10n.T("所有者：")+Name(owner)).AppendLine(L10n.T("权限继承：")+L10n.T(acl.AreAccessRulesProtected?"已关闭":"已启用"));
        foreach(var rule in rules)details.AppendLine(Name(rule.IdentityReference)+" · "+rule.AccessControlType+" · "+rule.FileSystemRights+(rule.IsInherited?" · "+L10n.T("继承"):""));
        return new(path,current.Name,Name(owner),recommended,details.ToString());
    }
    private static FileSecurity PrivateAcl(){var acl=new FileSecurity();var sid=WindowsIdentity.GetCurrent().User!;acl.SetOwner(sid);acl.SetAccessRuleProtection(true,false);acl.AddAccessRule(new(sid,FileSystemRights.FullControl,AccessControlType.Allow));return acl;}
    public static string Repair(string path,string? backupDirectory=null)
    {
        path=Validate(path);using var held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);ValidateHeader(held);
        var before=new FileInfo(path).GetAccessControl(AccessControlSections.Access|AccessControlSections.Owner|AccessControlSections.Group);
        var directory=backupDirectory??BackupDirectory;Directory.CreateDirectory(directory);if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new IOException("权限备份目录不能是符号链接。");
        var directoryAcl=new DirectorySecurity();var sid=WindowsIdentity.GetCurrent().User!;directoryAcl.SetOwner(sid);directoryAcl.SetAccessRuleProtection(true,false);directoryAcl.AddAccessRule(new(sid,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));new DirectoryInfo(directory).SetAccessControl(directoryAcl);
        var backup=System.IO.Path.Combine(directory,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N")+".json");
        using(var output=new FileStream(backup,FileMode.CreateNew,FileAccess.Write,FileShare.None))JsonSerializer.Serialize(output,new{version=1,path,created=DateTimeOffset.UtcNow,sddl=before.GetSecurityDescriptorSddlForm(AccessControlSections.Access|AccessControlSections.Owner|AccessControlSections.Group)});
        new FileInfo(path).SetAccessControl(PrivateAcl());if(!Inspect(path).Recommended)throw new IOException("私钥权限复核未通过，请检查文件所有者。");return backup;
    }
    public static void ProtectImportedFile(string path){path=Validate(path);new FileInfo(path).SetAccessControl(PrivateAcl());}
}
