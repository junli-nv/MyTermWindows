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
    private static void Own(IntPtr hwnd){GetWindowThreadProcessId(hwnd,out uint pid);if(pid!=(uint)Environment.ProcessId)throw new Exception("Input aborted: window is not owned by isolated test process");}
    private static void Send(params Input[] input){Own(GetForegroundWindow());if(SendInput((uint)input.Length,input,Marshal.SizeOf<Input>())!=input.Length)throw new Win32Exception(Marshal.GetLastWin32Error(),"Windows input injection failed");}
    internal static async Task Click(FrameworkElement target,bool right=false)
    {
        if(!target.IsVisible||target.ActualWidth<1||target.ActualHeight<1)throw new Exception("Cannot click hidden control: "+target.Name);
        var p=target.PointToScreen(new System.Windows.Point(Math.Min(target.ActualWidth/2,70),target.ActualHeight/2));
        if(Environment.GetCommandLineArgs().Contains("--uia-input")||Environment.GetCommandLineArgs().Contains("--ssh-integration")){
            Own(GetForegroundWindow());
            var terminalHandle=target is TerminalPane pane?pane.NativeHandleForCheck:IntPtr.Zero;
            string targetName=target.GetType().Name+"/"+target.Name;
            await Task.Run(()=>{
                var element=terminalHandle!=IntPtr.Zero?AutomationElement.FromHandle(terminalHandle):AutomationElement.FromPoint(p);
                if(element.Current.ProcessId!=Environment.ProcessId)throw new Exception("UIA target is outside test process");
                for(int i=0;i<12&&element!=null;i++,element=TreeWalker.ControlViewWalker.GetParent(element)){
                    if(element.Current.ProcessId!=Environment.ProcessId)break;
                    if(terminalHandle!=IntPtr.Zero||right&&element.Current.IsKeyboardFocusable&&(element.Current.ControlType==ControlType.TabItem||element.Current.ControlType==ControlType.ListItem||element.Current.ControlType==ControlType.List)){element.SetFocus();return;}
                    if(!right&&element.Current.IsKeyboardFocusable&&element.Current.ControlType==ControlType.Edit){element.SetFocus();return;}
                    if(right)continue;
                    if(element.TryGetCurrentPattern(InvokePattern.Pattern,out var invoke)){((InvokePattern)invoke).Invoke();return;}
                    if(element.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out var expand)){((ExpandCollapsePattern)expand).Expand();return;}
                    if(element.TryGetCurrentPattern(SelectionItemPattern.Pattern,out var select)){((SelectionItemPattern)select).Select();return;}
                    if(element.TryGetCurrentPattern(TogglePattern.Pattern,out var toggle)){((TogglePattern)toggle).Toggle();return;}
                }
                throw new Exception("No accessible user action for "+targetName);
            });
            if(right)await Keys(0x5D);
            await Task.Delay(140);Trace?.Invoke($"UIA {target.GetType().Name}/{target.Name} context={right}");return;
        }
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
    internal static async Task Keys(params ushort[] keys)
    {
        uint Flags(ushort key)=>key is >=0x21 and <=0x28 or 0x2D or 0x2E or 0x5D?1u:0u;
        Input Event(ushort key,bool up)=>new(){type=1,payload=new Payload{key=new Key{vk=key,scan=(ushort)MapVirtualKey(key,0),flags=8u|Flags(key)|(up?2u:0u)}}};
        if(keys.Length>1){Send(keys[..^1].Select(k=>Event(k,false)).ToArray());await Task.Delay(40);}
        Send(Event(keys[^1],false),Event(keys[^1],true));
        if(keys.Length>1){await Task.Delay(40);Send(keys[..^1].Reverse().Select(k=>Event(k,true)).ToArray());}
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
