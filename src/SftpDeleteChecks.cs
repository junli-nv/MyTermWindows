using System.IO;
namespace MyTerm.Windows;
internal static class SftpDeleteChecks
{
    private sealed class Progress(Action<SftpDeleteProgress> action):IProgress<SftpDeleteProgress>{public void Report(SftpDeleteProgress value)=>action(value);}
    internal static async Task Run(SftpClient client,string localRoot,string remote,Action<bool,string> check,CancellationToken token)
    {
        var local=Path.Combine(localRoot,"recursive-delete");Directory.CreateDirectory(Path.Combine(local,"nested","empty"));File.WriteAllText(Path.Combine(local,"nested","内容 😀.txt"),"synthetic deletion");
        var outside=Path.Combine(localRoot,"outside-delete-scope");Directory.CreateDirectory(outside);var sentinel=Path.Combine(outside,"keep.txt");File.WriteAllText(sentinel,"KEEP-SYNTHETIC");
        Directory.CreateSymbolicLink(Path.Combine(local,"outside-link"),outside);
        string target=SftpClient.Join(remote,"recursive-delete");var link=await client.Stat(SftpClient.Join(target,"outside-link"),token);check(link?.IsLink==true,"SFTP LSTAT identifies directory symlink without following it");
        await client.DeleteTrees([target],null,token);check(!Directory.Exists(local)&&File.ReadAllText(sentinel)=="KEEP-SYNTHETIC","recursive SFTP deletion removes nested content and symlink while preserving outside target");
        bool refused=false;try{await client.DeleteTrees(["/"],null,token);}catch(SftpDeleteException e){refused=e.Completed==0;}check(refused&&File.Exists(sentinel),"recursive SFTP deletion rejects root before mutation");
        Directory.CreateDirectory(local);File.WriteAllText(Path.Combine(local,"first.txt"),"one");File.WriteAllText(Path.Combine(local,"second.txt"),"two");
        using var cancelled=new CancellationTokenSource();cancelled.Cancel();bool stopped=false;try{await client.DeleteTrees([target],null,cancelled.Token);}catch(OperationCanceledException){stopped=true;}check(stopped&&Directory.GetFiles(local).Length==2,"pre-cancelled recursive deletion performs no mutation");
        using var partial=new CancellationTokenSource();stopped=false;try{await client.DeleteTrees([target],new Progress(p=>{if(!p.Scanning&&p.Completed==1)partial.Cancel();}),partial.Token);}catch(OperationCanceledException){stopped=true;}check(stopped&&Directory.Exists(local)&&Directory.GetFiles(local).Length==1,"recursive deletion cancellation preserves remaining entries after an acknowledged delete");
        await client.DeleteTrees([target],null,token);check(!Directory.Exists(local),"recursive deletion retry removes remaining snapshot");
    }
}
