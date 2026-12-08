using System.IO;
namespace MyTerm.Windows;
internal sealed record SftpDeleteProgress(bool Scanning,int Completed,int Total);
internal sealed class SftpDeleteException(int completed,int total,Exception cause) : IOException(cause.Message,cause)
{internal int Completed=>completed;internal int Total=>total;}
internal sealed partial class SftpClient
{
    private sealed record DeleteNode(string Path,RemoteFile Entry,List<DeleteNode> Children);
    internal async Task DeleteTrees(IReadOnlyList<string> paths,IProgress<SftpDeleteProgress>? progress,CancellationToken token)
    {
        int scanned=0,completed=0;var roots=new List<DeleteNode>();
        static string Normalize(string path){
            if(!path.StartsWith('/')||path.Contains('\\')||path.Any(char.IsControl)||path.Split('/').Any(p=>p is "." or ".."))throw new IOException("删除路径无效。");
            var value=path.TrimEnd('/');if(value.Length==0||System.Text.RegularExpressions.Regex.IsMatch(value,@"\A/[A-Za-z]:\z"))throw new IOException("不能递归删除远端根目录。");return value;
        }
        async Task VerifyDirectory(string path){var entry=await Stat(path,token);if(entry is not{IsDirectory:true,IsLink:false}||!string.Equals((await RealPath(path,token)).TrimEnd('/'),path.TrimEnd('/'),StringComparison.Ordinal))throw new IOException("目录在删除期间发生变化，已停止。请刷新后重试。");}
        async Task<DeleteNode> Scan(string path,int depth){
            token.ThrowIfCancellationRequested();if(depth>128||++scanned>100000)throw new IOException("目录层级超过 128 或项目超过 100,000 个，请分批传输。");
            var entry=await Stat(path,token)??throw new IOException("待删除项目已不存在，请刷新列表。");
            if(entry.Permissions is not uint mode||(mode&0xf000) is not (0x4000 or 0x8000 or 0xa000))throw new IOException("无法确认远端项目类型，已停止删除。");
            var children=new List<DeleteNode>();
            if(entry.IsDirectory&&!entry.IsLink){await VerifyDirectory(path);foreach(var child in await List(path,token))children.Add(await Scan(Join(path,child.Name),depth+1));}
            return new(path,entry,children);
        }
        async Task Execute(DeleteNode node){
            token.ThrowIfCancellationRequested();int slash=node.Path.LastIndexOf('/');await VerifyDirectory(slash==0?"/":node.Path[..slash]);
            var entry=await Stat(node.Path,token);if(entry==null||entry.IsDirectory!=node.Entry.IsDirectory||entry.IsLink!=node.Entry.IsLink||(entry.Permissions&0xf000)!=(node.Entry.Permissions&0xf000))throw new IOException("目录在删除期间发生变化，已停止。请刷新后重试。");
            if(entry.IsDirectory&&!entry.IsLink){await VerifyDirectory(node.Path);foreach(var child in node.Children)await Execute(child);await VerifyDirectory(node.Path);}
            token.ThrowIfCancellationRequested();
            try{await Delete(node.Path,entry.IsDirectory&&!entry.IsLink,token);}
            catch(SftpException ex)when(entry.IsLink&&ex.Code is 3 or 4){
                // Windows OpenSSH requires RMDIR for a directory reparse point.
                // Recheck LSTAT and remove only the link; never enumerate its target.
                if(await Stat(node.Path,token) is not{IsLink:true})throw;
                await Delete(node.Path,true,token);
            }
            completed++;progress?.Report(new(false,completed,scanned));
        }
        try{
            progress?.Report(new(true,0,0));foreach(var path in paths.Distinct(StringComparer.Ordinal))roots.Add(await Scan(Normalize(path),0));
            progress?.Report(new(false,0,scanned));foreach(var root in roots)await Execute(root);
        }catch(OperationCanceledException){throw;}catch(Exception ex){throw new SftpDeleteException(completed,scanned,ex);}
    }
}
