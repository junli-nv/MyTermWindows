using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
namespace MyTerm.Windows;

internal static class SshKeyPermissionChecks
{
    public static void Run(Action<bool,string> check)
    {
        var directory=Path.Combine(Path.GetTempPath(),"MyTermKeyPermissions-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
        try{
            var path=Path.Combine(directory,"private key with spaces");var keygen=Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh-keygen.exe");
            var generated=SshTools.Run(keygen,["-q","-t","ed25519","-N","","-f",path]).GetAwaiter().GetResult();if(generated.Code!=0)throw new IOException(generated.Error);
            var original=File.ReadAllBytes(path);var sid=WindowsIdentity.GetCurrent().User!;var permissive=new FileSecurity();permissive.SetOwner(sid);permissive.SetAccessRuleProtection(true,false);permissive.AddAccessRule(new(sid,FileSystemRights.FullControl,AccessControlType.Allow));permissive.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.WorldSid,null),FileSystemRights.FullControl,AccessControlType.Allow));new FileInfo(path).SetAccessControl(permissive);
            var before=new FileInfo(path).GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.Access|AccessControlSections.Owner|AccessControlSections.Group);
            check(!SshKeyPermissions.Inspect(path).Recommended,"key permission inspection detects permissive ACL");
            var rejected=SshTools.Run(keygen,["-y","-P","","-f",path]).GetAwaiter().GetResult();check(rejected.Code!=0&&rejected.Error.Contains("UNPROTECTED PRIVATE KEY"),"native OpenSSH rejects the reproduced permissive-key baseline");
            var backup=SshKeyPermissions.Repair(path,Path.Combine(directory,"backups"));check(SshKeyPermissions.Inspect(path).Recommended,"key repair sets current ownership and protected user-only access");check(File.ReadAllBytes(path).SequenceEqual(original),"key permission repair preserves private-key bytes");
            using var saved=JsonDocument.Parse(File.ReadAllText(backup));check(saved.RootElement.GetProperty("sddl").GetString()==before&&!File.ReadAllText(backup).Contains("BEGIN OPENSSH PRIVATE KEY"),"permission backup preserves original ACL without private-key contents");
            var accepted=SshTools.Run(keygen,["-y","-P","","-f",path]).GetAwaiter().GetResult();check(accepted.Code==0&&accepted.Output.StartsWith("ssh-ed25519 "),"same native OpenSSH key load succeeds after repair");
            var ordinary=Path.Combine(directory,"ordinary.txt");File.WriteAllText(ordinary,"unrelated text");var ordinaryAcl=new FileInfo(ordinary).GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.Access|AccessControlSections.Owner|AccessControlSections.Group);bool refused=false;try{SshKeyPermissions.Repair(ordinary,Path.Combine(directory,"backups"));}catch(IOException){refused=true;}check(refused&&new FileInfo(ordinary).GetAccessControl().GetSecurityDescriptorSddlForm(AccessControlSections.Access|AccessControlSections.Owner|AccessControlSections.Group)==ordinaryAcl,"permission tool rejects non-key files without changing their ACL");
        }finally{Directory.Delete(directory,true);}
    }
}
