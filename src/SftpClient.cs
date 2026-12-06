using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Text;
namespace MyTerm.Windows;

internal sealed record RemoteFile(string Name,ulong? Size,uint? Permissions,uint? Modified)
{
    public bool IsDirectory=>(Permissions&0xf000)==0x4000;
    public bool IsLink=>(Permissions&0xf000)==0xa000;
    public string Kind=>L10n.T(IsDirectory?"文件夹":IsLink?"符号链接":"文件");
    public string SizeText=>IsDirectory?"—":Size?.ToString("N0")??"—";
    public string ModifiedText=>Modified is uint seconds?DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime.ToString("yyyy-MM-dd HH:mm"):"";
}
internal sealed class SftpException(uint code,string message) : IOException(message){public uint Code{get;}=code;}

internal sealed class SftpWire
{
    private readonly MemoryStream data;
    private readonly byte[]? input;
    private int position;
    private static readonly UTF8Encoding utf8=new(false,true);
    public SftpWire()=>data=new();
    public SftpWire(byte[] value){input=value;data=new(value,false);}
    public void Byte(byte value)=>data.WriteByte(value);
    public void UInt(uint value){Span<byte> bytes=stackalloc byte[4];BinaryPrimitives.WriteUInt32BigEndian(bytes,value);data.Write(bytes);}
    public void ULong(ulong value){UInt((uint)(value>>32));UInt((uint)value);}
    public void Bytes(byte[] value){UInt((uint)value.Length);data.Write(value);}
    public void Text(string value)=>Bytes(utf8.GetBytes(value));
    public byte[] ToArray()=>data.ToArray();
    public long Remaining=>data.Length-position;
    private byte[] Take(int count){if(count<0||count>data.Length-position)throw new IOException("SFTP 响应不完整。");var result=(input??data.GetBuffer()).AsSpan(position,count).ToArray();position+=count;return result;}
    public byte ReadByte()=>Take(1)[0];
    public uint ReadUInt()=>BinaryPrimitives.ReadUInt32BigEndian(Take(4));
    public ulong ReadULong()=>((ulong)ReadUInt()<<32)|ReadUInt();
    public byte[] ReadBytes(){var count=ReadUInt();if(count>1048576)throw new IOException("SFTP 字段过大。");return Take((int)count);}
    public string ReadText()=>utf8.GetString(ReadBytes());
    public RemoteFile Attributes(string name)
    {
        uint flags=ReadUInt();if((flags&~0x8000000fu)!=0)throw new IOException("不支持的 SFTP 属性。");
        ulong? size=(flags&1)!=0?ReadULong():null;
        if((flags&2)!=0){ReadUInt();ReadUInt();}
        uint? permissions=(flags&4)!=0?ReadUInt():null,modified=null;
        if((flags&8)!=0){ReadUInt();modified=ReadUInt();}
        if((flags&0x80000000)!=0){uint count=ReadUInt();if(count>1024)throw new IOException("SFTP 扩展属性过多。");for(int i=0;i<count;i++){ReadBytes();ReadBytes();}}
        return new(name,size,permissions,modified);
    }
}
internal sealed class SftpClient : IDisposable
{
    private readonly Process process;
    private readonly SshAuthentication authentication;
    private readonly SemaphoreSlim requests=new(1,1);
    private readonly CancellationTokenSource lifetime=new();
    private Task? diagnostics;
    private string error="";
    private uint requestId;
    private bool disposed;
    private bool atomicRename;
    internal SftpClient(Process process,SshAuthentication authentication){this.process=process;this.authentication=authentication;}
    public static async Task<SftpClient> Connect(ServerProfile profile,System.Windows.Window owner,CancellationToken token)
    {
        var authentication=await SshAuthentication.Create(profile,owner);if(token.IsCancellationRequested){authentication.Dispose();token.ThrowIfCancellationRequested();}
        var start=new ProcessStartInfo(SshTools.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardErrorEncoding=Encoding.UTF8};
        foreach(var argument in authentication.OptionsFor(false).Concat(["-s","--",profile.Host.Trim('[',']'),"sftp"]))start.ArgumentList.Add(argument);
        foreach(var pair in authentication.Environment)start.Environment[pair.Key]=pair.Value;
        var client=new SftpClient(new Process{StartInfo=start},authentication);
        try{
            client.process.Start();client.diagnostics=client.DrainErrors();
            var init=new SftpWire();init.Byte(1);init.UInt(3);await client.Send(init.ToArray(),token);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromMinutes(5));
            var version=await client.Receive(timeout.Token);if(version.ReadByte()!=2||version.ReadUInt()!=3)throw new IOException("服务器不支持 SFTP v3。");
            while(version.Remaining>0){var name=version.ReadText();version.ReadText();if(name=="posix-rename@openssh.com")client.atomicRename=true;}
            authentication.Authenticated();return client;
        }catch{client.Dispose();throw;}
    }
    private async Task DrainErrors(){try{var buffer=new char[2048];int count;while((count=await process.StandardError.ReadAsync(buffer))>0){error+=new string(buffer,0,count);if(error.Length>8192)error=error[^8192..];}}catch(ObjectDisposedException){ }catch(IOException){ }}
    private async Task Send(byte[] packet,CancellationToken token){var header=new byte[4];BinaryPrimitives.WriteInt32BigEndian(header,packet.Length);await process.StandardInput.BaseStream.WriteAsync(header,token);await process.StandardInput.BaseStream.WriteAsync(packet,token);await process.StandardInput.BaseStream.FlushAsync(token);}
    private async Task<SftpWire> Receive(CancellationToken token)
    {
        try{var header=new byte[4];await process.StandardOutput.BaseStream.ReadExactlyAsync(header,token);int count=BinaryPrimitives.ReadInt32BigEndian(header);if(count is <1 or >1048576)throw new IOException("SFTP 响应大小无效。");var data=new byte[count];await process.StandardOutput.BaseStream.ReadExactlyAsync(data,token);return new(data);}
        catch(EndOfStreamException){throw new IOException("SFTP 连接已关闭。"+(error.Length>0?"\n"+error.Trim():"请检查账号、认证和服务器的 SFTP 子系统。"));}
    }
    private async Task<(byte Type,SftpWire Body)> Request(byte type,Action<SftpWire> write,CancellationToken token)
    {
        await requests.WaitAsync(token);
        try{
            ObjectDisposedException.ThrowIf(disposed,this);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token,lifetime.Token);timeout.CancelAfter(TimeSpan.FromSeconds(60));
            uint id=++requestId;var request=new SftpWire();request.Byte(type);request.UInt(id);write(request);await Send(request.ToArray(),timeout.Token);
            var response=await Receive(timeout.Token);byte kind=response.ReadByte();if(response.ReadUInt()!=id)throw new IOException("SFTP 请求编号不匹配。");
            if(kind==101){uint code=response.ReadUInt();var message=response.ReadText();if(code!=0)throw new SftpException(code,message.Length>0?message:"SFTP 操作失败（"+code+"）");}
            return(kind,response);
        }finally{requests.Release();}
    }
    public static string Join(string path,string name)
    {
        if(string.IsNullOrWhiteSpace(name)||name is "." or ".."||name.IndexOfAny(['/', '\\','\0','\r','\n'])>=0)throw new ArgumentException("文件名无效。");
        return path.TrimEnd('/')+"/"+name;
    }
    public async Task<string> RealPath(string path,CancellationToken token){var response=await Request(16,w=>w.Text(path),token);if(response.Type!=104||response.Body.ReadUInt()<1)throw new IOException("SFTP 未返回有效路径。");return response.Body.ReadText();}
    public async Task<RemoteFile?> Stat(string path,CancellationToken token){try{var response=await Request(7,w=>w.Text(path),token);if(response.Type!=105)throw new IOException("SFTP 文件属性无效。");return response.Body.Attributes(Path.GetFileName(path));}catch(SftpException ex)when(ex.Code==2){return null;}}
    private async Task<byte[]> Handle(byte type,Action<SftpWire> write,CancellationToken token){var response=await Request(type,write,token);if(response.Type!=102)throw new IOException("SFTP 未返回文件句柄。");return response.Body.ReadBytes();}
    private async Task Close(byte[] handle,CancellationToken token)=>await Request(4,w=>w.Bytes(handle),token);
    public async Task<IReadOnlyList<RemoteFile>> List(string path,CancellationToken token)
    {
        var handle=await Handle(11,w=>w.Text(path),token);var files=new List<RemoteFile>();
        try{
            while(true){
                (byte Type,SftpWire Body) response;try{response=await Request(12,w=>w.Bytes(handle),token);}catch(SftpException ex)when(ex.Code==1){break;}
                if(response.Type!=104)throw new IOException("SFTP 目录响应无效。");uint count=response.Body.ReadUInt();if(count>100000||files.Count+count>100000)throw new IOException("目录项目超过 100,000 个。");
                if(count==0)break;
                for(int i=0;i<count;i++){var name=response.Body.ReadText();response.Body.ReadText();var entry=response.Body.Attributes(name);if(name is not ("." or "..")){Join(path,name);files.Add(entry);}}
            }
        }finally{if(!token.IsCancellationRequested&&!disposed)try{await Close(handle,token);}catch(IOException){ }}
        return files.OrderByDescending(file=>file.IsDirectory).ThenBy(file=>file.Name,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    public async Task Mkdir(string path,CancellationToken token)=>await Request(14,w=>{w.Text(path);w.UInt(0);},token);
    public async Task Rename(string oldPath,string newPath,CancellationToken token)=>await Request(18,w=>{w.Text(oldPath);w.Text(newPath);},token);
    public async Task Delete(string path,bool directory,CancellationToken token)=>await Request(directory?(byte)15:(byte)13,w=>w.Text(path),token);
    public async Task Upload(string local,string remote,IProgress<(ulong Done,ulong Total)> progress,CancellationToken token)
    {
        if((File.GetAttributes(local)&FileAttributes.ReparsePoint)!=0)throw new IOException("不自动上传符号链接或目录联接。");
        using var file=new FileStream(local,FileMode.Open,FileAccess.Read,FileShare.Read,32768,true);
        if(!atomicRename&&await Stat(remote,token)!=null)throw new IOException("服务器不支持原子覆盖，请使用新的远端文件名，或先手动删除旧文件。");
        var temporary=remote+".myterm-"+Guid.NewGuid().ToString("N")+".part";
        var handle=await Handle(3,w=>{w.Text(temporary);w.UInt(2|8|32);w.UInt(0);},token);ulong offset=0;var data=new byte[32768];bool handleClosed=false,committed=false;
        try{int count;while((count=await file.ReadAsync(data,token))>0){var chunk=data[..count];await Request(6,w=>{w.Bytes(handle);w.ULong(offset);w.Bytes(chunk);},token);offset+=(uint)count;progress.Report((offset,(ulong)file.Length));}
            await Close(handle,token);handleClosed=true;
            if(atomicRename)await Request(200,w=>{w.Text("posix-rename@openssh.com");w.Text(temporary);w.Text(remote);},token);else await Rename(temporary,remote,token);
            committed=true;
        }finally{if(!token.IsCancellationRequested&&!disposed){if(!handleClosed)try{await Close(handle,token);}catch(IOException){ }if(!committed)try{await Delete(temporary,false,token);}catch(IOException){ }}}
    }
    public async Task Download(string remote,string local,ulong total,IProgress<(ulong Done,ulong Total)> progress,CancellationToken token)
    {
        var temporary=local+".myterm-"+Guid.NewGuid().ToString("N")+".part";
        var handle=await Handle(3,w=>{w.Text(remote);w.UInt(1);w.UInt(0);},token);
        try{
            await using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,32768,true)){
                ulong offset=0;
                while(true){
                    (byte Type,SftpWire Body) response;try{response=await Request(5,w=>{w.Bytes(handle);w.ULong(offset);w.UInt(32768);},token);}catch(SftpException ex)when(ex.Code==1){break;}
                    if(response.Type!=103)throw new IOException("SFTP 文件数据响应无效。");var data=response.Body.ReadBytes();if(data.Length==0)throw new IOException("SFTP 返回空数据块。");await file.WriteAsync(data,token);offset+=(uint)data.Length;progress.Report((offset,total));
                }
                await file.FlushAsync(token);
            }
            token.ThrowIfCancellationRequested();File.Move(temporary,local,true);
        }finally{if(!token.IsCancellationRequested&&!disposed)try{await Close(handle,token);}catch(IOException){ }if(File.Exists(temporary))File.Delete(temporary);}
    }
    public void Dispose(){if(disposed)return;disposed=true;lifetime.Cancel();authentication.Dispose();try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){ }catch(System.ComponentModel.Win32Exception){ }process.Dispose();}
}
