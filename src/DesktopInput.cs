using System.Windows.Automation.Text;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Automation;
namespace MyTerm.Windows;

// Only used by the isolated --smoke-test --interactive-ui acceptance runner.
// All input goes through the Windows input queue, never control event handlers.
internal static class DesktopInput
{
    internal static Action<string>? Trace;
    [StructLayout(LayoutKind.Sequential)] private struct Mouse { public int x,y;public uint data,flags,time;public UIntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] private struct Key { public ushort vk,scan;public uint flags,time;public UIntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] private struct Payload { [FieldOffset(0)] public Mouse mouse;[FieldOffset(0)] public Key key; }
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint type;public Payload payload; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int x,y; }
    [DllImport("user32.dll",SetLastError=true)] private static extern uint SendInput(uint count,Input[] inputs,int size);
    [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code,uint mapType);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool GetPhysicalCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool SetPhysicalCursorPos(int x,int y);
    [DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    internal static async Task Activate(Window window){var hwnd=new WindowInteropHelper(window).Handle;SetForegroundWindow(hwnd);await Task.Run(()=>AutomationElement.FromHandle(hwnd).SetFocus());await Task.Delay(200);Own(GetForegroundWindow());}
    internal static async Task Minimize(Window window){var hwnd=new WindowInteropHelper(window).Handle;Own(hwnd);await Task.Run(()=>((WindowPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(WindowPattern.Pattern)).SetWindowVisualState(WindowVisualState.Minimized));await Task.Delay(140);}
    internal static async Task Reveal(Window window,FrameworkElement target,string scrollName="profileScroll")
    {
        var hwnd=new WindowInteropHelper(window).Handle;Own(hwnd);string controlName=target.Name;
        await Task.Run(()=>{
            var root=AutomationElement.FromHandle(hwnd);
            var scroller=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,scrollName));
            var scroll=(ScrollPattern)scroller.GetCurrentPattern(ScrollPattern.Pattern);
            for(int percent=0;percent<=100;percent+=4){
                if(scroll.Current.VerticallyScrollable)scroll.SetScrollPercent(ScrollPattern.NoScroll,percent);Thread.Sleep(30);
                var item=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,controlName));
                if(item!=null&&!item.Current.IsOffscreen){var b=item.Current.BoundingRectangle;var v=scroller.Current.BoundingRectangle;if(b.Top>=v.Top+2&&b.Bottom<=v.Bottom-2)return;}
            }
            throw new Exception("Cannot reveal profile control: "+controlName);
        });await Task.Delay(100);
    }
    internal static async Task Expand(Window window,string name)
    {
        var hwnd=new WindowInteropHelper(window).Handle;Own(hwnd);
        await Task.Run(()=>{var root=AutomationElement.FromHandle(hwnd);var item=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,name));((ExpandCollapsePattern)item.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand();});await Task.Delay(120);
    }
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder text,int size);
    [DllImport("user32.dll",SetLastError=true)] private static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32.dll")] private static extern bool SwitchDesktop(IntPtr desktop);
    internal static void RequireDesktop()
    {
        var desktop=OpenInputDesktop(0,false,0x100);
        if(desktop==IntPtr.Zero)throw new Exception("BLOCKED: no interactive input desktop");
        try{if(!SwitchDesktop(desktop))throw new Exception("BLOCKED: desktop is locked or unavailable");}finally{CloseDesktop(desktop);}
    }
    private static System.Diagnostics.Process? transferProcess,fileDragProcess;
    internal static void AllowTransferHelper(int pid){var p=System.Diagnostics.Process.GetProcessById(pid);if(!string.Equals(p.MainModule?.FileName,TrzszSupport.Executable,StringComparison.OrdinalIgnoreCase))throw new Exception("Unexpected transfer helper");transferProcess?.Dispose();transferProcess=p;}
    internal static void ClearTransferHelper(){transferProcess?.Dispose();transferProcess=null;}
    internal static bool OwnsForeground{get{GetWindowThreadProcessId(GetForegroundWindow(),out uint pid);return pid==(uint)Environment.ProcessId;}}
    internal static bool ForegroundIs(Window window)=>GetForegroundWindow()==new WindowInteropHelper(window).Handle;
    private static void Own(IntPtr hwnd){GetWindowThreadProcessId(hwnd,out uint pid);if(pid!=(uint)Environment.ProcessId&&!(transferProcess!=null&&!transferProcess.HasExited&&pid==(uint)transferProcess.Id)&&!(fileDragProcess!=null&&!fileDragProcess.HasExited&&pid==(uint)fileDragProcess.Id))throw new Exception("Input aborted: window is not owned by isolated test process; actual PID="+pid+", expected PID="+Environment.ProcessId);}
    private delegate bool WindowVisitor(IntPtr hwnd,IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor visitor,IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    internal static async Task<bool> TransferPicker(string? path,bool appOwned=false)
    {
        AutomationElement? folderConfirm=null;
        bool found=await Task.Run(()=>{
            int pid=appOwned?Environment.ProcessId:(transferProcess??throw new Exception("No owned transfer helper")).Id;
            var handles=new List<IntPtr>();EnumWindows((hwnd,_)=>{GetWindowThreadProcessId(hwnd,out uint owner);if(owner==pid&&IsWindowVisible(hwnd)){var name=new System.Text.StringBuilder(100);GetClassName(hwnd,name,100);if(name.ToString()=="#32770")handles.Add(hwnd);}return true;},IntPtr.Zero);
            var windows=handles.Select(AutomationElement.FromHandle);
            foreach(var w in windows){
                if(w.Current.IsOffscreen||w.Current.ClassName!="#32770")continue;
                Own(new IntPtr(w.Current.NativeWindowHandle));SetForegroundWindow(new IntPtr(w.Current.NativeWindowHandle));
                if(path==null)return true;
                var edits=w.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
                var edit=edits.Cast<AutomationElement>().FirstOrDefault(e=>!e.Current.IsOffscreen&&e.Current.IsEnabled&&(e.Current.AutomationId=="1148"||e.Current.AutomationId=="1001"||e.Current.AutomationId=="1152"));
                if(edit==null)return false;if(edit.Current.AutomationId=="1152")folderConfirm=w.FindFirst(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"1"),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button)));edit.SetFocus();return true;
            }return false;
        });
        if(!found)return false;
        if(path==null){await Keys(0x1B);return true;}
        await Keys(0x11,0x41);await Text(path);await Keys(0x0D);if(folderConfirm!=null){await Task.Delay(200);await Task.Run(()=>folderConfirm.SetFocus());await Keys(0x20);}Trace?.Invoke("native picker confirmed through real keyboard");return true;
    }
    private static void Send(params Input[] input){Own(GetForegroundWindow());for(int i=0;i<input.Length;i++){if(input[i].type==0)input[i].payload.mouse.extra=new UIntPtr(PointerOriginTrace.Marker);else if(input[i].type==1)input[i].payload.key.extra=new UIntPtr(PointerOriginTrace.Marker);}if(SendInput((uint)input.Length,input,Marshal.SizeOf<Input>())!=input.Length)throw new Win32Exception(Marshal.GetLastWin32Error(),"Windows input injection failed");}
    private static Task PhysicalThread(Action action)=>Task.Factory.StartNew(()=>{
        var previous=SetThreadDpiAwarenessContext(new IntPtr(-4));if(previous==IntPtr.Zero)throw new Exception("Cannot establish physical input coordinates");
        try{action();}finally{SetThreadDpiAwarenessContext(previous);}
    },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
    private static Input PointerMove(System.Windows.Point p)=>new(){payload=new Payload{mouse=new Mouse{
        x=(int)Math.Round((p.X-GetSystemMetrics(76))*65535/Math.Max(1,GetSystemMetrics(78)-1)),
        y=(int)Math.Round((p.Y-GetSystemMetrics(77))*65535/Math.Max(1,GetSystemMetrics(79)-1)),flags=0xC001}}};
    private static void PositionPointer(System.Windows.Point p)
    {
        Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)p.X,y=(int)p.Y}));
        if(!SetPhysicalCursorPos((int)p.X,(int)p.Y))throw new Exception("Physical cursor positioning failed");
        GetPhysicalCursorPos(out var positioned);var move=PointerMove(p);
        Trace?.Invoke($"POINTER requested={p} set={positioned.x},{positioned.y} metrics={GetSystemMetrics(76)},{GetSystemMetrics(77)},{GetSystemMetrics(78)},{GetSystemMetrics(79)} packet=absolute-synchronized");
        Send(move);Thread.Sleep(40);
        if(!GetPhysicalCursorPos(out var actual)||Math.Abs(actual.x-p.X)>3||Math.Abs(actual.y-p.Y)>3){PointerOriginTrace.Current?.Dump();throw new Exception($"Physical pointer failed to reach intended input target: expected={p} actual={actual.x},{actual.y}");}
    }
    private static Task PointerClick(System.Windows.Point p,uint down,uint up,int count=1,Func<bool>? pressed=null,IntPtr owner=default)=>PhysicalThread(()=>{
        PositionPointer(p);
        for(int i=0;i<count;i++){
            if(owner!=IntPtr.Zero&&GetForegroundWindow()!=owner)throw new Exception("Expected click window lost foreground before press");
            bool held=false;
            try{
                Send(PointerMove(p),new Input{payload=new Payload{mouse=new Mouse{flags=down}}});held=true;
                Thread.Sleep(60); // Let the actual control capture its down before sending up.
                if(pressed!=null){bool acknowledged=pressed();for(int attempt=0;!acknowledged&&attempt<40;attempt++){Thread.Sleep(20);acknowledged=pressed();}if(!acknowledged){PointerOriginTrace.Current?.Dump();throw new Exception("Visible button did not acknowledge physical mouse down");}}
                PositionPointer(p);
                if(owner!=IntPtr.Zero&&GetForegroundWindow()!=owner)throw new Exception("Expected click window lost foreground before release");
                Send(PointerMove(p),new Input{payload=new Payload{mouse=new Mouse{flags=up}}});held=false;
            }finally{if(held){var release=new[]{new Input{payload=new Payload{mouse=new Mouse{flags=up}}}};SendInput(1,release,Marshal.SizeOf<Input>());}}
            if(i+1<count)Thread.Sleep(70);
        }
    });
    internal static async Task Click(FrameworkElement target,bool right=false,bool physical=false)
    {
        await target.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.Render);
        if(!target.IsVisible||target.ActualWidth<1||target.ActualHeight<1)throw new Exception("Cannot click hidden control: "+target.Name);
        var p=target.PointToScreen(new System.Windows.Point(Math.Min(target.ActualWidth/2,70),target.ActualHeight/2));
        if(!physical&&(Environment.GetCommandLineArgs().Contains("--uia-input")||Environment.GetCommandLineArgs().Contains("--ssh-integration"))){
            Own(GetForegroundWindow());
            var terminalHandle=target is TerminalPane pane?pane.NativeHandleForCheck:IntPtr.Zero;
            string targetName=target.GetType().Name+"/"+target.Name;
            string automationId=AutomationProperties.GetAutomationId(target);if(automationId.Length==0)automationId=target.Name;var ownerWindow=Window.GetWindow(target);var ownerHandle=ownerWindow==null?IntPtr.Zero:new WindowInteropHelper(ownerWindow).Handle;
            bool invoked=await Task.Run(()=>{
                var element=terminalHandle!=IntPtr.Zero?AutomationElement.FromHandle(terminalHandle):automationId.Length>0&&ownerHandle!=IntPtr.Zero?AutomationElement.FromHandle(ownerHandle).FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,automationId)):null;
                element??=AutomationElement.FromPoint(p);
                if(element.Current.ProcessId!=Environment.ProcessId)throw new Exception("UIA target is outside test process");
                for(int i=0;i<12&&element!=null;i++,element=TreeWalker.ControlViewWalker.GetParent(element)){
                    if(element.Current.ProcessId!=Environment.ProcessId)break;
                    if(terminalHandle!=IntPtr.Zero||right&&element.Current.IsKeyboardFocusable&&(element.Current.ControlType==ControlType.TabItem||element.Current.ControlType==ControlType.ListItem||element.Current.ControlType==ControlType.List)){element.SetFocus();return true;}
                    if(!right&&element.Current.IsKeyboardFocusable&&element.Current.ControlType==ControlType.Edit){element.SetFocus();return true;}
                    if(right)continue;
                    if(element.TryGetCurrentPattern(InvokePattern.Pattern,out var invoke)){((InvokePattern)invoke).Invoke();return true;}
                    if(element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var expand)){var pattern=(ExpandCollapsePattern)expand;if(target is System.Windows.Controls.Primitives.ToggleButton&&pattern.Current.ExpandCollapseState==ExpandCollapseState.Expanded)pattern.Collapse();else pattern.Expand();return true;}
                    if(element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var select)){((SelectionItemPattern)select).Select();return true;}
                    if(element.TryGetCurrentPattern(TogglePattern.Pattern,out var toggle)){((TogglePattern)toggle).Toggle();return true;}
                }
                return false;
            });
            if(invoked){
            if(right){if(terminalHandle!=IntPtr.Zero)await Keys(0x10,0x79);else await Keys(0x5D);}
            await Task.Delay(140);if(terminalHandle!=IntPtr.Zero&&!right&&!NativeTerminalInput.HasFocus(terminalHandle))throw new Exception("UIA did not focus the requested native terminal");Trace?.Invoke($"UIA {target.GetType().Name}/{target.Name} context={right}");return;
            }
            Trace?.Invoke("UIA has no action for "+targetName+"; using owned real mouse input");
        }
        p=target.PointToScreen(new System.Windows.Point(Math.Min(target.ActualWidth/2,70),target.ActualHeight/2));
        Trace?.Invoke($"CLICK {target.GetType().Name}/{target.Name} right={right} at {p.X},{p.Y}");
        var owner=Window.GetWindow(target);var physicalOwnerHandle=owner==null?IntPtr.Zero:new WindowInteropHelper(owner).Handle;
        var button=!right?target as System.Windows.Controls.Primitives.ButtonBase:null;
        Func<bool>? pressed=button?.ClickMode==System.Windows.Controls.ClickMode.Release?()=>button.Dispatcher.Invoke(()=>{bool value=button.IsPressed;if(!value)Trace?.Invoke($"BUTTON-DOWN pending name={button.Name} loaded={button.IsLoaded} enabled={button.IsEnabled} over={button.IsMouseOver} captured={button.IsMouseCaptured} left={System.Windows.Input.Mouse.LeftButton} relative={System.Windows.Input.Mouse.GetPosition(button)} bounds={button.PointToScreen(new System.Windows.Point())}/{button.ActualWidth}x{button.ActualHeight}");return value;}):null;
        await PointerClick(p,right?8u:2u,right?16u:4u,pressed:pressed,owner:pressed==null?IntPtr.Zero:physicalOwnerHandle);
        await Task.Delay(140);
        GetPhysicalCursorPos(out var after);Trace?.Invoke($"RELEASE physical={after.x},{after.y} captured={System.Windows.Input.Mouse.Captured?.GetType().Name} target-over={target.IsMouseOver} loaded={target.IsLoaded} source={PresentationSource.FromVisual(target)!=null} selected={(target is System.Windows.Controls.ListBoxItem row?row.IsSelected:null)}");
    }
    internal static async Task Menu(System.Windows.Controls.Menu menu,int top,System.Windows.Controls.MenuItem command)
    {
        var path=new List<System.Windows.Controls.MenuItem>();for(System.Windows.DependencyObject? current=command;current is System.Windows.Controls.MenuItem item;current=System.Windows.LogicalTreeHelper.GetParent(current))path.Add(item);
        path.Reverse();if(path.Count==0||!ReferenceEquals(path[0],menu.Items[top]))throw new Exception("Menu command is outside expected category");
        await Keys(0x1B);foreach(var item in path)await Click(item);
    }
    internal static async Task Drag(FrameworkElement source,FrameworkElement destination)
    {
        if(!source.IsVisible||!destination.IsVisible)throw new Exception("Drag requires visible source and target");
        var from=source.PointToScreen(new System.Windows.Point(Math.Min(65,source.ActualWidth/2),source.ActualHeight/2));
        var to=destination.PointToScreen(new System.Windows.Point(Math.Min(65,destination.ActualWidth/2),destination.ActualHeight/2));
        await DragPoints(from,to);
    }
    private delegate IntPtr StressSubclass(IntPtr hwnd,uint message,IntPtr w,IntPtr l,UIntPtr id,UIntPtr data);
    [DllImport("comctl32.dll")]private static extern bool SetWindowSubclass(IntPtr hwnd,StressSubclass callback,UIntPtr id,UIntPtr data);
    [DllImport("comctl32.dll")]private static extern bool RemoveWindowSubclass(IntPtr hwnd,StressSubclass callback,UIntPtr id);
    [DllImport("comctl32.dll")]private static extern IntPtr DefSubclassProc(IntPtr hwnd,uint message,IntPtr w,IntPtr l);
    internal static async Task DelayedDoubleClickNativeText(TerminalPane pane,string text)
    {
        var bounds=await NativeTerminalAutomation.Run(()=>{var pattern=(TextPattern)AutomationElement.FromHandle(pane.NativeHandleForCheck).GetCurrentPattern(TextPattern.Pattern);return pattern.DocumentRange.FindText(text,false,false)!.GetBoundingRectangles()[0];});
        var point=new System.Windows.Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2);bool delayed=false;const uint id=0x4d5444;
        StressSubclass callback=(hwnd,message,w,l,_,_)=>{var result=DefSubclassProc(hwnd,message,w,l);if(message==0x202&&!delayed){delayed=true;Thread.Sleep(800);}return result;};
        if(!SetWindowSubclass(pane.NativeHandleForCheck,callback,(UIntPtr)id,UIntPtr.Zero))throw new Exception("Cannot install isolated UI-delay fixture");
        try{await PhysicalThread(()=>{PositionPointer(point);Send(new Input{payload=new Payload{mouse=new Mouse{flags=2}}},new Input{payload=new Payload{mouse=new Mouse{flags=4}}},new Input{payload=new Payload{mouse=new Mouse{flags=2}}},new Input{payload=new Payload{mouse=new Mouse{flags=4}}});});await Task.Delay(1200);if(!delayed)throw new Exception("Controlled real mouse-up delay did not occur");}
        finally{RemoveWindowSubclass(pane.NativeHandleForCheck,callback,(UIntPtr)id);GC.KeepAlive(callback);}
    }
    internal static async Task ClickNativeText(TerminalPane pane,string text,int count=1,int? characterOffset=null)
    {
        var rects=await NativeTerminalAutomation.Run(()=>{var pattern=(TextPattern)AutomationElement.FromHandle(pane.NativeHandleForCheck).GetCurrentPattern(TextPattern.Pattern);var range=pattern.DocumentRange.FindText(text,false,false)??throw new Exception("Native click text missing");if(characterOffset is int offset){range.MoveEndpointByUnit(TextPatternRangeEndpoint.End,TextUnit.Character,offset+1-text.Length);range.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,offset);}return range.GetBoundingRectangles();});
        if(rects.Length==0)throw new Exception("Native click text is not visible");var rect=rects[0];double px=rect.Left+rect.Width/(characterOffset.HasValue?4:2),py=rect.Top+rect.Height/2;Trace?.Invoke($"NATIVE-TARGET point={px},{py} visible-bounds={rect}");Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)px,y=(int)py}));
        await PointerClick(new System.Windows.Point(px,py),2,4,count);await Task.Delay(160);
    }
    internal static async Task SelectNativeText(TerminalPane pane,string text,int preClicks=0,bool reverse=false,Func<Task>? whileHeld=null)
    {
        var hwnd=pane.NativeHandleForCheck;
        var bounds=await NativeTerminalAutomation.Run(()=>{var pattern=(TextPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(TextPattern.Pattern);var range=pattern.DocumentRange.FindText(text,false,false)??throw new Exception("Visible selection text is missing");return range.GetBoundingRectangles();});
        if(bounds.Length!=1||bounds[0].Width<text.Length)throw new Exception("Selection fixture must occupy one visible physical row");
        var rect=bounds[0];var left=new System.Windows.Point(rect.Left+1,rect.Top+rect.Height/2);var right=new System.Windows.Point(rect.Right-1,rect.Top+rect.Height/2);await DragPoints(reverse?right:left,reverse?left:right,preClicks,whileHeld);
    }
    internal static async Task JitterClickNativeText(TerminalPane pane,string text,Func<Task>? whileHeld=null)
    {
        var rect=await NativeTerminalAutomation.Run(()=>{var pattern=(TextPattern)AutomationElement.FromHandle(pane.NativeHandleForCheck).GetCurrentPattern(TextPattern.Pattern);return pattern.DocumentRange.FindText(text,false,false)!.GetBoundingRectangles()[0];});
        var point=new System.Windows.Point(rect.Left+rect.Width/2,rect.Top+rect.Height/2);
        await PhysicalThread(()=>{PositionPointer(point);bool down=false;try{Send(PointerMove(point),new Input{payload=new Payload{mouse=new Mouse{flags=2}}});down=true;Thread.Sleep(80);if(whileHeld!=null)Application.Current.Dispatcher.InvokeAsync(whileHeld).Task.Unwrap().GetAwaiter().GetResult();Send(PointerMove(new System.Windows.Point(point.X+1,point.Y)));Thread.Sleep(60);Send(new Input{payload=new Payload{mouse=new Mouse{flags=4}}});down=false;}finally{if(down)Send(new Input{payload=new Payload{mouse=new Mouse{flags=4}}});}});await Task.Delay(200);
    }
    internal static async Task Modifiers(Func<Task> action,params ushort[] keys)
    {
        Input Event(ushort key,bool up)=>new(){type=1,payload=new Payload{key=new Key{vk=key,scan=(ushort)MapVirtualKey(key,0),flags=8u|(up?2u:0u)}}};
        Send(keys.Select(k=>Event(k,false)).ToArray());
        try{await Task.Delay(60);await action();}finally{var releases=keys.Reverse().Select(k=>Event(k,true)).ToArray();SendInput((uint)releases.Length,releases,Marshal.SizeOf<Input>());await Task.Delay(60);}
    }
    internal static async Task MiddleClick(FrameworkElement target)
    {
        var p=target.PointToScreen(new System.Windows.Point(Math.Min(70,target.ActualWidth/2),target.ActualHeight/2));Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)p.X,y=(int)p.Y}));
        await PointerClick(p,0x20,0x40);await Task.Delay(140);
    }
    private static async Task DragPoints(System.Windows.Point from,System.Windows.Point to,int preClicks=0,Func<Task>? whileHeld=null)
    {
        int left=GetSystemMetrics(76),top=GetSystemMetrics(77),width=GetSystemMetrics(78),height=GetSystemMetrics(79);
        Trace?.Invoke($"DRAG from={from} to={to} virtual={left},{top},{width},{height}");
        Input Move(double x,double y)=>PointerMove(new System.Windows.Point(x,y));
        void Position(double x,double y){Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)x,y=(int)y}));if(!SetPhysicalCursorPos((int)x,(int)y))throw new Exception("Drag physical cursor positioning failed");}
        Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)from.X,y=(int)from.Y}));Own(WindowFromPoint(new Point{x=(int)to.X,y=(int)to.Y}));
        await Task.Factory.StartNew(()=>{
            // Do not inherit a UIA pool thread's DPI context or change threads mid-gesture.
            var previousDpi=SetThreadDpiAwarenessContext(new IntPtr(-4));
            if(previousDpi==IntPtr.Zero)throw new Exception("Cannot establish physical-coordinate input thread");
            bool down=false;
            try{
                Position(from.X,from.Y);
                for(int n=0;n<preClicks;n++){Send(Move(from.X,from.Y),new Input{payload=new Payload{mouse=new Mouse{flags=2}}},new Input{payload=new Payload{mouse=new Mouse{flags=4}}});Thread.Sleep(65);}
                Thread.Sleep(100);Position(from.X,from.Y);Send(Move(from.X,from.Y));Thread.Sleep(40);GetCursorPos(out var logical);GetPhysicalCursorPos(out var physical);Trace?.Invoke($"DRAG positioned logical={logical.x},{logical.y} physical={physical.x},{physical.y}");
                if(Math.Abs(physical.x-from.X)>3||Math.Abs(physical.y-from.Y)>3)throw new Exception("Drag pointer did not reach its intended physical source before button down");
                Send(Move(from.X,from.Y),new Input{payload=new Payload{mouse=new Mouse{flags=2}}});down=true;
                for(int i=1;i<=24;i++){Thread.Sleep(25);double x=from.X+(to.X-from.X)*i/24,y=from.Y+(to.Y-from.Y)*i/24;Position(x,y);Send(Move(x,y));}
                Thread.Sleep(400);Position(to.X,to.Y);Send(Move(to.X,to.Y));Thread.Sleep(40);GetPhysicalCursorPos(out var end);Trace?.Invoke($"DRAG release physical={end.x},{end.y} expected={to}");
                if(Math.Abs(end.x-to.X)>3||Math.Abs(end.y-to.Y)>3)throw new Exception("Drag pointer left its intended destination before release");
                if(whileHeld!=null)Application.Current.Dispatcher.InvokeAsync(whileHeld).Task.Unwrap().GetAwaiter().GetResult();
                Send(Move(to.X,to.Y),new Input{payload=new Payload{mouse=new Mouse{flags=4}}});down=false;
            }finally{if(down){var release=new[]{new Input{payload=new Payload{mouse=new Mouse{flags=4}}}};SendInput(1,release,Marshal.SizeOf<Input>());}SetThreadDpiAwarenessContext(previousDpi);}
        },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        await Task.Delay(200);
    }
    internal static async Task DragFiles(System.Diagnostics.Process source,FrameworkElement target,IntPtr window,string traceFile)
    {
        if(!string.Equals(source.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))throw new Exception("Unexpected file drag fixture executable");
        fileDragProcess=source;
        try{Own(window);
            var from=await Task.Run(()=>{for(int attempt=0;attempt<60;attempt++){var root=AutomationElement.FromHandle(window);var list=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"fileDragSource"));if(list!=null&&list.Current.ProcessId==source.Id&&!list.Current.IsOffscreen){SetForegroundWindow(window);list.SetFocus();var bounds=list.Current.BoundingRectangle;return new System.Windows.Point(bounds.Left+50,bounds.Top+15);}Thread.Sleep(100);}throw new Exception("File drag fixture is not visible");});
            // Select the source with real pointer input first. UIA focus alone does
            // not prove that an RDP input desktop delivered a physical press.
            await Task.Delay(150);GetWindowThreadProcessId(WindowFromPoint(new Point{x=(int)from.X,y=(int)from.Y}),out uint hit);
            if(hit!=(uint)source.Id)throw new Exception("Drag source is occluded by a different process");
            await PointerClick(from,2,4);
            for(int n=0;n<60&&!System.IO.File.Exists(traceFile);n++)await Task.Delay(50);
            if(!System.IO.File.Exists(traceFile)||!System.IO.File.ReadAllText(traceFile).Contains("down"))throw new Exception("Source did not acknowledge actual pointer selection");
            var to=target.PointToScreen(new System.Windows.Point(Math.Min(65,target.ActualWidth/2),target.ActualHeight/2));await DragPoints(from,to);
        }finally{fileDragProcess=null;}
    }
    internal static async Task DoubleClick(FrameworkElement target)
    {
        var p=target.PointToScreen(new System.Windows.Point(Math.Min(65,target.ActualWidth/2),target.ActualHeight/2));
        Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)p.X,y=(int)p.Y}));
        await PointerClick(p,2,4,2);await Task.Delay(200);
    }
    [StructLayout(LayoutKind.Sequential)] private struct GuiThread{public int size;public uint flags;public IntPtr active,focus,capture,menu,move,caret;public int left,top,right,bottom;}
    [DllImport("user32.dll")]private static extern bool GetGUIThreadInfo(uint thread,ref GuiThread info);
    internal static uint MenuFlags{get{var info=new GuiThread{size=Marshal.SizeOf<GuiThread>()};if(!GetGUIThreadInfo(0,ref info))throw new Win32Exception(Marshal.GetLastWin32Error());return info.flags;}}
    internal static bool InMenuMode=>(MenuFlags&0x1c)!=0;
    internal static async Task Restore(Window window){var hwnd=new WindowInteropHelper(window).Handle;Own(hwnd);await Task.Run(()=>((WindowPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(WindowPattern.Pattern)).SetWindowVisualState(WindowVisualState.Normal));await Activate(window);}
    internal static async Task Wheel(FrameworkElement target,int delta)
    {
        var p=target.PointToScreen(new System.Windows.Point(target.ActualWidth/2,target.ActualHeight/2));Own(GetForegroundWindow());
        await PhysicalThread(()=>{PositionPointer(p);Send(PointerMove(p),new Input{payload=new Payload{mouse=new Mouse{data=unchecked((uint)delta),flags=0x800}}});});await Task.Delay(200);
    }
    internal static async Task Keys(params ushort[] keys)
    {
        if(keys.Length==0||keys[..^1].Any(k=>k is not (0x10 or 0x11 or 0x12)))throw new ArgumentException("Only Ctrl/Shift/Alt may prefix a synthetic key chord");
        uint Flags(ushort key)=>key is >=0x21 and <=0x28 or 0x2D or 0x2E or 0x5D?1u:0u;
        Input Event(ushort key,bool up)=>new(){type=1,payload=new Payload{key=new Key{vk=key,scan=(ushort)MapVirtualKey(key,0),flags=8u|Flags(key)|(up?2u:0u)}}};
        bool modifiersPressed=false;
        try{
            if(keys.Length>1){Send(keys[..^1].Select(k=>Event(k,false)).ToArray());modifiersPressed=true;await Task.Delay(40);}
            Send(Event(keys[^1],false),Event(keys[^1],true));
            if(keys.Length>1)await Task.Delay(40);
        }finally{
            // Undo only modifier key-down events issued by this call. Releasing
            // them must also work after the foreground ownership guard aborts.
            // No new key-down/text is allowed across that boundary.
            if(modifiersPressed){var releases=keys[..^1].Reverse().Select(k=>Event(k,true)).ToArray();if(SendInput((uint)releases.Length,releases,Marshal.SizeOf<Input>())!=releases.Length)throw new Win32Exception(Marshal.GetLastWin32Error(),"Could not release synthetic modifiers");}
        }
        await Task.Delay(140);
    }

    internal static async Task Focus(FrameworkElement target)
    {
        var owner=Window.GetWindow(target)??throw new InvalidOperationException("No visible owner for UI Automation focus");var hwnd=new WindowInteropHelper(owner).Handle;string name=target.Name;Own(GetForegroundWindow());
        await Task.Run(()=>{var root=AutomationElement.FromHandle(hwnd);var element=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,name))??throw new Exception("UI Automation focus target not found");element.SetFocus();});await Task.Delay(150);
    }

    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern short VkKeyScan(char character);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern IntPtr LoadKeyboardLayout(string layout,uint flags);
    [DllImport("user32.dll",SetLastError=true)] private static extern IntPtr ActivateKeyboardLayout(IntPtr layout,uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetKeyboardLayout(uint thread);
    internal static IDisposable EnglishKeyboard()
    {
        var previous=GetKeyboardLayout(0);var english=LoadKeyboardLayout("00000409",0);if(english==IntPtr.Zero||ActivateKeyboardLayout(english,0)==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error(),"Could not select the test thread's English keyboard layout");return new KeyboardLayoutScope(previous);
    }
    private sealed class KeyboardLayoutScope(IntPtr previous):IDisposable{public void Dispose()=>ActivateKeyboardLayout(previous,0);}
    internal static async Task KeyboardText(string text)
    {
        foreach(char character in text){int mapping=VkKeyScan(character);if(mapping==-1)throw new ArgumentException("Character has no physical key mapping in the active keyboard layout");var keys=new List<ushort>();int modifiers=(mapping>>8)&0xff;if((modifiers&2)!=0)keys.Add(0x11);if((modifiers&4)!=0)keys.Add(0x12);if((modifiers&1)!=0)keys.Add(0x10);keys.Add((ushort)(mapping&0xff));await Keys(keys.ToArray());}
    }
    internal static async Task HoldAndRepeat(ushort modifier,ushort key)
    {
        Input Event(ushort code,bool up)=>new(){type=1,payload=new Payload{key=new Key{vk=code,scan=(ushort)MapVirtualKey(code,0),flags=8u|(up?2u:0u)}}};
        try{Send(Event(modifier,false),Event(key,false));for(int n=0;n<8;n++){await Task.Delay(80);Send(Event(key,false));}}
        finally{var releases=new[]{Event(key,true),Event(modifier,true)};SendInput((uint)releases.Length,releases,Marshal.SizeOf<Input>());}
        await Task.Delay(150);
    }
    internal static async Task KeyBurst(ushort key)
    {
        Input Event(bool up)=>new(){type=1,payload=new Payload{key=new Key{vk=key,scan=(ushort)MapVirtualKey(key,0),flags=8u|(up?2u:0u)}}};Send(Event(false),Event(true),Event(false),Event(true),Event(false),Event(true));await Task.Delay(180);
    }

    internal static async Task NewLocalAndTypeImmediately(string text,bool previousTab=false)
    {
        Input KeyEvent(ushort key,bool up)=>new(){type=1,payload=new Payload{key=new Key{vk=key,scan=(ushort)MapVirtualKey(key,0),flags=8u|(up?2u:0u)}}};
        var events=new List<Input>{KeyEvent(0x11,false),KeyEvent(0x54,false),KeyEvent(0x54,true),KeyEvent(0x11,true)};
        if(previousTab)events.AddRange([KeyEvent(0x11,false),KeyEvent(0x10,false),KeyEvent(0x09,false),KeyEvent(0x09,true),KeyEvent(0x10,true),KeyEvent(0x11,true)]);
        events.AddRange(text.SelectMany(c=>new[]{new Input{type=1,payload=new Payload{key=new Key{scan=c,flags=4}}},new Input{type=1,payload=new Payload{key=new Key{scan=c,flags=6}}}}));events.AddRange([KeyEvent(0x0D,false),KeyEvent(0x0D,true)]);Send(events.ToArray());await Task.Delay(280);
    }

    internal static async Task Resize(Window window,double width,double height)
    {
        Own(GetForegroundWindow());var hwnd=new WindowInteropHelper(window).Handle;
        var dpi=System.Windows.Media.VisualTreeHelper.GetDpi(window);
        await Task.Run(()=>{var element=AutomationElement.FromHandle(hwnd);if(element.Current.ProcessId!=Environment.ProcessId)throw new Exception("Resize target is outside test process");var transform=(TransformPattern)element.GetCurrentPattern(TransformPattern.Pattern);if(!transform.Current.CanResize)throw new Exception("Window does not expose resize to UI Automation");transform.Resize(width*dpi.DpiScaleX,height*dpi.DpiScaleY);});
        await Task.Delay(200);
    }
    internal static async Task Text(string text)
    {
        Send(text.SelectMany(c=>new[]{new Input{type=1,payload=new Payload{key=new Key{scan=c,flags=4}}},new Input{type=1,payload=new Payload{key=new Key{scan=c,flags=6}}}}).ToArray());await Task.Delay(140);
    }
}
