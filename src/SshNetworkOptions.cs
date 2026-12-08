using System.Collections.ObjectModel;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32.SafeHandles;
namespace MyTerm.Windows;

public enum SshNetworkProxy { None, Http, Socks5 }
public enum X11Mode { Disabled, Untrusted, Trusted }
public enum ForwardKind { Local, Remote, Dynamic }
public sealed record PortForward
{
    public ForwardKind Kind{get;set;}
    public string BindAddress{get;set;}="127.0.0.1";
    public int ListenPort{get;set;}=8080;
    public string DestinationHost{get;set;}="127.0.0.1";
    public int DestinationPort{get;set;}=80;
    public void Validate(){if(!Enum.IsDefined(Kind)||!Host(BindAddress,true)||ListenPort is <1 or >65535||Kind!=ForwardKind.Dynamic&&(!Host(DestinationHost,false)||DestinationPort is <1 or >65535))throw new ArgumentException("端口转发配置无效，请检查地址和 1–65535 范围的端口。");}
    internal static bool Host(string value,bool wildcard)=>!string.IsNullOrWhiteSpace(value)&&(wildcard&&value=="*"||Uri.CheckHostName(value.Trim('[',']'))!=UriHostNameType.Unknown)&&!value.Any(character=>char.IsControl(character)||char.IsWhiteSpace(character)||"/@?#\\\"".Contains(character));
    private static string Address(string value)=>value.Contains(':')&&!value.StartsWith('[')?"["+value+"]":value;
    public string[] Arguments(){Validate();return [Kind switch{ForwardKind.Local=>"-L",ForwardKind.Remote=>"-R",_=>"-D"},Address(BindAddress)+":"+ListenPort+(Kind==ForwardKind.Dynamic?"":":"+Address(DestinationHost)+":"+DestinationPort)];}
}
internal sealed class ForwardEditor : StackPanel
{
    private readonly ObservableCollection<PortForward> entries=[];
    private readonly DataGrid grid=new(){AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,Height=160,HeadersVisibility=DataGridHeadersVisibility.Column,RowHeaderWidth=0};
    public ForwardEditor(IEnumerable<PortForward> values)
    {
        foreach(var value in values)entries.Add(value with{});grid.ItemsSource=entries;
        grid.Columns.Add(new DataGridComboBoxColumn{Header="类型",ItemsSource=Enum.GetValues<ForwardKind>(),SelectedItemBinding=new Binding(nameof(PortForward.Kind))});
        foreach(var field in new[]{("监听地址",nameof(PortForward.BindAddress),130),("监听端口",nameof(PortForward.ListenPort),85),("目标主机",nameof(PortForward.DestinationHost),160),("目标端口",nameof(PortForward.DestinationPort),85)})grid.Columns.Add(new DataGridTextColumn{Header=field.Item1,Binding=new Binding(field.Item2),Width=field.Item3});Children.Add(grid);
        var actions=new WrapPanel{Margin=new Thickness(0,10,0,0)};Children.Add(actions);var add=new Button{Content="添加转发",Margin=new Thickness(0,0,8,0)};add.Click+=(_,_)=>{if(entries.Count<32)entries.Add(new());};var remove=new Button{Content="删除转发"};remove.Click+=(_,_)=>{if(grid.SelectedItem is PortForward entry)entries.Remove(entry);};actions.Children.Add(add);actions.Children.Add(remove);
        Children.Add(new TextBlock{Text="Local = 本地转发，Remote = 远端转发，Dynamic = SOCKS。仅在连接建立时生效；监听地址 * 会向其他主机开放。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)});
    }
    public ValueList<PortForward> Read(){grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit(DataGridEditingUnit.Row,true);var result=new ValueList<PortForward>(entries.Select(value=>value with{}));foreach(var value in result)value.Validate();return result;}
}

internal static class SshProxy
{
    [DllImport("kernel32.dll")]private static extern IntPtr GetStdHandle(int id);
    internal static string Command(ServerProfile profile)=>WindowsCommandLine.Build(Path.Combine(AppContext.BaseDirectory,"MyTerm.Askpass.exe").Replace('\\','/').Replace("%","%%"),["--ssh-proxy",profile.Proxy==SshNetworkProxy.Http?"http":"socks5",profile.ProxyHost.Replace("%","%%"),profile.ProxyPort.ToString(),"%h","%p"]);
    internal static async Task Connect(Stream stream,SshNetworkProxy mode,string host,int port,CancellationToken token)
    {
        if(!PortForward.Host(host,false)||port is <1 or >65535)throw new IOException("代理目标无效。");
        if(mode==SshNetworkProxy.Http){
            var target=(host.Contains(':')?"["+host.Trim('[',']')+"]":host)+":"+port;
            await stream.WriteAsync(Encoding.ASCII.GetBytes("CONNECT "+target+" HTTP/1.1\r\nHost: "+target+"\r\n\r\n"),token);
            using var header=new MemoryStream();var single=new byte[1];int tail=0;while(header.Length<16384){await stream.ReadExactlyAsync(single,token);header.WriteByte(single[0]);tail=(tail<<8)|single[0];if(tail==0x0d0a0d0a)break;}
            var first=Encoding.ASCII.GetString(header.ToArray()).Split("\r\n")[0].Split(' ');if(first.Length<2||first[1]!="200"||tail!=0x0d0a0d0a)throw new IOException("HTTP 代理拒绝 CONNECT；SSH 代理仅支持无认证代理。");
        }else{
            await stream.WriteAsync(new byte[]{5,1,0},token);var response=new byte[2];await stream.ReadExactlyAsync(response,token);if(response[0]!=5||response[1]!=0)throw new IOException("SOCKS5 代理需要不支持的认证方式。");
            var bytes=Encoding.UTF8.GetBytes(host.Trim('[',']'));if(bytes.Length>255)throw new IOException("代理目标名称过长。");await stream.WriteAsync(new byte[]{5,1,0,3,(byte)bytes.Length}.Concat(bytes).Concat([(byte)(port>>8),(byte)port]).ToArray(),token);
            var reply=new byte[4];await stream.ReadExactlyAsync(reply,token);if(reply[0]!=5||reply[1]!=0||reply[2]!=0)throw new IOException("SOCKS5 代理连接失败。");int count=reply[3] switch{1=>4,4=>16,3=>await ReadByte(stream,token),_=>throw new IOException("SOCKS5 地址无效。")};await stream.ReadExactlyAsync(new byte[count+2],token);
        }
    }
    private static async Task<int> ReadByte(Stream stream,CancellationToken token){var value=new byte[1];await stream.ReadExactlyAsync(value,token);return value[0];}
    public static int Run(string[] args)
    {
        try{
            if(args.Length!=5||args[0] is not ("http" or "socks5")||!PortForward.Host(args[1],false)||!int.TryParse(args[2],out int proxyPort)||proxyPort is <1 or >65535||!int.TryParse(args[4],out int destinationPort))return 1;
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));using var client=new TcpClient();client.ConnectAsync(args[1],proxyPort,timeout.Token).GetAwaiter().GetResult();var remote=client.GetStream();Connect(remote,args[0]=="http"?SshNetworkProxy.Http:SshNetworkProxy.Socks5,args[3],destinationPort,timeout.Token).GetAwaiter().GetResult();timeout.CancelAfter(Timeout.InfiniteTimeSpan);
            using var input=new FileStream(new SafeFileHandle(GetStdHandle(-10),false),FileAccess.Read);using var output=new FileStream(new SafeFileHandle(GetStdHandle(-11),false),FileAccess.Write);
            var outgoing=input.CopyToAsync(remote,32768,timeout.Token);var incoming=remote.CopyToAsync(output,32768,timeout.Token);Task.WhenAny(outgoing,incoming).GetAwaiter().GetResult();timeout.Cancel();try{Task.WhenAll(outgoing,incoming).GetAwaiter().GetResult();}catch(OperationCanceledException){ }return 0;
        }catch(Exception ex){try{using var error=new FileStream(new SafeFileHandle(GetStdHandle(-12),false),FileAccess.Write);error.Write(Encoding.UTF8.GetBytes("MyTerm SSH proxy: "+ex.Message+"\n"));}catch{ }return 1;}
    }
}
