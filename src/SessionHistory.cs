using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Channels;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace MyTerm.Windows;

public enum SessionLogging { FollowGlobal, Always, Never }
public sealed record HistoryPreferences
{
    public bool Enabled{get;init;}
    public bool Compressed{get;init;}=true;
    public int MaximumLines{get;init;}=100000;
    public int MemoryMiB{get;init;}=256;
    public int FileMiB{get;init;}=16;
    public int TotalMiB{get;init;}=512;
    public void Validate(){if(MaximumLines is <100 or >1000000||MemoryMiB!=0&&MemoryMiB is <16 or >16384||FileMiB is <1 or >1024||TotalMiB<FileMiB||TotalMiB>102400)throw new ArgumentException("历史限制无效：行数 100–1,000,000，内存 0 或 16–16,384 MiB，单文件 1–1,024 MiB，总容量不小于单文件。");}
}

internal sealed class SessionHistory : IDisposable
{
    public static string DirectoryPath=>Path.Combine(ProfileStore.DirectoryPath,"History");
    private readonly HistoryPreferences preferences;
    private readonly string directory,id=Guid.NewGuid().ToString("N");
    private readonly Action<string> error;
    private readonly Channel<byte[]> queue=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(64){SingleReader=true,SingleWriter=false,FullMode=BoundedChannelFullMode.Wait});
    private readonly PlainTerminalText plain=new();
    private readonly Task writer;
    private int stopped,part;
    public Task Completion=>writer;
    internal string Id=>id;
    public SessionHistory(HistoryPreferences preferences,Action<string> error,string? directory=null){this.preferences=preferences;this.error=error;this.directory=directory??DirectoryPath;writer=Task.Run(Write);}
    public void Append(byte[] data){if(Volatile.Read(ref stopped)!=0)return;if(!queue.Writer.TryWrite(data)){error("日志写入队列已满，已停止记录；终端输出保持正常。");Dispose();}}
    private async Task Write()
    {
        StreamWriter? text=null;long bytes=0;int lines=0;
        try{
            Directory.CreateDirectory(directory);if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)throw new IOException("日志目录不能是符号链接。");
            await foreach(var data in queue.Reader.ReadAllAsync()){
                var output=plain.Decode(data);
                foreach(var segment in Split(output,4096)){
                    int nextBytes=Encoding.UTF8.GetByteCount(segment),nextLines=segment.Count(character=>character=='\n');
                    if(text==null||bytes+nextBytes>preferences.FileMiB*1048576L||lines+nextLines>preferences.MaximumLines){if(text!=null){await text.DisposeAsync();text=null;Cleanup(directory,preferences.TotalMiB);}var path=Path.Combine(directory,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+id+"-"+(part++)+".log"+(preferences.Compressed?".gz":""));Stream stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read,8192,true);if(preferences.Compressed)stream=new GZipStream(stream,CompressionLevel.Fastest);text=new StreamWriter(stream,new UTF8Encoding(false));bytes=0;lines=0;}
                    await text.WriteAsync(segment);bytes+=nextBytes;lines+=nextLines;
                }
            }
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Interlocked.Exchange(ref stopped,1);error("会话日志记录失败："+ex.Message);}
        finally{if(text!=null)try{await text.DisposeAsync();}catch(IOException){ }try{Cleanup(directory,preferences.TotalMiB);}catch(IOException){ }catch(UnauthorizedAccessException){ }}
    }
    private static IEnumerable<string> Split(string value,int count){for(int start=0;start<value.Length;){int size=Math.Min(count,value.Length-start);int newline=value.IndexOf('\n',start,size);if(newline>=0)size=newline-start+1;if(start+size<value.Length&&char.IsHighSurrogate(value[start+size-1]))size--;yield return value.Substring(start,size);start+=size;}}
    private static void Cleanup(string directory,int totalMiB){if(!Directory.Exists(directory))return;var files=new DirectoryInfo(directory).GetFiles("*.log*").Where(file=>(file.Attributes&FileAttributes.ReparsePoint)==0).OrderByDescending(file=>file.LastWriteTimeUtc).ToArray();long total=0;foreach(var file in files){total+=file.Length;if(total>totalMiB*1048576L)try{file.Delete();}catch(IOException){ }}}
    public void Dispose(){if(Interlocked.Exchange(ref stopped,1)==0)queue.Writer.TryComplete();}
}

internal sealed class PlainTerminalText
{
    private readonly Decoder decoder=Encoding.UTF8.GetDecoder();
    private int escape;
    private bool carriage;
    public string Decode(byte[] bytes)
    {
        var chars=new char[Encoding.UTF8.GetMaxCharCount(bytes.Length)];int count=decoder.GetChars(bytes,chars,false);var result=new StringBuilder();
        foreach(var value in chars.AsSpan(0,count)){
            if(escape==1){escape=value switch{'['=>2,']' or 'P' or '_' or '^'=>3,_=>0};continue;}
            if(escape==2){if(value is >=(char)0x40 and <=(char)0x7e)escape=0;continue;}
            if(escape==3){if(value=='\a')escape=0;else if(value=='\x1b')escape=4;continue;}
            if(escape==4){escape=value=='\\'?0:3;continue;}
            if(value=='\x1b'){escape=1;continue;}
            if(value=='\r'){carriage=true;continue;}
            if(carriage){result.Append('\n');carriage=false;if(value=='\n')continue;}
            if(value=='\n'||value=='\t'||!char.IsControl(value))result.Append(value);
        }return result.ToString();
    }
}

internal sealed record HistoryFile(string Name,string Path,long Bytes,DateTime Modified);
internal sealed class HistoryWindow : Window
{
    private readonly ListView files=new();private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};
    private readonly IReadOnlySet<string>? sessionIds;
    public HistoryWindow(IReadOnlySet<string>? sessionIds=null)
    {
        this.sessionIds=sessionIds;
        Title=L10n.T("会话日志与历史");Width=880;Height=590;WindowStartupLocation=WindowStartupLocation.CenterOwner;var root=new DockPanel{Margin=new Thickness(24)};Content=root;
        var header=new StackPanel{Margin=new Thickness(0,0,0,16)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);header.Children.Add(new TextBlock{Text="会话日志与历史",FontSize=23,FontWeight=FontWeights.SemiBold});header.Children.Add(new TextBlock{Text="自动记录默认关闭。日志可能包含终端中显示的敏感内容；不会自动上传到 Codex。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);var actions=new WrapPanel{Margin=new Thickness(0,14,0,10)};footer.Children.Add(actions);footer.Children.Add(status);ManagementActions.AddDone(this,footer);
        void Add(string label,Action action){var button=new Button{Content=label,Margin=new Thickness(0,0,8,0)};button.Click+=(_,_)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};actions.Children.Add(button);}
        Add("查看…",()=>{if(files.SelectedItem is HistoryFile file)ManagementActions.Text(this,file.Name,Read(file.Path),900,650).ShowDialog();});
        Add("导出…",()=>{if(files.SelectedItem is HistoryFile file){var picker=new SaveFileDialog{Title=L10n.T("导出会话日志"),FileName=file.Name,OverwritePrompt=true};if(picker.ShowDialog(this)==true)File.Copy(file.Path,picker.FileName,true);}});
        Add("删除…",()=>{if(files.SelectedItem is HistoryFile file&&AppDialog.Show(this,"删除所选日志？","会话日志与历史",MessageBoxButton.YesNo)==MessageBoxResult.Yes){File.Delete(file.Path);Refresh();}});Add("刷新",Refresh);
        var view=new GridView();view.Columns.Add(new GridViewColumn{Header="名称",Width=490,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(HistoryFile.Name))});view.Columns.Add(new GridViewColumn{Header="大小（字节）",Width=110,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(HistoryFile.Bytes))});view.Columns.Add(new GridViewColumn{Header="修改时间",Width=180,DisplayMemberBinding=new System.Windows.Data.Binding(nameof(HistoryFile.Modified)){StringFormat="yyyy-MM-dd HH:mm:ss"}});files.View=view;root.Children.Add(files);SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);Refresh();
    }
    private void Refresh(){try{files.ItemsSource=Directory.Exists(SessionHistory.DirectoryPath)?new DirectoryInfo(SessionHistory.DirectoryPath).GetFiles("*.log*").Where(file=>(file.Attributes&FileAttributes.ReparsePoint)==0&&(sessionIds==null||sessionIds.Any(id=>file.Name.Contains("-"+id+"-",StringComparison.Ordinal)))).OrderByDescending(file=>file.LastWriteTimeUtc).Select(file=>new HistoryFile(file.Name,file.FullName,file.Length,file.LastWriteTime)).ToArray():[];}catch(Exception ex){status.Text=ex.Message;}}
    private static string Read(string path){using Stream raw=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);using Stream stream=path.EndsWith(".gz",StringComparison.OrdinalIgnoreCase)?new GZipStream(raw,CompressionMode.Decompress):raw;using var reader=new StreamReader(stream,Encoding.UTF8);var chars=new char[2097152];int read=0,count;while(read<chars.Length&&(count=reader.Read(chars,read,chars.Length-read))>0)read+=count;return new string(chars,0,read)+(read==chars.Length?"\n["+L10n.T("预览已截断，请导出查看全部内容。")+"]":"");}
}
