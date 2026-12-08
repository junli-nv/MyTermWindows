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
    private static void Send(params Input[] input){Own(GetForegroundWindow());if(SendInput((uint)input.Length,input,Marshal.SizeOf<Input>())!=input.Length)throw new Win32Exception(Marshal.GetLastWin32Error(),"Windows input injection failed");}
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
        Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)p.X,y=(int)p.Y}));
        if(!SetCursorPos((int)p.X,(int)p.Y))throw new Exception("Cursor positioning failed");
        await Task.Delay(80); // Let real pointer-enter/focus messages run before the physical press.
        Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)p.X,y=(int)p.Y}));
        var hit=WindowFromPoint(new Point{x=(int)p.X,y=(int)p.Y});var name=new System.Text.StringBuilder(256);GetClassName(hit,name,256);GetCursorPos(out var cursor);Trace?.Invoke($"HIT {name} target-enabled={target.IsEnabled} cursor={cursor.x},{cursor.y} captured={System.Windows.Input.Mouse.Captured?.GetType().Name} mouse-target={System.Windows.Input.Mouse.GetPosition(target)}");
        // Include an absolute MOVE in the same atomic input batch. RDP can retain a
        // different injected-pointer position from SetCursorPos's visible cursor.
        int x=(int)Math.Round((p.X-GetSystemMetrics(76))*65535/Math.Max(1,GetSystemMetrics(78)-1));
        int y=(int)Math.Round((p.Y-GetSystemMetrics(77))*65535/Math.Max(1,GetSystemMetrics(79)-1));
        Send(new Input{payload=new Payload{mouse=new Mouse{x=x,y=y,flags=0xC001}}},new Input{payload=new Payload{mouse=new Mouse{flags=right?8u:2u}}},new Input{payload=new Payload{mouse=new Mouse{flags=right?16u:4u}}});
        await Task.Delay(140);
        GetCursorPos(out var after);Trace?.Invoke($"RELEASE cursor={after.x},{after.y} captured={System.Windows.Input.Mouse.Captured?.GetType().Name} target-over={target.IsMouseOver}");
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
    internal static async Task ClickNativeText(TerminalPane pane,string text,int count=1,int? characterOffset=null)
    {
        var rects=await NativeTerminalAutomation.Run(()=>{var pattern=(TextPattern)AutomationElement.FromHandle(pane.NativeHandleForCheck).GetCurrentPattern(TextPattern.Pattern);var range=pattern.DocumentRange.FindText(text,false,false)??throw new Exception("Native click text missing");if(characterOffset is int offset){range.MoveEndpointByUnit(TextPatternRangeEndpoint.End,TextUnit.Character,offset+1-text.Length);range.MoveEndpointByUnit(TextPatternRangeEndpoint.Start,TextUnit.Character,offset);}return range.GetBoundingRectangles();});
        if(rects.Length==0)throw new Exception("Native click text is not visible");var rect=rects[0];double px=rect.Left+rect.Width/(characterOffset.HasValue?4:2),py=rect.Top+rect.Height/2;Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)px,y=(int)py}));
        int x=(int)Math.Round((px-GetSystemMetrics(76))*65535/Math.Max(1,GetSystemMetrics(78)-1)),y=(int)Math.Round((py-GetSystemMetrics(77))*65535/Math.Max(1,GetSystemMetrics(79)-1));
        for(int i=0;i<count;i++){Send(new Input{payload=new Payload{mouse=new Mouse{x=x,y=y,flags=0xC001}}},new Input{payload=new Payload{mouse=new Mouse{flags=2}}},new Input{payload=new Payload{mouse=new Mouse{flags=4}}});await Task.Delay(65);}await Task.Delay(160);
    }
    internal static async Task SelectNativeText(TerminalPane pane,string text,int preClicks=0)
    {
        var hwnd=pane.NativeHandleForCheck;
        var bounds=await NativeTerminalAutomation.Run(()=>{var pattern=(TextPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(TextPattern.Pattern);var range=pattern.DocumentRange.FindText(text,false,false)??throw new Exception("Visible selection text is missing");return range.GetBoundingRectangles();});
        if(bounds.Length!=1||bounds[0].Width<text.Length)throw new Exception("Selection fixture must occupy one visible physical row");
        var rect=bounds[0];await DragPoints(new System.Windows.Point(rect.Left+1,rect.Top+rect.Height/2),new System.Windows.Point(rect.Right-1,rect.Top+rect.Height/2),preClicks);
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
        int x=(int)Math.Round((p.X-GetSystemMetrics(76))*65535/Math.Max(1,GetSystemMetrics(78)-1)),y=(int)Math.Round((p.Y-GetSystemMetrics(77))*65535/Math.Max(1,GetSystemMetrics(79)-1));
        Send(new Input{payload=new Payload{mouse=new Mouse{x=x,y=y,flags=0xC001}}},new Input{payload=new Payload{mouse=new Mouse{flags=0x20}}},new Input{payload=new Payload{mouse=new Mouse{flags=0x40}}});await Task.Delay(140);
    }
    private static async Task DragPoints(System.Windows.Point from,System.Windows.Point to,int preClicks=0)
    {
        int left=GetSystemMetrics(76),top=GetSystemMetrics(77),width=GetSystemMetrics(78),height=GetSystemMetrics(79);
        Input Move(double x,double y)=>new(){payload=new Payload{mouse=new Mouse{x=(int)Math.Round((x-left)*65535/Math.Max(1,width-1)),y=(int)Math.Round((y-top)*65535/Math.Max(1,height-1)),flags=0xC001}}};
        Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)from.X,y=(int)from.Y}));Own(WindowFromPoint(new Point{x=(int)to.X,y=(int)to.Y}));
        await Task.Run(async()=>{
            bool down=false;
            try{
                for(int n=0;n<preClicks;n++){Send(Move(from.X,from.Y),new Input{payload=new Payload{mouse=new Mouse{flags=2}}},new Input{payload=new Payload{mouse=new Mouse{flags=4}}});await Task.Delay(65);}
                Send(Move(from.X,from.Y));await Task.Delay(100);Send(Move(from.X,from.Y),new Input{payload=new Payload{mouse=new Mouse{flags=2}}});down=true;
                for(int i=1;i<=24;i++){await Task.Delay(25);Send(Move(from.X+(to.X-from.X)*i/24,from.Y+(to.Y-from.Y)*i/24));}
                await Task.Delay(400);Send(Move(to.X,to.Y),new Input{payload=new Payload{mouse=new Mouse{flags=4}}});down=false;
            }finally{if(down){var release=new[]{new Input{payload=new Payload{mouse=new Mouse{flags=4}}}};SendInput(1,release,Marshal.SizeOf<Input>());}}
        });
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
            if(!SetCursorPos((int)from.X,(int)from.Y))throw new Exception("Cannot position source pointer");
            int left=GetSystemMetrics(76),top=GetSystemMetrics(77),width=GetSystemMetrics(78),height=GetSystemMetrics(79);
            var move=new Input{payload=new Payload{mouse=new Mouse{x=(int)Math.Round((from.X-left)*65535/Math.Max(1,width-1)),y=(int)Math.Round((from.Y-top)*65535/Math.Max(1,height-1)),flags=0xC001}}};
            Send(move,new Input{payload=new Payload{mouse=new Mouse{flags=2}}},new Input{payload=new Payload{mouse=new Mouse{flags=4}}});
            for(int n=0;n<60&&!System.IO.File.Exists(traceFile);n++)await Task.Delay(50);
            if(!System.IO.File.Exists(traceFile)||!System.IO.File.ReadAllText(traceFile).Contains("down"))throw new Exception("Source did not acknowledge actual pointer selection");
            var to=target.PointToScreen(new System.Windows.Point(Math.Min(65,target.ActualWidth/2),target.ActualHeight/2));await DragPoints(from,to);
        }finally{fileDragProcess=null;}
    }
    internal static async Task DoubleClick(FrameworkElement target)
    {
        var p=target.PointToScreen(new System.Windows.Point(Math.Min(65,target.ActualWidth/2),target.ActualHeight/2));
        Own(GetForegroundWindow());Own(WindowFromPoint(new Point{x=(int)p.X,y=(int)p.Y}));
        int x=(int)Math.Round((p.X-GetSystemMetrics(76))*65535/Math.Max(1,GetSystemMetrics(78)-1)),y=(int)Math.Round((p.Y-GetSystemMetrics(77))*65535/Math.Max(1,GetSystemMetrics(79)-1));
        Send(new Input{payload=new Payload{mouse=new Mouse{x=x,y=y,flags=0xC001}}});
        for(int i=0;i<2;i++){Send(new Input{payload=new Payload{mouse=new Mouse{flags=2}}},new Input{payload=new Payload{mouse=new Mouse{flags=4}}});await Task.Delay(70);}
        await Task.Delay(200);
    }
    [StructLayout(LayoutKind.Sequential)] private struct GuiThread{public int size;public uint flags;public IntPtr active,focus,capture,menu,move,caret;public int left,top,right,bottom;}
    [DllImport("user32.dll")]private static extern bool GetGUIThreadInfo(uint thread,ref GuiThread info);
    internal static uint MenuFlags{get{var info=new GuiThread{size=Marshal.SizeOf<GuiThread>()};if(!GetGUIThreadInfo(0,ref info))throw new Win32Exception(Marshal.GetLastWin32Error());return info.flags;}}
    internal static bool InMenuMode=>(MenuFlags&0x1c)!=0;
    internal static async Task Restore(Window window){var hwnd=new WindowInteropHelper(window).Handle;Own(hwnd);await Task.Run(()=>((WindowPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(WindowPattern.Pattern)).SetWindowVisualState(WindowVisualState.Normal));await Activate(window);}
    internal static async Task Wheel(FrameworkElement target,int delta)
    {
        var p=target.PointToScreen(new System.Windows.Point(target.ActualWidth/2,target.ActualHeight/2));Own(GetForegroundWindow());
        if(!SetCursorPos((int)p.X,(int)p.Y))throw new Exception("Wheel cursor positioning failed");Own(WindowFromPoint(new Point{x=(int)p.X,y=(int)p.Y}));
        int x=(int)Math.Round((p.X-GetSystemMetrics(76))*65535/Math.Max(1,GetSystemMetrics(78)-1)),y=(int)Math.Round((p.Y-GetSystemMetrics(77))*65535/Math.Max(1,GetSystemMetrics(79)-1));
        Send(new Input{payload=new Payload{mouse=new Mouse{x=x,y=y,flags=0xC001}}},new Input{payload=new Payload{mouse=new Mouse{data=unchecked((uint)delta),flags=0x800}}});await Task.Delay(200);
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
