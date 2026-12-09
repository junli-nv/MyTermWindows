using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace MyTerm.Windows;

// Regression-only coordinates/provenance observer. No keys, text, window titles
// or other-process contents are collected, and no input is intercepted.
internal sealed class PointerOriginTrace : IDisposable
{
    internal const uint Marker=0x4D59544D;
    private delegate IntPtr Hook(int code,IntPtr message,IntPtr data);
    [StructLayout(LayoutKind.Sequential)]private struct MouseData{public int X,Y;public uint Data,Flags,Time;public UIntPtr Extra;}
    [DllImport("user32.dll")]private static extern IntPtr SetWindowsHookEx(int kind,Hook callback,IntPtr module,uint thread);
    [DllImport("user32.dll")]private static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr message,IntPtr data);
    [DllImport("user32.dll")]private static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern IntPtr GetModuleHandle(string? name);
    private readonly ConcurrentQueue<string> events=new();private readonly Hook callback;private readonly IntPtr hook;
    internal static PointerOriginTrace? Current;
    public PointerOriginTrace(){callback=(code,message,data)=>{if(code>=0){var e=Marshal.PtrToStructure<MouseData>(data);events.Enqueue($"time={e.Time} mouse={message.ToInt64():X} at={e.X},{e.Y} injected={(e.Flags&1)!=0} ours={e.Extra.ToUInt64()==Marker}");while(events.Count>32)events.TryDequeue(out _);}return CallNextHookEx(IntPtr.Zero,code,message,data);};hook=SetWindowsHookEx(14,callback,GetModuleHandle(null),0);if(hook==IntPtr.Zero)throw new InvalidOperationException("Cannot observe regression pointer provenance");Current=this;}
    public void Dump(){foreach(var line in events.ToArray())DesktopInput.Trace?.Invoke("ORIGIN "+line);}
    public void Dispose(){UnhookWindowsHookEx(hook);if(ReferenceEquals(Current,this))Current=null;GC.KeepAlive(callback);}
}
