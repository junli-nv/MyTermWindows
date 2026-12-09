using System.Runtime.InteropServices;
using System.Windows.Interop;
namespace MyTerm.Windows;

// Intercept application shortcuts before the native terminal consumes them.
// Ordinary keyboard, IME and terminal mouse input stay in Microsoft's control.
internal sealed class NativeTerminalInput : IDisposable
{
    private readonly IntPtr hwnd;
    private readonly Subclass callback;
    private readonly Func<uint,IntPtr,IntPtr,bool> handle;
    private readonly Func<IntPtr>? keyboardPopup;
    private readonly Action? restoreFocus;
    private bool systemMenuFromTerminal;
    private int handledKey,pendingShortcutKeyUp;
    private readonly HwndSource? windowSource;
    [ThreadStatic]private static int userInputDepth;
    internal static bool InUserInput=>userInputDepth>0;
    private delegate IntPtr Subclass(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam,UIntPtr id,UIntPtr data);
    [DllImport("comctl32.dll",SetLastError=true)]private static extern bool SetWindowSubclass(IntPtr hwnd,Subclass proc,UIntPtr id,UIntPtr data);
    [DllImport("comctl32.dll")]private static extern bool RemoveWindowSubclass(IntPtr hwnd,Subclass proc,UIntPtr id);
    [DllImport("comctl32.dll")]private static extern IntPtr DefSubclassProc(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
    [DllImport("user32.dll")]private static extern short GetKeyState(int key);
    [DllImport("user32.dll")] private static extern IntPtr GetFocus();
    [DllImport("user32.dll",EntryPoint="SendMessageW",CharSet=CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr hwnd,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll",EntryPoint="PostMessageW",CharSet=CharSet.Unicode)] private static extern bool PostMessage(IntPtr hwnd,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG message);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr hwnd);
    internal static void Focus(IntPtr hwnd)=>SetFocus(hwnd);
    internal static bool HasFocus(IntPtr hwnd)=>GetFocus()==hwnd;
    internal static bool Down(int key)=>(GetKeyState(key)&0x8000)!=0;
    internal NativeTerminalInput(IntPtr hwnd,Func<uint,IntPtr,IntPtr,bool> handle,Func<IntPtr>? keyboardPopup=null,Action? restoreFocus=null)
    {
        this.hwnd=hwnd;this.handle=handle;this.keyboardPopup=keyboardPopup;this.restoreFocus=restoreFocus;callback=WndProc;
        if(!SetWindowSubclass(hwnd,callback,(UIntPtr)0x4d54,UIntPtr.Zero))throw new System.ComponentModel.Win32Exception();
        windowSource=HwndSource.FromHwnd(GetAncestor(hwnd,2));windowSource?.AddHook(WindowMessage);
        ComponentDispatcher.ThreadFilterMessage+=FilterMessage;
    }
    // DefWindowProc forwards F10/bare Alt to the root, where it can enter an
    // invisible Win32 menu loop. Focus alone does not detect that modal state.
    private IntPtr WindowMessage(IntPtr window,int message,IntPtr w,IntPtr l,ref bool handled)
    {
        if(message==0x211&&HasFocus(hwnd))systemMenuFromTerminal=true;
        if(message==0x212&&systemMenuFromTerminal){systemMenuFromTerminal=false;windowSource?.Dispatcher.BeginInvoke(()=>restoreFocus?.Invoke());}
        if(message==0x112&&(w.ToInt64()&0xfff0)==0xf100&&l.ToInt64()!=0x20&&!systemMenuFromTerminal&&HasFocus(hwnd)&&System.Windows.Input.Mouse.Captured==null)handled=true;
        return IntPtr.Zero;
    }
    // HwndHost does not claim these accelerators. WPF otherwise consumes Tab and
    // other navigation before the native HWND ever receives WM_KEYDOWN.
    // Preserve Windows translation/native terminal processing; do not encode VT here.
    private void FilterMessage(ref MSG message,ref bool handled)
    {
        if(!handled&&(message.message is 0x101 or 0x105)&&pendingShortcutKeyUp!=0&&message.wParam.ToInt32()==pendingShortcutKeyUp){pendingShortcutKeyUp=0;handledKey=0;handled=true;return;}
        if(systemMenuFromTerminal)return; // Native Win32 menu loop owns keys until WM_EXITMENULOOP.
        // A WPF popup can own logical keyboard focus while HWND focus stays here.
        // Retarget to its own message sink rather than feeding menu keys to VT.
        if(!handled&&message.hwnd==hwnd&&(message.message is >=0x100 and <=0x107)&&keyboardPopup?.Invoke() is{} popup&&popup!=IntPtr.Zero){message.hwnd=popup;return;}
        if(handled||message.hwnd!=hwnd||!HasFocus(hwnd)||message.message is not (0x100 or 0x101 or 0x102 or 0x103 or 0x104 or 0x105 or 0x106 or 0x107))return;
        // WPF popups capture input without necessarily moving Win32 focus.
        // Let their menus, dropdowns and drags process navigation/Escape normally.
        if(System.Windows.Input.Mouse.Captured!=null)return;
        int key=message.wParam.ToInt32();
        if(message.message==0x104&&Down(0x12)&&(key is 0x73 or 0x20)){
            // Run Windows system actions once at the owner, instead of allowing
            // both WPF preprocessing and the child default proc to open menus.
            systemMenuFromTerminal=key==0x20;handledKey=key;pendingShortcutKeyUp=key;
            PostMessage(GetAncestor(hwnd,2),0x112,(IntPtr)(key==0x20?0xf100:0xf060),(IntPtr)(key==0x20?0x20:0));handled=true;return;
        }
        if(message.message is 0x100 or 0x104){
            if(handle((uint)message.message,message.wParam,message.lParam)){handledKey=key;pendingShortcutKeyUp=key;handled=true;return;}
            TranslateMessage(ref message);
        }
        // Preserve message kinds: native key translation already handles Alt text.
        // Converting WM_SYSCHAR to WM_CHAR would send Alt+letter twice.
        SendMessage(hwnd,(uint)message.message,message.wParam,message.lParam);
        handled=true;
    }
    [DllImport("user32.dll")]private static extern int GetMessageTime();
    private IntPtr WndProc(IntPtr hwnd,uint message,IntPtr w,IntPtr l,UIntPtr id,UIntPtr data)
    {
        if(message is 0x201 or 0x202)DesktopInput.Trace?.Invoke($"NATIVE-MOUSE message={message:X} event={GetMessageTime()} handled={Environment.TickCount} position={l.ToInt64():X}");
        if(message==0x87)return (IntPtr)0x87; // DLGC_WANTARROWS | WANTTAB | WANTALLKEYS | WANTCHARS.
        if(message==0x112&&(w.ToInt64()&0xfff0)==0xf100)return IntPtr.Zero; // Terminal Alt/F10 must not activate the application menu.
        // A shortcut can move focus to a menu/find box before its key-up is
        // delivered. Never carry its character suppression into a later focus.
        if(message is 0x7 or 0x8)handledKey=0;
        if(message is 0x102 or 0x106&&handledKey!=0)return IntPtr.Zero;
        if(message is 0x101 or 0x105&&w.ToInt32()==handledKey){handledKey=0;return IntPtr.Zero;}
        if(handle(message,w,l)){if(message is 0x100 or 0x104){handledKey=w.ToInt32();}return IntPtr.Zero;}
        bool keyboard=message is 0x100 or 0x102 or 0x104 or 0x106 or 0x10f or 0x286;
        try{if(keyboard)userInputDepth++;return DefSubclassProc(hwnd,message,w,l);}finally{if(keyboard)userInputDepth--;}
    }
    public void Dispose(){ComponentDispatcher.ThreadFilterMessage-=FilterMessage;if(windowSource is{IsDisposed:false})windowSource.RemoveHook(WindowMessage);RemoveWindowSubclass(hwnd,callback,(UIntPtr)0x4d54);}
}
