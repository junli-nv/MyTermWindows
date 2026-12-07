using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using MyTerm.Windows;
namespace MyTerm.BrowserBaseline;
internal sealed class Surface : IDisposable
{
    internal readonly WebView2 View=new(){DefaultBackgroundColor=System.Drawing.Color.FromArgb(41,47,58)};
    private readonly ConPtySession session=new();private readonly ConcurrentQueue<byte[]> pending=new();private readonly SemaphoreSlim slots=new(128,128);private readonly CancellationTokenSource stop=new();
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)};private bool inFlight,disposed;private readonly Decoder decoder=Encoding.UTF8.GetDecoder();
    private readonly StringBuilder raw=new();internal string Raw{get{lock(raw)return raw.ToString();}}internal bool Running=>session.IsRunning;
    private static Task<CoreWebView2Environment>? environment;
    internal Surface(){session.Output+=bytes=>{try{slots.Wait(stop.Token);pending.Enqueue(bytes);}catch(OperationCanceledException){}};timer.Tick+=(_,_)=>Flush();View.Loaded+=async(_,_)=>{if(View.CoreWebView2!=null)return;try{environment??=CoreWebView2Environment.CreateAsync(null,Path.Combine(AppContext.BaseDirectory,"bench-browser"));await View.EnsureCoreWebView2Async(await environment);if(disposed)return;var core=View.CoreWebView2;core.SetVirtualHostNameToFolderMapping("baseline.local",Path.Combine(AppContext.BaseDirectory,"Terminal"),CoreWebView2HostResourceAccessKind.DenyCors);core.NavigationStarting+=(_,e)=>{if(e.Uri!="https://baseline.local/baseline.html")e.Cancel=true;};core.WebMessageReceived+=Message;View.Source=new Uri("https://baseline.local/baseline.html");}catch(Exception e){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"baseline-failure.txt"),e.ToString());Application.Current.Shutdown(1);}};}
    private void Message(object? sender,CoreWebView2WebMessageReceivedEventArgs e){using var doc=JsonDocument.Parse(e.WebMessageAsJson);var root=doc.RootElement;switch(root.GetProperty("type").GetString()){case "ready":session.Start(Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"]);timer.Start();break;case "ack":inFlight=false;break;case "input":Write(root.GetProperty("data").GetString()!);break;case "resize":if(session.IsRunning)session.Resize(root.GetProperty("cols").GetInt32(),root.GetProperty("rows").GetInt32());break;}}
    private void Flush(){if(inFlight||disposed)return;using var stream=new MemoryStream();while(stream.Length<65536&&pending.TryDequeue(out var bytes)){stream.Write(bytes);slots.Release();}if(stream.Length==0)return;var output=stream.ToArray();var chars=new char[Encoding.UTF8.GetMaxCharCount(output.Length)];int count=decoder.GetChars(output,chars,false);lock(raw)raw.Append(chars,0,count);inFlight=true;View.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new{type="output",data=Convert.ToBase64String(output)}));}
    internal void Write(string data)=>session.Write(data);
    public void Dispose(){if(disposed)return;disposed=true;stop.Cancel();timer.Stop();session.Dispose();View.Dispose();}
}
internal static class Program
{
    [DllImport("kernel32.dll")]private static extern bool FreeConsole();[DllImport("kernel32.dll")]private static extern bool SetStdHandle(int id,IntPtr value);
    [STAThread]public static int Main(string[] args){FreeConsole();SetStdHandle(-10,0);SetStdHandle(-11,0);SetStdHandle(-12,0);var app=new Application();var sessions=new List<Surface>();var host=new Grid();var window=new Window{Title="MyTerm Browser Baseline",Width=1080,Height=700,Content=host,Background=new SolidColorBrush(Color.FromRgb(41,47,58))};
        window.Closing+=(_,_)=>{foreach(var session in sessions)session.Dispose();};window.Loaded+=async(_,_)=>{try{int count=int.Parse(args.Single(arg=>arg.StartsWith("--bench="))[8..]);if(count is <1 or >10)throw new ArgumentOutOfRangeException();for(int i=0;i<count;i++){foreach(var s in sessions)s.View.Visibility=Visibility.Hidden;var surface=new Surface();sessions.Add(surface);host.Children.Add(surface.View);await Until(()=>surface.Running);}foreach(var s in sessions)s.Write("echo BENCH_READY_123\r");await Until(()=>sessions.All(s=>System.Text.RegularExpressions.Regex.Matches(s.Raw,"BENCH_READY_123").Count>=2));File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"bench-ready.json"),JsonSerializer.Serialize(new{backend="browser",count}));var deadline=DateTime.UtcNow.AddSeconds(45);while(!File.Exists(Path.Combine(AppContext.BaseDirectory,"bench-stop"))&&DateTime.UtcNow<deadline)await Task.Delay(100);app.Shutdown(0);}catch(Exception e){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"baseline-failure.txt"),e.ToString());app.Shutdown(1);}};return app.Run(window);}
    private static async Task Until(Func<bool> check){var clock=Stopwatch.StartNew();while(clock.Elapsed.TotalSeconds<12){if(check())return;await Task.Delay(40);}throw new TimeoutException("Browser baseline initialization timed out");}
}
