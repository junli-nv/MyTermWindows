using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace MyTerm.Windows;
public sealed class TerminalPane : Grid, IDisposable
{
    private readonly WebView2 browser = new();
    private readonly ConPtySession session = new();
    private readonly ConcurrentQueue<byte[]> pending = new();
    private readonly SemaphoreSlim slots = new(128,128);
    private readonly CancellationTokenSource cancellation = new();
    private readonly DispatcherTimer timer = new() { Interval=TimeSpan.FromMilliseconds(16) };
    private readonly string executable;
    private readonly string workingDirectory;
    private readonly IReadOnlyDictionary<string,string>? environment;
    public event Action? SettingsRequested;
    private readonly string[] arguments;
    private readonly Action<string> status;
    private bool initialized,ready,inFlight,disposed,stopped;
    private int? pendingExit;
    public event Action<string>? WindowActionRequested;
    public bool Stopped=>stopped;
    public event Action<int>? ProcessExited;
    public event Action? ReconnectRequested;
    public bool Running => session.IsRunning;
    public string? InitializationError { get; private set; }
    internal string DiagnosticState=>$"initialized={initialized}, ready={ready}, stopped={stopped}, running={Running}, browser={browser.CoreWebView2!=null}, size={ActualWidth}x{ActualHeight}";
    public event Action? Started;
    public event Action<string>? ObservedOutput;
    private readonly Decoder observerDecoder = Encoding.UTF8.GetDecoder();
    public TerminalPane(string executable,string[] arguments,Action<string> status,string? workingDirectory=null,IReadOnlyDictionary<string,string>? environment=null)
    {
        this.executable=executable; this.arguments=arguments; this.status=status;
        this.environment=environment;
        this.workingDirectory=workingDirectory??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        UiTheme.Changed+=ApplySettings;
        Children.Add(browser);
        Loaded += async (_,_)=>{ if(!initialized) { initialized=true; await Initialize(); } };
        IsVisibleChanged += (_,_)=>{if(IsVisible) FocusTerminal();};
        session.Output += bytes => {
            try { slots.Wait(cancellation.Token); pending.Enqueue(bytes); }
            catch(OperationCanceledException) { }
        };
        session.Exited += code => {
            if(!disposed)Dispatcher.BeginInvoke(()=>{
                if(disposed)return;
                pendingExit=code;FinishExitWhenDrained();
            });
        };
        timer.Tick += (_,_)=>Flush();
    }
    private async Task Initialize()
    {
        try {
            await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);
            var parent=System.Windows.Window.GetWindow(this)??throw new InvalidOperationException("Terminal is not attached to a window.");
            var parentHandle=new System.Windows.Interop.WindowInteropHelper(parent).EnsureHandle();
            var cache=Path.Combine(ProfileStore.DirectoryPath,"WebView2","session-"+System.Diagnostics.Process.GetCurrentProcess().SessionId);
            if(Environment.GetCommandLineArgs().Contains("--smoke-test"))cache=Path.Combine(AppContext.BaseDirectory,"smoke-browser");
            var environment=await CoreWebView2Environment.CreateAsync(null,cache);
            if(disposed)return;
            await browser.EnsureCoreWebView2Async(environment);
            if(disposed)return;
            var core=browser.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            core.Settings.IsZoomControlEnabled=false;
            core.SetVirtualHostNameToFolderMapping("myterm.local",Path.Combine(AppContext.BaseDirectory,"Terminal"),CoreWebView2HostResourceAccessKind.DenyCors);
            core.NavigationStarting += (_,e)=>{ if(e.Uri!="https://myterm.local/index.html")e.Cancel=true; };
            core.NewWindowRequested += (_,e)=>e.Handled=true;
            core.PermissionRequested += (_,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.DownloadStarting += (_,e)=>e.Cancel=true;
            core.WebMessageReceived += Message;
            core.ProcessFailed += (_,e)=>{status("终端显示进程异常："+e.ProcessFailedKind); Dispose();};
            browser.Source=new Uri("https://myterm.local/index.html");
        } catch(Exception ex) {
            stopped=true;InitializationError=ex.ToString();
            status("终端初始化失败："+ex.Message);
            if(!disposed) Children.Add(new TextBlock {Text="无法初始化终端。\n请安装 Microsoft Edge WebView2 Runtime 后重新打开标签。\n\n"+ex.Message,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(24)});
        }
    }
    private async void Message(object? sender,CoreWebView2WebMessageReceivedEventArgs e)
    {
        if(disposed || e.Source!="https://myterm.local/index.html")return;
        try {
            using var document=JsonDocument.Parse(e.WebMessageAsJson);
            var root=document.RootElement;
            switch(root.GetProperty("type").GetString()){
                case "ready":
                    if(ready)return;
                    ready=true;ApplySettings();
                    session.Start(executable,arguments,workingDirectory,environment);
                    session.Resize(root.GetProperty("cols").GetInt32(),root.GetProperty("rows").GetInt32());
                    timer.Start();status("会话运行中 · 选中即复制 · 中键粘贴 · 右键菜单");Started?.Invoke();break;
                case "input":
                    var data=root.GetProperty("data").GetString()??"";
                    if(stopped){if(data is "r" or "R")ReconnectRequested?.Invoke();}
                    else await session.WriteAsync(data,cancellation.Token);
                    break;
                case "resize":if(ready)session.Resize(root.GetProperty("cols").GetInt32(),root.GetProperty("rows").GetInt32());break;
                case "ack":inFlight=false;FinishExitWhenDrained();break;
                case "inputError":status(root.GetProperty("data").GetString()??"输入失败");break;
                case "windowAction":WindowActionRequested?.Invoke(root.GetProperty("action").GetString()??"");break;
                case "copy":var text=root.GetProperty("data").GetString();if(!string.IsNullOrEmpty(text))await ClipboardAccess.SetText(text);break;
                case "contextMenu":ShowTerminalMenu(root.GetProperty("hasSelection").GetBoolean());break;
                case "settingsRequest":SettingsRequested?.Invoke();break;
                case "pasteRequest":Paste();break;
            }
        }catch(Exception ex){status("终端错误："+ex.Message);if(!session.IsRunning){stopped=true;Post(new{type="status",data=ex.Message});ProcessExited?.Invoke(-1);}}
    }
    private void Flush()
    {
        if(disposed||!ready||inFlight)return;
        using var batch=new MemoryStream();
        while(batch.Length<65536 && pending.TryDequeue(out var bytes)){batch.Write(bytes);slots.Release();}
        if(batch.Length==0){FinishExitWhenDrained();return;}
        var data=batch.ToArray();
        if(ObservedOutput!=null) {
            var chars=new char[Encoding.UTF8.GetMaxCharCount(data.Length)];
            var count=observerDecoder.GetChars(data,chars,false);ObservedOutput(new string(chars,0,count));
        }
        inFlight=true;Post(new {type="output",data=Convert.ToBase64String(data)});
    }
    private void FinishExitWhenDrained()
    {
        if(disposed||inFlight||!pending.IsEmpty||pendingExit is not int code)return;
        pendingExit=null;stopped=true;timer.Stop();
        Post(new{type="status",data=code==0?"会话已结束。":"连接已断开（退出码 "+code+"）。"});
        status(code==0?"会话已结束，输出已保留":"连接已断开 · 退出码 "+code+" · 按 R 重新连接");
        ProcessExited?.Invoke(code);
    }
    private void Post(object message){if(!disposed&&browser.CoreWebView2!=null)browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message));}
    public void FocusTerminal(){if(ready&&!disposed){browser.Focus();Post(new{type="focus"});}}
    public void Copy()=>Post(new{type="copy"});
    public async void Paste(){try{if(ready&&!disposed){var text=await ClipboardAccess.GetText();if(!disposed)Post(new{type="paste",data=text});}}catch(Exception ex){status("无法粘贴："+ex.Message);}}
    private void ShowTerminalMenu(bool selection)
    {
        var menu=new ContextMenu{PlacementTarget=browser,Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint};
        var copy=new MenuItem{Header="复制",InputGestureText=SettingsStore.Current.WindowsClipboardShortcuts?"Ctrl+C":"Ctrl+Insert",IsEnabled=selection};copy.Click+=(_,_)=>Copy();
        var paste=new MenuItem{Header="粘贴",InputGestureText=SettingsStore.Current.WindowsClipboardShortcuts?"Ctrl+V":"Shift+Insert"};paste.Click+=(_,_)=>Paste();
        var all=new MenuItem{Header="全选"};all.Click+=(_,_)=>Post(new{type="selectAll"});
        menu.Items.Add(copy);menu.Items.Add(paste);menu.Items.Add(new Separator());menu.Items.Add(all);
        menu.Items.Add(new Separator());var options=new MenuItem{Header="设置…"};options.Click+=(_,_)=>SettingsRequested?.Invoke();menu.Items.Add(options);
        menu.Closed+=(_,_)=>FocusTerminal();menu.IsOpen=true;
    }
    private void ApplySettings()
    {
        if(disposed||!ready)return;var s=SettingsStore.Current;
        Post(new{type="settings",windowsBuild=Environment.OSVersion.Version.Build,nativeWrap=true,fontFamily=s.FontFamily,fontSize=s.FontSize,scrollback=s.Scrollback,cursorBlink=s.CursorBlink,cursorStyle=s.CursorStyle.ToString().ToLowerInvariant(),theme=TerminalPalette.For(s.TerminalIsDark(UiTheme.Dark)),copyOnSelect=s.CopyOnSelect,middleClickPaste=s.MiddleClickPaste,rightClick=s.RightClick.ToString().ToLowerInvariant(),clipboardShortcuts=s.ClipboardShortcuts,ctrlShiftShortcuts=s.CtrlShiftShortcuts,windowsClipboardShortcuts=s.WindowsClipboardShortcuts,zoomShortcuts=s.ZoomShortcuts,zoomMouse=s.ZoomMouse,showScrollbar=s.ShowScrollbar,scrollOnInput=s.ScrollOnInput,scrollModifier=s.ScrollModifier.ToString().ToLowerInvariant()});
    }
    public async Task<JsonElement> ReadOptions()=>JsonSerializer.Deserialize<JsonElement>(await browser.ExecuteScriptAsync("({fontSize:terminal.options.fontSize,scrollback:terminal.options.scrollback,cursorStyle:terminal.options.cursorStyle,cursorBlink:terminal.options.cursorBlink,background:terminal.options.theme.background})"));
    internal Task<string> EvaluateForCheck(string script)=>browser.ExecuteScriptAsync(script);
    public Task PasteText(string text)=>browser.ExecuteScriptAsync("window.mytermPaste("+JsonSerializer.Serialize(text)+")");
    public void SendInput(string text)=>session.Write(text);
    public async Task<string> ReadScreen()
    {
        var result=await browser.ExecuteScriptAsync("Array.from({length:terminal.buffer.active.length},(_,i)=>terminal.buffer.active.getLine(i)?.translateToString(true)||'').join('\\n')");
        return JsonSerializer.Deserialize<string>(result)??"";
    }
    public async Task Capture(string path)
    {
        using var file=File.Create(path);
        await browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;
        timer.Stop();UiTheme.Changed-=ApplySettings;cancellation.Cancel();
        session.Dispose();browser.Dispose();
    }
}
