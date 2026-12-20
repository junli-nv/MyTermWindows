using System.Collections.Concurrent;
using System.Buffers;
using System.Windows.Interop;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Terminal.Wpf;
namespace MyTerm.Windows;

public sealed partial class TerminalPane : Grid,IDisposable
{
    private CodexExecutionBar? codexBar;
    internal void AttachCodex(CodexSshAssociation association,Action settings){codexBar=new(association,settings,FocusTerminal);SetRow(codexBar,3);Children.Add(codexBar);}
    private readonly TerminalControl terminal=new();
    private readonly ConPtySession session=new();
    private readonly ConcurrentQueue<byte[]> pending=new();
    private readonly SemaphoreSlim slots=new(128,128),searchGate=new(1,1);
    private readonly CancellationTokenSource cancellation=new();
    private readonly System.Threading.Channels.Channel<string> input=System.Threading.Channels.Channel.CreateBounded<string>(8192);
    private int queuedInputCharacters,outputWakeQueued;
    private string appliedNativeTheme="",appliedCursor="";
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)},searchTimer=new(){Interval=TimeSpan.FromMilliseconds(160)};
    private readonly Decoder decoder=Encoding.UTF8.GetDecoder();
    private readonly string executable,workingDirectory;
    private readonly string? rawArguments;
    private readonly string[] arguments;
    private readonly IReadOnlyDictionary<string,string>? environment;
    private readonly bool remote,codex;
    private readonly SessionLogging logging;
    private readonly Action<string> status;
    private readonly NativeTerminalConnection connection;
    private NativeTerminalInput? nativeInput;
    private NativeFileDrop? nativeDrop;
    private bool uploadPending;
    private NativeTerminalExtensions? extensions;
    private ServerProfile? appearanceProfile;
    private SessionHistory? history;
    private readonly HashSet<string> historyIds=[];
    internal IReadOnlySet<string> HistoryIds=>historyIds;
    private HistoryPreferences? historyPreferences;
    private ScrollBar? scrollbar;
    private ContextMenu? openMenu;
    private IntPtr hwnd;
    private bool ready,disposed,stopped,initialized;
    private int? pendingExit;
    private int fontSize,fontZoom,columns=120,rows=32;
    private string modeTail="";
    private string? currentDirectory;
    private readonly HashSet<int> modes=[];
    private readonly Border paneHeader=new(){Visibility=Visibility.Collapsed,Padding=new Thickness(8,2,4,2),BorderThickness=new Thickness(0,0,0,1)};
    private readonly TextBlock paneTitle=new(){VerticalAlignment=VerticalAlignment.Center};
    private readonly Border findBar=new(){Visibility=Visibility.Collapsed,Padding=new Thickness(8),BorderThickness=new Thickness(0,0,0,1)};
    private readonly TextBox findQuery=new(){Name="terminalFindQuery",Width=250,MaxLength=1024,Margin=new Thickness(0,0,6,0)};
    private readonly CheckBox findCase=new(){Content="区分大小写",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,8,0)};
    private readonly TextBlock findResult=new(){VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
    private TextPatternRange? lastMatch;
    private string lastQuery="";
    private bool lastCase;
    private int searchGeneration;
    public event Action? SettingsRequested,Started,ReconnectRequested,Activated;
    internal event Action<string>? ObservedInputForCheck;
    public event Action<string,bool>? UserInputSubmitted;
    public event Action<string>? WindowActionRequested,ObservedOutput;
    public event Action<int>? ProcessExited;
    public bool Stopped=>stopped;
    public bool Running=>session.IsRunning;
    public string? InitializationError{get;private set;}
    internal Guid DiagnosticId {get;}=Guid.NewGuid();
    internal TerminalDiagnosticState DiagnosticSnapshot()=>new(ready,Running,stopped,IsVisible,hwnd!=IntPtr.Zero&&NativeTerminalInput.HasFocus(hwnd),columns,rows,ActualWidth,ActualHeight,scrollbar?.Value??0,scrollbar?.Maximum??0);
    private void RecordDiagnostic(DiagnosticEvent kind,int? bytes=null){if(DiagnosticLog.Current.Recording)DiagnosticLog.Current.Record(kind,DiagnosticId,bytes,DiagnosticSnapshot());}
    internal string DiagnosticState=>$"native=true, initialized={initialized}, ready={ready}, stopped={stopped}, running={Running}, hwnd={hwnd!=0}, size={ActualWidth}x{ActualHeight}, cells={terminal.Columns}x{terminal.Rows}, connectionCells={columns}x{rows}, modes={string.Join(',',modes.Order())}";
    internal double ScrollPositionForCheck=>scrollbar?.Value??0;
    internal double ScrollMaximumForCheck=>scrollbar?.Maximum??0;
    internal bool SearchVisible=>findBar.Visibility==Visibility.Visible;
    internal bool ContextMenuOpenForCheck=>openMenu?.IsOpen==true;
    internal ContextMenu? ContextMenuForCheck=>openMenu;
    internal void ShowContextForCheck()=>ShowTerminalMenu();
    internal void CloseContextForCheck(){if(openMenu!=null)openMenu.IsOpen=false;}
    internal string SurfaceBackgroundForCheck=>((SolidColorBrush)Background).Color.ToString();
    internal (string Background,int FontSize)? StartupSnapshot{get;private set;}
    internal IntPtr NativeHandleForCheck=>hwnd;
    internal int ProcessIdForCheck=>session.ProcessId;
    internal int TransferHelperProcessIdForCheck=>session.TransferHelperProcessId;

    public TerminalPane(string executable,string[] arguments,Action<string> status,string? workingDirectory=null,IReadOnlyDictionary<string,string>? environment=null,bool remote=false,bool codex=false,SessionLogging logging=SessionLogging.FollowGlobal,ServerProfile? appearanceProfile=null,string? rawArguments=null)
    {
        this.executable=executable;this.arguments=arguments;this.rawArguments=rawArguments;this.status=status;this.workingDirectory=workingDirectory??Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);this.environment=environment;this.remote=remote;this.codex=codex;this.logging=logging;this.appearanceProfile=appearanceProfile;
        RowDefinitions.Add(new(){Height=GridLength.Auto});RowDefinitions.Add(new(){Height=GridLength.Auto});RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});RowDefinitions.Add(new(){Height=GridLength.Auto});
        BuildFindBar();SetRow(findBar,1);Children.Add(findBar);SetRow(terminal,2);Children.Add(terminal);ApplySurface();
        var paneRow=new DockPanel();paneHeader.Child=paneRow;var closePane=new Button{Content="×",Padding=new Thickness(5,0,5,0),MinHeight=22,ToolTip="关闭当前窗格"};DockPanel.SetDock(closePane,Dock.Right);paneRow.Children.Add(closePane);paneRow.Children.Add(paneTitle);L10n.Exclude(paneTitle);Children.Add(paneHeader);closePane.Click+=(_,_)=>{Activated?.Invoke();WindowActionRequested?.Invoke("closePane");};
        connection=new(Start,text=>{ObservedInputForCheck?.Invoke(text);bool accepted=QueueInput(text,NativeTerminalInput.InUserInput);if(accepted&&NativeTerminalInput.InUserInput)UserInputSubmitted?.Invoke(text,false);},(r,c)=>{rows=(int)r;columns=(int)c;if(ready&&!disposed&&r>0&&c>0){session.Resize(columns,rows);RecordDiagnostic(DiagnosticEvent.Resize);}},()=>{});
        UiTheme.Changed+=ApplySettings;
        Loaded+=(_,_)=>{if(initialized||disposed)return;initialized=true;try{hwnd=NativeTerminalAutomation.Handle(terminal);scrollbar=FindChild<ScrollBar>(terminal);nativeInput=new(hwnd,HandleNativeMessage,()=>openMenu?.IsOpen==true&&PresentationSource.FromVisual(openMenu) is System.Windows.Interop.HwndSource popup?popup.Handle:IntPtr.Zero,RestoreTerminalFocus);extensions=NativeTerminalExtensions.Attach(terminal);ready=true;if(remote)nativeDrop=new(hwnd,()=>IsVisible&&IsEnabled&&Running&&!disposed&&!stopped&&!uploadPending,paths=>Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,()=>UploadTrzszPaths(paths)));ApplySettings();StartupSnapshot=(Palette()["background"],fontSize);terminal.Connection=connection;InitializeFocus();}catch(Exception e){FailInitialization(e);}};
        IsVisibleChanged+=(_,_)=>{if(IsVisible)QueueFocus(false);};
        session.Output+=bytes=>{try{slots.Wait(cancellation.Token);pending.Enqueue(bytes);WakeOutput();}catch(OperationCanceledException){}};
        session.Failed+=error=>Dispatcher.BeginInvoke(()=>{if(!disposed)status(L10n.T("终端初始化失败：")+error.Message);});
        session.Exited+=code=>{input.Writer.TryComplete();if(!disposed)Dispatcher.BeginInvoke(()=>{if(disposed)return;pendingExit=code;FinishExit();});};
        timer.Tick+=(_,_)=>Flush();
        _=Task.Run(async()=>{try{while(await input.Reader.WaitToReadAsync(cancellation.Token)){var batch=new StringBuilder();while(input.Reader.TryPeek(out var next)&&(batch.Length==0||batch.Length+next.Length<=65536)&&input.Reader.TryRead(out var text))batch.Append(text);if(!session.IsRunning)break;await session.WriteAsync(batch.ToString(),cancellation.Token);Interlocked.Add(ref queuedInputCharacters,-batch.Length);}}catch(Exception e)when(e is OperationCanceledException or ObjectDisposedException or System.Threading.Channels.ChannelClosedException){}catch(Exception e){if(!disposed)_=Dispatcher.BeginInvoke(()=>status(e.Message));}});
    }
    private void Start()
    {
        if(disposed||session.IsRunning||stopped)return;
        try{ApplySettings();session.Start(executable,arguments,workingDirectory,environment,Math.Max(2,terminal.Columns),Math.Max(1,terminal.Rows),transferFilter:remote,rawArguments:rawArguments);status("会话运行中");RecordDiagnostic(DiagnosticEvent.SessionStarted);Started?.Invoke();QueueFocus(false);}
        catch(Exception e){FailInitialization(e);}
    }
    private void FailInitialization(Exception error){stopped=true;InitializationError=error.ToString();status("终端初始化失败："+error.Message);var note=new TextBlock{Text=L10n.T("终端初始化失败：")+error.Message,Margin=new Thickness(20),TextWrapping=TextWrapping.Wrap};note.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush");SetRow(note,1);Children.Add(note);ProcessExited?.Invoke(-1);}
    private Dictionary<string,string> Palette()=>(appearanceProfile?.TabAppearance??SettingsStore.Current.Appearance).Palette(SettingsStore.Current.TerminalIsDark(UiTheme.Dark));
    private void ApplySurface(){var color=(Color)ColorConverter.ConvertFromString(Palette()["background"]);if(Background is not SolidColorBrush brush||brush.Color!=color){var fill=new SolidColorBrush(color);fill.Freeze();Background=fill;terminal.Background=fill;}}
    private void ApplySettings()
    {
        if(disposed)return;ApplySurface();if(!ready)return;var settings=SettingsStore.Current;var palette=Palette();
        fontSize=Math.Clamp((appearanceProfile?.TabFontSize>0?appearanceProfile.TabFontSize:settings.FontSize)+fontZoom,8,40);
        string family=appearanceProfile?.TabFontFamily.Length>0?appearanceProfile.TabFontFamily:settings.FontFamily;
        static uint ColorRef(string value){var c=(Color)ColorConverter.ConvertFromString(value);return (uint)(c.R|(c.G<<8)|(c.B<<16));}
        string[] ansi=["black","red","green","yellow","blue","magenta","cyan","white","brightBlack","brightRed","brightGreen","brightYellow","brightBlue","brightMagenta","brightCyan","brightWhite"];
        string themeKey=family+"|"+fontSize+"|"+settings.CursorStyle+"|"+string.Join("|",palette.OrderBy(p=>p.Key).Select(p=>p.Key+"="+p.Value));
        if(themeKey!=appliedNativeTheme){
        terminal.SetTheme(new Microsoft.Terminal.Wpf.TerminalTheme{DefaultBackground=ColorRef(palette["background"]),DefaultForeground=ColorRef(palette["foreground"]),DefaultSelectionBackground=ColorRef(palette["selectionBackground"]),CursorStyle=settings.CursorStyle switch{TerminalCursor.Bar=>CursorStyle.BlinkingBar,TerminalCursor.Underline=>CursorStyle.BlinkingUnderline,_=>CursorStyle.BlinkingBlock},ColorTable=ansi.Select((name,index)=>ColorRef(palette.TryGetValue(name,out var value)?value:palette[ansi[index%8]])).ToArray()},family,(short)fontSize,((SolidColorBrush)Background).Color);
            appliedNativeTheme=themeKey;
        }
        extensions?.Apply(settings.Highlighting,remote);
        extensions?.Configure();extensions?.ConfigureMouse(settings,codex);
        string cursor="\x1b]12;"+palette["cursor"]+"\x07\x1b[?12"+(settings.CursorBlink?"h":"l");if(cursor!=appliedCursor){connection.Output(cursor);appliedCursor=cursor;}
        if(scrollbar!=null)scrollbar.Visibility=settings.ShowScrollbar?Visibility.Visible:Visibility.Collapsed;
        bool logEnabled=!stopped&&(logging==SessionLogging.Always||logging==SessionLogging.FollowGlobal&&settings.History.Enabled);
        if(!logEnabled||historyPreferences!=settings.History){history?.Dispose();history=null;}
        if(logEnabled&&history==null){historyPreferences=settings.History;history=new(settings.History,message=>{if(!disposed)Dispatcher.BeginInvoke(()=>status(message));});historyIds.Add(history.Id);}
    }
    public void ApplyAppearance(ServerProfile profile){appearanceProfile=profile with{};ApplySettings();}
    private void WakeOutput()
    {
        if(disposed||Interlocked.Exchange(ref outputWakeQueued,1)!=0)return;
        _=Dispatcher.BeginInvoke(DispatcherPriority.Background,()=>{if(!disposed)timer.Start();});
    }
    private void ParkOutput()
    {
        if(!pending.IsEmpty)return;timer.Stop();Interlocked.Exchange(ref outputWakeQueued,0);
        // A producer may have queued data while the previous wake was still owned.
        if(!pending.IsEmpty&&!disposed)WakeOutput();
    }
    private void Flush()
    {
        if(disposed||!ready)return;
        if(pending.IsEmpty){FinishExit();ParkOutput();return;}
        var bytes=ArrayPool<byte>.Shared.Rent(65536+8192);char[]? chars=null;
        try{
            int length=0;while(length<65536&&pending.TryDequeue(out var item)){item.CopyTo(bytes,length);length+=item.Length;slots.Release();}
            if(length>0){
                // Disk logging owns its copy; ordinary output reuses pooled buffers.
                if(history!=null)history.Append(bytes.AsSpan(0,length).ToArray());
                chars=ArrayPool<char>.Shared.Rent(Encoding.UTF8.GetMaxCharCount(length));int count=decoder.GetChars(bytes,0,length,chars,0,false);string text=new(chars,0,count);
                RecordDiagnostic(DiagnosticEvent.Output,length);TrackModes(text);connection.Output(text);ObservedOutput?.Invoke(text);
            }
            FinishExit();
        }finally{ArrayPool<byte>.Shared.Return(bytes,clearArray:true);if(chars!=null)ArrayPool<char>.Shared.Return(chars,clearArray:true);ParkOutput();}
    }
    private void TrackModes(string text){string all=modeTail+text;
        foreach(Match location in Regex.Matches(all,@"\x1b\]7;([^\x07\x1b]{1,8192})(?:\x07|\x1b\\)")){
            if(Uri.TryCreate(location.Groups[1].Value,UriKind.Absolute,out var uri)&&uri.Scheme=="file"){
                string path=Uri.UnescapeDataString(uri.AbsolutePath);if(Regex.IsMatch(path,@"\A[A-Za-z]:/"))path="/"+path;if(path.StartsWith('/')&&!path.Any(char.IsControl))currentDirectory=path;
            }
        }
foreach(Match match in Regex.Matches(all,"\x1b\\[\\?([0-9;]+)([hl])"))foreach(string value in match.Groups[1].Value.Split(';'))if(int.TryParse(value,out int mode)){if(match.Groups[2].Value=="h")modes.Add(mode);else modes.Remove(mode);}modeTail=all.Length>16384?all[^16384..]:all;}
    private bool ApplicationMouse=>modes.Contains(1000)||modes.Contains(1002)||modes.Contains(1003);
    private void FinishExit(){if(disposed||!pending.IsEmpty||pendingExit is not int code)return;pendingExit=null;stopped=true;timer.Stop();history?.Dispose();history=null;connection.Output("\r\n\x1b[90m"+L10n.T(code==0?"会话已结束。":"连接已断开（退出码 ")+ (code==0?"":code+"）。")+"\x1b[0m\r\n");status(code==0?"会话已结束，输出已保留 · Ctrl+D 关闭 · R 重新打开":"连接已断开 · 退出码 "+code+" · Ctrl+D 关闭 · R 重新打开");connection.Output("\x1b[90m"+L10n.T(codex?"按 Ctrl+D 关闭当前窗格。":"按 R/r 重新打开或连接，按 Ctrl+D 关闭当前窗格。")+"\x1b[0m\r\n");RecordDiagnostic(DiagnosticEvent.SessionExited);ProcessExited?.Invoke(code);}
    public void SetPaneChrome(string title,bool active,bool visible){paneTitle.Text=title;paneTitle.SetResourceReference(TextBlock.ForegroundProperty,active?"AccentBrush":"MutedBrush");paneHeader.SetResourceReference(Border.BorderBrushProperty,active?"AccentBrush":"BorderBrush");paneHeader.SetResourceReference(Border.BackgroundProperty,"PanelBrush");paneHeader.Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
    private bool QueueInput(string text,bool userInput=true){if(uploadPending)return false;if(stopped){if(text is "r" or "R")ReconnectRequested?.Invoke();return false;}if(disposed||!session.IsRunning)return false;if(text=="\x03")session.CancelTransfer();int characters=Interlocked.Add(ref queuedInputCharacters,text.Length);if(text.Length>8*1024*1024+64||characters>8*1024*1024+1024||!input.Writer.TryWrite(text)){Interlocked.Add(ref queuedInputCharacters,-text.Length);status("输入队列繁忙，请稍后重试。");return false;}if(userInput&&SettingsStore.Current.ScrollOnInput)Scroll("bottom");RecordDiagnostic(DiagnosticEvent.Input,Encoding.UTF8.GetByteCount(text));return true;}

    public void SendInput(string text)=>QueueInput(text);
    private void SubmitUserControl(string text){if(QueueInput(text))UserInputSubmitted?.Invoke(text,false);}
    public async void Copy(){try{if(ready&&!disposed){string text=extensions?.SelectionText()??terminal.GetSelectedText();if(text.Length>0)await ClipboardAccess.SetText(text);}}catch(Exception e){status(e.Message);}}
    public async void Paste(){try{if(ready&&!disposed)await PasteText(await ClipboardAccess.GetText());}catch(Exception e){status("无法粘贴："+e.Message);}}
    public Task PasteText(string text)=>PasteCore(text,true);
    internal void PasteFromBroadcast(string text)=>_=PasteCore(text,false);
    private Task PasteCore(string text,bool broadcast){string original=text;if(text.Length>8*1024*1024)throw new ArgumentException("单次粘贴最多 8M 个字符，请分段粘贴。");text=text.Replace("\r\n","\r").Replace('\n','\r');if(modes.Contains(2004))text="\x1b[200~"+text.Replace("\x1b[201~","")+"\x1b[201~";extensions?.ClearSelection();bool accepted=QueueInput(text);if(accepted&&broadcast)UserInputSubmitted?.Invoke(original,true);if(broadcast)FocusTerminal();return Task.CompletedTask;}
    public Task<string?> ReadDirectory()=>Task.FromResult(currentDirectory);
    public async Task<string> ReadScreen(){if(!ready||disposed)return "";var text=await NativeTerminalAutomation.Read(hwnd,4*1024*1024);return string.Join('\n',text.Replace("\r\n","\n").Split('\n').Select(line=>line.TrimEnd(' ')));}
    internal Task<string> SelectedTextForCheck()=>Task.FromResult(extensions?.SelectionText()??terminal.GetSelectedText());
    internal Task SelectForCheck(string text)=>NativeTerminalAutomation.Select(hwnd,text);
    internal Task SelectAllForCheck()=>NativeTerminalAutomation.SelectAll(hwnd);
    internal void RenderForCheck(string text)=>connection.Output(text);
    internal void AppendClientDiagnostics(string text){if(!disposed&&ready){connection.Output(text);ObservedOutput?.Invoke(text);}}
    internal Task<JsonElement> ReadOptions()=>Task.FromResult(JsonSerializer.SerializeToElement(new{fontSize,nativeColumns=terminal.Columns,nativeRows=terminal.Rows,cursorStyle=SettingsStore.Current.CursorStyle.ToString().ToLowerInvariant(),cursorBlink=SettingsStore.Current.CursorBlink,background=Palette()["background"]}));
    private static T? FindChild<T>(DependencyObject parent)where T:DependencyObject{if(parent is T match)return match;for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var found=FindChild<T>(VisualTreeHelper.GetChild(parent,i));if(found!=null)return found;}return null;}
    private void Scroll(string action){if(scrollbar==null)return;double value=action switch{"top"=>scrollbar.Minimum,"bottom"=>scrollbar.Maximum,"lineUp"=>scrollbar.Value-1,"lineDown"=>scrollbar.Value+1,"pageUp"=>scrollbar.Value-rows,"pageDown"=>scrollbar.Value+rows,_=>scrollbar.Value};value=Math.Clamp(value,scrollbar.Minimum,scrollbar.Maximum);scrollbar.Value=value;scrollbar.RaiseEvent(new ScrollEventArgs(ScrollEventType.ThumbPosition,value));}
    private void Zoom(int delta){int baseline=appearanceProfile?.TabFontSize>0?appearanceProfile.TabFontSize:SettingsStore.Current.FontSize;fontZoom=delta==0?0:Math.Clamp(fontSize+delta,8,40)-baseline;ApplySettings();}
    internal static string? KeyAction(int key,bool ctrl,bool shift,bool alt,AppSettings settings)
    {
        if(ctrl&&!alt){if(key==0xBC||shift&&key==0x50)return "settings";if(key==0x09)return shift?"previousTab":"nextTab";if(shift&&key==0x53)return "sidebar";if(shift&&key==0x57)return "closeTab";if(shift&&key==0x46)return "find";if(shift&&key==0x51)return "closePane";if(shift&&key==0x42)return "broadcast";if(shift&&key==0x21)return "moveTabLeft";if(shift&&key==0x22)return "moveTabRight";if(key==0x54)return "newLocal";if(key==0x4E)return "newSsh";
            if(settings.WindowsClipboardShortcuts&&key==0x43)return shift?"interrupt":"copy";if(settings.WindowsClipboardShortcuts&&key==0x56)return shift?"literalPaste":"paste";
            if(settings.ClipboardShortcuts&&!shift&&key==0x2D)return "copy";if(shift&&settings.CtrlShiftShortcuts){if(key==0x43)return "copy";if(key==0x56)return "paste";if(key==0x41)return "selectAll";}
            if(settings.ZoomShortcuts){if(key is 0xBB or 0x6B)return "zoomIn";if(key is 0xBD or 0x6D)return "zoomOut";if(key is 0x30 or 0x60)return "zoomReset";}}
        if(ctrl&&shift&&alt&&key==0x56)return "splitColumns";if(ctrl&&shift&&alt&&key==0x48)return "splitRows";
        if(!ctrl&&alt){if(key==0x0D)return "fullscreen";if(key==0x71)return "newLocal";}
        if(key==0x5D||shift&&!ctrl&&!alt&&key==0x79)return "menu";
        if(settings.ClipboardShortcuts&&shift&&!ctrl&&!alt&&key==0x2D)return "paste";
        bool scroll=settings.ScrollModifier switch{ScrollModifier.Shift=>shift&&!ctrl&&!alt,ScrollModifier.Alt=>alt&&!ctrl&&!shift,ScrollModifier.Control=>ctrl&&!shift&&!alt,_=>false};
        return scroll?key switch{0x26=>"lineUp",0x28=>"lineDown",0x21=>"pageUp",0x22=>"pageDown",0x24=>"top",0x23=>"bottom",_=>null}:null;
    }
    private bool HandleNativeMessage(uint message,IntPtr w,IntPtr l)
    {
        if(disposed)return false;if(message is 0x7 or 0x8)RecordDiagnostic(message==0x7?DiagnosticEvent.Focus:DiagnosticEvent.Blur);if(message is 0x20A or 0x20E)RecordDiagnostic(DiagnosticEvent.Scroll);if(message==0x7)Activated?.Invoke();var settings=SettingsStore.Current;bool ctrl=NativeTerminalInput.Down(0x11),shift=NativeTerminalInput.Down(0x10),alt=NativeTerminalInput.Down(0x12);
        if(stopped&&message==0x100&&w.ToInt32()==0x44&&ctrl&&!shift&&!alt){if((l.ToInt64()&(1L<<30))==0)Dispatcher.BeginInvoke(()=>{if(stopped&&!disposed)WindowActionRequested?.Invoke("closeEndedPane");});return true;}
        if(stopped&&message==0x100&&w.ToInt32()==0x52&&!ctrl&&!alt&&!IsProtectedFocus(Keyboard.FocusedElement)){if((l.ToInt64()&(1L<<30))==0&&IsVisible&&IsActivePane?.Invoke()!=false&&Window.GetWindow(this)?.IsActive==true)Dispatcher.BeginInvoke(()=>{if(stopped&&!disposed&&IsActivePane?.Invoke()!=false)ReconnectRequested?.Invoke();});return true;}
        if(message is 0x100 or 0x104){string? action=KeyAction(w.ToInt32(),ctrl,shift,alt,settings);if(w.ToInt32()==0xBC)DesktopInput.Trace?.Invoke($"NATIVE COMMA ctrl={ctrl}, shift={shift}, alt={alt}, action={action}");if(action==null){if(ctrl&&!shift&&!alt&&w.ToInt32()==0x43)session.CancelTransfer();return false;}Dispatcher.BeginInvoke(()=>RunAction(action));return true;}
        // MyTerm owns the entire configured right-click gesture. The upstream
        // control otherwise copies/pastes on DOWN, before our action on UP.
        if(message is 0x204 or 0x206){Dispatcher.BeginInvoke(()=>{if(settings.RightClick==RightClickAction.Paste&&!shift)Paste();else if(settings.RightClick==RightClickAction.Enter&&!shift)QueueInput("\r");else ShowTerminalMenu();});return true;}
        if(message==0x205)return true;
        if(message==0x7B){if(l.ToInt64()==-1)Dispatcher.BeginInvoke(()=>ShowTerminalMenu(true));return true;}
        if(message==0x208&&(!ApplicationMouse||shift)){if(ctrl)return true;Dispatcher.BeginInvoke(()=>{if(shift)Copy();else if(settings.MiddleClickPaste)Paste();});return true;}
        if(message==0x202&&settings.CopyOnSelect&&(extensions?.CanCopyOnRelease()??(!ApplicationMouse||shift)))Dispatcher.BeginInvoke(Copy);
        if(message==0x20A&&!shift&&!alt){if(extensions?.Wheel(w,l)==true)return true;if(ctrl){int delta=(short)((w.ToInt64()>>16)&0xffff);Dispatcher.BeginInvoke(()=>Scroll(delta>0?"lineUp":"lineDown"));return true;}}
        return false;
    }
    private async void RunAction(string action)
    {
        try{switch(action){case "copy":Copy();break;case "paste":Paste();break;case "interrupt":SubmitUserControl("\x03");break;case "literalPaste":SubmitUserControl("\x16");break;case "settings":SettingsRequested?.Invoke();break;case "find":Find();break;case "menu":ShowTerminalMenu(true);break;case "zoomIn":Zoom(1);break;case "zoomOut":Zoom(-1);break;case "zoomReset":Zoom(0);break;case "top":case "bottom":case "lineUp":case "lineDown":case "pageUp":case "pageDown":Scroll(action);break;case "selectAll":await NativeTerminalAutomation.SelectAll(hwnd);break;default:WindowActionRequested?.Invoke(action);break;}}catch(Exception e){status(e.Message);}
    }
    private void BuildFindBar()
    {
        findBar.SetResourceReference(Border.BackgroundProperty,"PanelBrush");findBar.SetResourceReference(Border.BorderBrushProperty,"BorderBrush");var controls=new WrapPanel();findBar.Child=controls;controls.Children.Add(findQuery);controls.Children.Add(findCase);
        void Button(string text,Action action){var button=new Button{Content=text,Margin=new Thickness(2,0,2,0),Padding=new Thickness(8,2,8,2)};button.Click+=(_,_)=>action();controls.Children.Add(button);}
        Button("上一个匹配",()=>_=FindText(findQuery.Text,true));Button("下一个匹配",()=>_=FindText(findQuery.Text));Button("关闭查找",CloseFind);controls.Children.Add(findResult);
        findQuery.TextChanged+=(_,_)=>{searchGeneration++;searchTimer.Stop();searchTimer.Start();};searchTimer.Tick+=(_,_)=>{searchTimer.Stop();_=FindText(findQuery.Text,false,true);};findCase.Click+=(_,_)=>_=FindText(findQuery.Text,false,true);
        findBar.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){CloseFind();e.Handled=true;}else if(e.Key==Key.Enter){_=FindText(findQuery.Text,Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));e.Handled=true;}};
    }
    public void Find(){if(!ready||disposed)return;findBar.Visibility=Visibility.Visible;findBar.UpdateLayout();Keyboard.Focus(findQuery);findQuery.SelectAll();}
    internal void CloseFind(){searchGeneration++;searchTimer.Stop();if(ready&&!disposed)extensions?.Find("",false,false,true);lastQuery="";findBar.Visibility=Visibility.Collapsed;FocusTerminal();}
    internal async Task<bool> FindText(string query,bool previous=false,bool incremental=false,bool? matchCase=null)
    {
        if(!ready||disposed||query.Length==0){if(ready&&!disposed&&extensions!=null)extensions.Find("",false,false,true);findResult.Text="";return false;}bool sensitive=matchCase??findCase.IsChecked==true;int generation=searchGeneration;IntPtr handle=hwnd;
        await searchGate.WaitAsync(cancellation.Token);
        try{
            if(extensions!=null){
                var found=extensions.Find(query,previous,sensitive,incremental||query!=lastQuery||sensitive!=lastCase);lastQuery=query;lastCase=sensitive;
                if(found.Count==0)findResult.Text=L10n.T("未找到匹配");else L10n.SetUserText(findResult,"匹配 {0}/{1}",found.Current+1,found.Count);
                return found.Count>0;
            }
            int matchLine=0;
            var match=await NativeTerminalAutomation.Run(()=>{
                if(generation!=Volatile.Read(ref searchGeneration))return null;
                var element=AutomationElement.FromHandle(handle);
                var pattern=(TextPattern)element.GetCurrentPattern(TextPattern.Pattern);
                var document=pattern.DocumentRange;
                var range=pattern.DocumentRange;
                bool continuing=!incremental&&query==lastQuery&&sensitive==lastCase&&lastMatch!=null;
                if(continuing)range.MoveEndpointByRange(previous?TextPatternRangeEndpoint.End:TextPatternRangeEndpoint.Start,lastMatch!,previous?TextPatternRangeEndpoint.Start:TextPatternRangeEndpoint.End);
                TextPatternRange? Match(TextPatternRange area){
                    var content=area.GetText(4*1024*1024);var comparison=sensitive?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
                    int index=previous?content.LastIndexOf(query,comparison):content.IndexOf(query,comparison);
                    return index<0?null:area.FindText(content.Substring(index,query.Length),previous,false);
                }
                var found=Match(range)??(continuing?Match(document):null);
                if(found!=null){
                    found.Select();var prefix=pattern.DocumentRange;prefix.MoveEndpointByRange(TextPatternRangeEndpoint.End,found,TextPatternRangeEndpoint.Start);matchLine=prefix.GetText(4*1024*1024).Count(c=>c=='\n');
                }
                return found;
            }).WaitAsync(TimeSpan.FromSeconds(5));
            if(disposed||generation!=searchGeneration)return false;
            lastMatch=match;lastQuery=query;lastCase=sensitive;
            if(match!=null&&scrollbar!=null&&(matchLine<scrollbar.Value||matchLine>=scrollbar.Value+rows)){double value=Math.Clamp(matchLine,scrollbar.Minimum,scrollbar.Maximum);scrollbar.Value=value;scrollbar.RaiseEvent(new ScrollEventArgs(ScrollEventType.ThumbPosition,value));}
            findResult.Text=match==null?L10n.T("未找到匹配"):"";return match!=null;
        }catch(Exception e)when(e is ElementNotAvailableException or System.Runtime.InteropServices.COMException or TimeoutException){lastMatch=null;findResult.Text=L10n.T("终端查找暂不可用，请重试。");return false;}
        finally{searchGate.Release();}
    }
    private void ShowTerminalMenu(bool keyboard=false)
    {
        if(openMenu?.IsOpen==true)return;
        // Keep the popup outside the terminal wrapper's bubbling GotFocus route.
        var menu=new ContextMenu{PlacementTarget=this,Placement=keyboard?PlacementMode.RelativePoint:PlacementMode.MousePoint,HorizontalOffset=keyboard?12:0,VerticalOffset=keyboard?12:0};openMenu=menu;void Add(string title,Action action){var item=new MenuItem{Header=L10n.T(title)};item.Click+=(_,_)=>action();menu.Items.Add(item);}
        Add("复制",Copy);Add("粘贴",Paste);Add("全选",()=>RunAction("selectAll"));Add("查找终端内容…",Find);
        if(remote){Add("trzsz 上传文件…",()=>UploadTrzsz());Add("trzsz 上传文件夹…",()=>UploadTrzsz(true));Add("trzsz 使用说明…",()=>ManagementActions.Text(Window.GetWindow(this),L10n.T("trzsz 使用说明"),L10n.T("远端须安装 trzsz：提供 trz 和 tsz 命令，并加入远端 PATH。\n\n上传：将本机文件或文件夹拖入 SSH 终端，确认空闲 Shell 后上传至当前目录；也可在远端输入 trz 选择文件，或使用右键上传。上传文件夹使用 trz -d。\n\n下载：在远端输入 tsz 文件名（目录用 tsz -d 目录），然后选择本机保存目录。\n\n取消文件选择不会传输文件；返回终端后可继续输入。MyTerm 自动启用 trzsz 客户端，多级 SSH 跳转同样适用。\n\nrz/sz 是另一种协议，当前 Windows 接入不支持。安装与排障：https://trzsz.github.io/"),760,540).ShowDialog());}
        Add("导出终端输出…",async()=>{try{var picker=new Microsoft.Win32.SaveFileDialog{Title=L10n.T("导出终端输出"),Filter="Text (*.txt)|*.txt",FileName="terminal-output.txt"};if(picker.ShowDialog(Window.GetWindow(this))==true)File.WriteAllText(picker.FileName,await ReadScreen(),new UTF8Encoding(false));}catch(Exception e){status(e.Message);}});
        Add("设置…",()=>SettingsRequested?.Invoke());menu.AddHandler(Keyboard.PreviewKeyDownEvent,new KeyEventHandler((_,e)=>{if(e.Key==Key.Escape){e.Handled=true;menu.IsOpen=false;}}),true);menu.Closed+=(_,_)=>QueueFocus(false);menu.IsOpen=true;
    }
    public void UploadTrzsz(bool directory=false)
    {
        if(!remote||stopped||disposed||uploadPending)return;
        string[] paths;
        if(directory){var picker=new Microsoft.Win32.OpenFolderDialog{Title=L10n.T("trzsz 上传文件夹"),InitialDirectory=workingDirectory};if(picker.ShowDialog(Window.GetWindow(this))!=true)return;paths=[picker.FolderName];}
        else{var picker=new Microsoft.Win32.OpenFileDialog{Title=L10n.T("trzsz 上传文件"),Multiselect=true,InitialDirectory=workingDirectory,RestoreDirectory=true};if(picker.ShowDialog(Window.GetWindow(this))!=true)return;paths=picker.FileNames;}
        UploadTrzszPaths(paths);
    }
    private async void UploadTrzszPaths(string[] paths)
    {
        if(!remote||stopped||disposed||uploadPending)return;uploadPending=true;
        try{
            paths=paths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(paths.Length is 0 or >1000||paths.Any(p=>p.Length<3||!char.IsAsciiLetter(p[0])||p[1]!=':'||p[2]!='\\'||p.Contains('"')||p.Any(char.IsControl)||(!File.Exists(p)&&!Directory.Exists(p))))throw new IOException("请选择本机磁盘中有效的文件或文件夹；不支持网络路径或虚拟附件。");
            string payload=string.Join(' ',paths.Select(path=>"\""+path+"\""))+" ";
            if(Encoding.UTF8.GetByteCount(payload)>24000)throw new IOException("文件路径总长度过大，请分批上传。");
            var owner=Window.GetWindow(this);if(owner==null)return;owner.Activate();Activated?.Invoke();FocusTerminal();
            if(AppDialog.Show(owner,"请确认 SSH 已停在空的 Shell 提示符。此操作将清除未提交输入，并运行远端 trz。","trzsz 上传",MessageBoxButton.OKCancel,MessageBoxImage.Information)!=MessageBoxResult.OK)return;
            // Keep typing out of trzsz's short drag-detection buffer.
            for(int i=0;i<50&&Volatile.Read(ref queuedInputCharacters)>0;i++)await Task.Delay(20,cancellation.Token);
            if(Volatile.Read(ref queuedInputCharacters)>0)throw new IOException("输入队列仍繁忙，请稍后重新上传。");
            await session.WriteAsync(payload,cancellation.Token);await Task.Delay(800,cancellation.Token);
        }catch(OperationCanceledException){}catch(Exception e){status(e.Message);}
        finally{uploadPending=false;if(!disposed)FocusTerminal();}
    }
    public void Dispose(){if(disposed)return;codexBar?.Dispose();RecordDiagnostic(DiagnosticEvent.SessionClosed);disposed=true;DisposeFocus();if(openMenu!=null)openMenu.IsOpen=false;timer.Stop();searchTimer.Stop();UiTheme.Changed-=ApplySettings;cancellation.Cancel();input.Writer.TryComplete();nativeDrop?.Dispose();nativeInput?.Dispose();extensions?.Detach();connection.Detach();history?.Dispose();session.Dispose();FindChild<HwndHost>(terminal)?.Dispose();}
}
