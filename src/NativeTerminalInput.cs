using System.Runtime.InteropServices;
namespace MyTerm.Windows;

// Intercept application shortcuts before the native terminal consumes them.
// Ordinary keyboard, IME and terminal mouse input stay in Microsoft's control.
internal sealed class NativeTerminalInput : IDisposable
{
    private readonly IntPtr hwnd;
    private readonly Subclass callback;
    private readonly Func<uint,IntPtr,IntPtr,bool> handle;
    private int handledKey;
    [ThreadStatic]private static int userInputDepth;
    internal static bool InUserInput=>userInputDepth>0;
    private delegate IntPtr Subclass(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam,UIntPtr id,UIntPtr data);
    [DllImport("comctl32.dll",SetLastError=true)]private static extern bool SetWindowSubclass(IntPtr hwnd,Subclass proc,UIntPtr id,UIntPtr data);
    [DllImport("comctl32.dll")]private static extern bool RemoveWindowSubclass(IntPtr hwnd,Subclass proc,UIntPtr id);
    [DllImport("comctl32.dll")]private static extern IntPtr DefSubclassProc(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
    [DllImport("user32.dll")]private static extern short GetKeyState(int key);
    internal static bool Down(int key)=>(GetKeyState(key)&0x8000)!=0;
    internal NativeTerminalInput(IntPtr hwnd,Func<uint,IntPtr,IntPtr,bool> handle)
    {
        this.hwnd=hwnd;this.handle=handle;callback=WndProc;
        if(!SetWindowSubclass(hwnd,callback,(UIntPtr)0x4d54,UIntPtr.Zero))throw new System.ComponentModel.Win32Exception();
    }
    private IntPtr WndProc(IntPtr hwnd,uint message,IntPtr w,IntPtr l,UIntPtr id,UIntPtr data)
    {
        // A shortcut can move focus to a menu/find box before its key-up is
        // delivered. Never carry its character suppression into a later focus.
        if(message is 0x7 or 0x8)handledKey=0;
        if(message is 0x102 or 0x106&&handledKey!=0)return IntPtr.Zero;
        if(message is 0x101 or 0x105&&w.ToInt32()==handledKey){handledKey=0;return IntPtr.Zero;}
        if(handle(message,w,l)){if(message is 0x100 or 0x104)handledKey=w.ToInt32();return IntPtr.Zero;}
        bool keyboard=message is 0x100 or 0x102 or 0x104 or 0x106 or 0x10f or 0x286;
        try{if(keyboard)userInputDepth++;return DefSubclassProc(hwnd,message,w,l);}finally{if(keyboard)userInputDepth--;}
    }
    public void Dispose()=>RemoveWindowSubclass(hwnd,callback,(UIntPtr)0x4d54);
}
