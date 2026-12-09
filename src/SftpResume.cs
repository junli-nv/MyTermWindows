using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace MyTerm.Windows;

internal sealed class SftpTransferException(string message,Exception? inner=null) : IOException(message,inner);

internal sealed partial class SftpClient
{
    internal ulong FileBytesReceived{get;private set;}
    private sealed record ResumeMetadata(int Version,string Identity,ulong Size,uint? Modified,string Hash);
    private static string Digest(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    private string TransferIdentity(string remote,string local)=>Digest(authentication.ConnectionScope+"\n"+remote+"\n"+Path.GetFullPath(local));
    private static void RegularLocal(string path){if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)throw new SftpTransferException("传输目标不能是目录或符号链接："+path);}
    private static void RegularRemote(RemoteFile? entry){if(entry!=null&&(entry.IsDirectory||entry.IsLink||entry.Permissions is uint mode&&(mode&0xf000)!=0x8000))throw new SftpTransferException("传输目标必须是普通文件。");}
    private async Task<byte[]> ReadBlock(byte[] handle,ulong offset,uint count,CancellationToken ct){try{var response=await Request(5,w=>{w.Bytes(handle);w.ULong(offset);w.UInt(count);},ct);if(response.Type!=103)throw new IOException("SFTP 文件数据响应无效。");var data=response.Body.ReadBytes();if(data.Length==0||data.Length>count)throw new IOException("SFTP 数据块大小无效。");FileBytesReceived+=(uint)data.Length;return data;}catch(SftpException ex)when(ex.Code==1){return [];}}
    private async Task<string> ReadMetadata(string path,CancellationToken ct){var entry=await Stat(path,ct);RegularRemote(entry);if(entry?.Size is not ulong length||length>16384)throw new SftpTransferException("续传元数据缺失或过大。");var handle=await Handle(3,w=>{w.Text(path);w.UInt(1);w.UInt(0);},ct);try{using var bytes=new MemoryStream();while((ulong)bytes.Length<length){var block=await ReadBlock(handle,(ulong)bytes.Length,(uint)Math.Min(16384,length-(ulong)bytes.Length),ct);if(block.Length==0)throw new SftpTransferException("续传元数据不完整。");bytes.Write(block);}return Encoding.UTF8.GetString(bytes.ToArray());}finally{if(!ct.IsCancellationRequested)await Close(handle,ct);}}
    private async Task WriteMetadata(string path,ResumeMetadata metadata,CancellationToken ct){var data=JsonSerializer.SerializeToUtf8Bytes(metadata);var handle=await Handle(3,w=>{w.Text(path);w.UInt(2|8|32);w.UInt(0);},ct);try{await Request(6,w=>{w.Bytes(handle);w.ULong(0);w.Bytes(data);},ct);}finally{if(!ct.IsCancellationRequested)await Close(handle,ct);}}
    private async Task IgnoreMissingDelete(string path,CancellationToken ct){try{await Delete(path,false,ct);}catch(SftpException ex)when(ex.Code==2){}}
    private async Task CommitUpload(string temporary,string destination,CancellationToken ct,bool overwrite=true)
    {
        RegularRemote(await Stat(destination,ct));
        if(!overwrite){if(await Stat(destination,ct)!=null)throw new SftpTransferException("目标文件在传输期间出现，未覆盖。");await Rename(temporary,destination,ct);return;}
        if(atomicRename){await Request(200,w=>{w.Text("posix-rename@openssh.com");w.Text(temporary);w.Text(destination);},ct);return;}
        var backup=destination+".myterm-backup-"+Guid.NewGuid().ToString("N");bool moved=false;
        try{if(await Stat(destination,ct)!=null){await Rename(destination,backup,ct);moved=true;}await Rename(temporary,destination,ct);}
        catch{if(moved)try{await Rename(backup,destination,CancellationToken.None);}catch(Exception restore){throw new SftpTransferException("替换失败，原文件保留在："+backup,restore);}throw;}
        if(moved)await Delete(backup,false,ct);
    }
    public async Task Upload(string local,string remote,IProgress<(ulong Done,ulong Total)> progress,CancellationToken token,bool overwrite=true)
    {
        RegularLocal(local);RegularRemote(await Stat(remote,token));
        await using var file=new FileStream(local,FileMode.Open,FileAccess.Read,FileShare.Read,32768,true);
        var hash=Convert.ToHexString(await SHA256.HashDataAsync(file,token));file.Position=0;
        var identity=TransferIdentity(remote,local);var metadata=new ResumeMetadata(1,identity,(ulong)file.Length,null,hash);
        var temporary=remote+".myterm-part-"+Digest(identity+hash)[..20];var sidecar=temporary+".json";
        var partial=await Stat(temporary,token);RegularRemote(partial);ulong offset=partial?.Size??0;
        if(partial!=null){if(JsonSerializer.Deserialize<ResumeMetadata>(await ReadMetadata(sidecar,token))!=metadata||offset>(ulong)file.Length)throw new SftpTransferException("续传信息与源文件不匹配，已保留临时文件。");
            var existing=await Handle(3,w=>{w.Text(temporary);w.UInt(1);w.UInt(0);},token);
            try{ulong checkedBytes=0;var localBytes=new byte[32768];while(checkedBytes<offset){int count=(int)Math.Min(32768,offset-checkedBytes);var remoteBytes=await ReadBlock(existing,checkedBytes,(uint)count,token);if(remoteBytes.Length==0)throw new SftpTransferException("续传文件提前结束。");await file.ReadExactlyAsync(localBytes.AsMemory(0,remoteBytes.Length),token);if(!remoteBytes.AsSpan().SequenceEqual(localBytes.AsSpan(0,remoteBytes.Length)))throw new SftpTransferException("续传文件内容不匹配，已保留源文件和临时文件。");checkedBytes+=(uint)remoteBytes.Length;}}finally{if(!token.IsCancellationRequested)await Close(existing,token);}
        }else{if(await Stat(sidecar,token)!=null)await IgnoreMissingDelete(sidecar,token);await WriteMetadata(sidecar,metadata,token);}
        var handle=await Handle(3,w=>{w.Text(temporary);w.UInt(partial==null?2u|8u|32u:2u);w.UInt(0);},token);file.Position=(long)offset;progress.Report((offset,(ulong)file.Length));bool closed=false;
        try{var buffer=new byte[32768];int count;while((count=await file.ReadAsync(buffer,token))>0){var block=buffer[..count];await Request(6,w=>{w.Bytes(handle);w.ULong(offset);w.Bytes(block);},token);offset+=(uint)count;progress.Report((offset,(ulong)file.Length));}
            await Close(handle,token);closed=true;token.ThrowIfCancellationRequested();await CommitUpload(temporary,remote,token,overwrite);await IgnoreMissingDelete(sidecar,token);
        }finally{if(!closed&&!token.IsCancellationRequested&&!disposed)try{await Close(handle,token);}catch(IOException){}}
    }
    public async Task Download(string remote,string local,ulong total,IProgress<(ulong Done,ulong Total)> progress,CancellationToken token,bool overwrite=true)
    {
        var source=await Stat(remote,token)??throw new SftpTransferException("远端文件不存在。");RegularRemote(source);if(source.Size is not ulong length)throw new SftpTransferException("远端未返回文件大小。");
        RegularLocal(local);var identity=TransferIdentity(remote,local);var metadata=new ResumeMetadata(1,identity,length,source.Modified,"");
        var temporary=local+".myterm-part-"+Digest(JsonSerializer.Serialize(metadata))[..20];var sidecar=temporary+".json";RegularLocal(temporary);RegularLocal(sidecar);ulong offset=0;
        string? checkpoint=null;
        if(File.Exists(temporary)){if(!File.Exists(sidecar)||new FileInfo(sidecar).Length>16384)throw new SftpTransferException("续传信息不匹配，已保留临时文件。");var saved=JsonSerializer.Deserialize<ResumeMetadata>(await File.ReadAllTextAsync(sidecar,token));if(saved==null||saved with{Hash=""}!=metadata)throw new SftpTransferException("续传信息不匹配，已保留临时文件。");checkpoint=saved.Hash;offset=(ulong)new FileInfo(temporary).Length;if(offset>length)throw new SftpTransferException("续传临时文件大于源文件。");}
        else{var metadataTemp=sidecar+"."+Guid.NewGuid().ToString("N");await File.WriteAllTextAsync(metadataTemp,JsonSerializer.Serialize(metadata),token);File.Move(metadataTemp,sidecar,true);}
        var handle=await Handle(3,w=>{w.Text(remote);w.UInt(1);w.UInt(0);},token);bool complete=false,validated=false;
        try{
            await using(var file=new FileStream(temporary,offset==0?FileMode.Create:FileMode.Open,FileAccess.ReadWrite,FileShare.None,32768,true)){
                // A clean interruption checkpoints the local partial, avoiding retransmission.
                // After a crash without a checkpoint, verify the prefix once against the source.
                if(!string.IsNullOrEmpty(checkpoint)){var actual=Convert.ToHexString(await SHA256.HashDataAsync(file,token));if(actual!=checkpoint)throw new SftpTransferException("下载续传内容校验失败，已保留临时文件。");}
                else{var buffer=new byte[32768];ulong checkedBytes=0;while(checkedBytes<offset){var block=await ReadBlock(handle,checkedBytes,(uint)Math.Min(32768,offset-checkedBytes),token);if(block.Length==0)throw new SftpTransferException("远端文件提前结束。");await file.ReadExactlyAsync(buffer.AsMemory(0,block.Length),token);if(!block.AsSpan().SequenceEqual(buffer.AsSpan(0,block.Length)))throw new SftpTransferException("下载续传内容校验失败，已保留临时文件。");checkedBytes+=(uint)block.Length;}}
                validated=true;file.Position=(long)offset;progress.Report((offset,length));while(offset<length){var block=await ReadBlock(handle,offset,(uint)Math.Min(32768,length-offset),token);if(block.Length==0)throw new SftpTransferException("远端文件提前结束。");await file.WriteAsync(block,token);offset+=(uint)block.Length;progress.Report((offset,length));}await file.FlushAsync(token);
            }
            var current=await Stat(remote,token);if(current?.Size!=source.Size||current.Modified!=source.Modified)throw new SftpTransferException("下载期间源文件发生变化，未替换目标。");token.ThrowIfCancellationRequested();RegularLocal(local);File.Move(temporary,local,overwrite);File.Delete(sidecar);complete=true;
        }finally{if(!token.IsCancellationRequested&&!disposed)try{await Close(handle,token);}catch(IOException){}if(!complete){
            // Do not bless a partial that failed validation. Save only bytes received this run.
            if(validated&&offset>0&&File.Exists(temporary)){try{RegularLocal(temporary);using var partial=File.OpenRead(temporary);var hash=Convert.ToHexString(await SHA256.HashDataAsync(partial));var staging=sidecar+"."+Guid.NewGuid().ToString("N");await File.WriteAllTextAsync(staging,JsonSerializer.Serialize(metadata with{Hash=hash}));File.Move(staging,sidecar,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
            progress.Report((offset,length));}}
    }
}
