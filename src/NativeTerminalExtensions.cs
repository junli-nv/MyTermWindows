using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
namespace MyTerm.Windows;

// Versioned C ABI implemented by native/MyTermKeywords.inc. Stock controls remain
// supported during development, with unavailable options explicitly disabled.
internal sealed class NativeTerminalExtensions
{
    private readonly IntPtr core;
    private readonly Microsoft.Terminal.Wpf.TerminalControl control;
    private static readonly HashSet<NativeTerminalExtensions> instances=[];
    private static readonly System.Windows.Threading.DispatcherTimer maintenance=new(){Interval=TimeSpan.FromMilliseconds(120)};
    static NativeTerminalExtensions(){maintenance.Tick+=(_,_)=>{foreach(var instance in instances)if(instance.control.IsVisible)instance.Refresh();};}
    private static void Rebalance(){foreach(var instance in instances)instance.Configure();}
    private int configuredHistory=-1;
    private bool configuredBright;
    private string applied="";
    private static IntPtr module;
    internal static bool Available
    {
        get{
            if(module==IntPtr.Zero&&!NativeLibrary.TryLoad(System.IO.Path.Combine(AppContext.BaseDirectory,"Microsoft.Terminal.Control.dll"),out module))return false;
            return NativeLibrary.TryGetExport(module,"MyTermNativeApiVersion",out var address)&&Marshal.GetDelegateForFunctionPointer<VersionFunction>(address)()==3;
        }
    }
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]private delegate uint VersionFunction();
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall)]private static extern int MyTermSetKeywordRules(IntPtr terminal,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr,SizeParamIndex=4)]string[] terms,uint[] colors,uint[] flags,uint count,uint options);
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall)]private static extern int MyTermRefreshKeywords(IntPtr terminal);
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall,CharSet=CharSet.Unicode)]private static extern int MyTermFind(IntPtr terminal,string query,uint flags,out int count,out int current);
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall)]private static extern int MyTermConfigure(IntPtr terminal,int history,int brightBold);
    private NativeTerminalExtensions(IntPtr core,Microsoft.Terminal.Wpf.TerminalControl control){this.core=core;this.control=control;instances.Add(this);Rebalance();maintenance.Start();}
    internal static NativeTerminalExtensions? Attach(Microsoft.Terminal.Wpf.TerminalControl control)
    {
        if(!Available)return null;
        HwndHost? Find(System.Windows.DependencyObject value){if(value is HwndHost host)return host;for(int i=0;i<VisualTreeHelper.GetChildrenCount(value);i++){var found=Find(VisualTreeHelper.GetChild(value,i));if(found!=null)return found;}return null;}
        var container=Find(control)??throw new InvalidOperationException("Native host is unavailable");
        var value=container.GetType().GetField("terminal",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(container);
        if(value is not IntPtr pointer||pointer==IntPtr.Zero)throw new InvalidOperationException("Unsupported native control ABI");
        return new(pointer,control);
    }
    internal void Apply(HighlightPreferences preferences,bool remote)
    {
        string key=remote+JsonSerializer.Serialize(preferences);if(key==applied)return;
        var terms=new List<string>();var colors=new List<uint>();var flags=new List<uint>();
        if(preferences.Enabled&&(remote||preferences.IncludeLocal))foreach(var rule in preferences.Rules.Where(r=>r.Enabled)){
            var color=(Color)ColorConverter.ConvertFromString(rule.Color);uint rgb=(uint)(color.R|(color.G<<8)|(color.B<<16));
            foreach(var term in rule.Keywords.Split([',','，'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)){terms.Add(term);colors.Add(rgb);flags.Add((rule.CaseSensitive?1u:0)|(rule.WholeWords?2u:0));}
        }
        Marshal.ThrowExceptionForHR(MyTermSetKeywordRules(core,terms.ToArray(),colors.ToArray(),flags.ToArray(),(uint)terms.Count,(preferences.PreserveAnsi?1u:0)|(preferences.IncludeAlternate?2u:0)));
        applied=key;
    }
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall)]private static extern int MyTermConfigureMouse(IntPtr terminal,int selection,int scrolling,int disableBell);
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall)]private static extern int MyTermMouseWheel(IntPtr terminal,UIntPtr wParam,IntPtr lParam);
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall)]private static extern int MyTermPreferLocalDrag(IntPtr terminal,int enabled);
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall)]private static extern int MyTermCanCopyOnRelease(IntPtr terminal);
    internal bool CanCopyOnRelease()=>MyTermCanCopyOnRelease(core)!=0;
    private (TerminalSelection,AlternateScroll,bool,bool)? appliedMouse;
    internal void ConfigureMouse(AppSettings settings,bool codex){var value=(settings.Selection,codex?AlternateScroll.Standard:settings.AlternateScroll,settings.DisableBell,settings.PreferLocalDragSelection);if(appliedMouse==value)return;Marshal.ThrowExceptionForHR(MyTermConfigureMouse(core,(int)value.Item1,(int)value.Item2,value.Item3?1:0));Marshal.ThrowExceptionForHR(MyTermPreferLocalDrag(core,value.Item4?1:0));appliedMouse=value;}
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall)]private static extern IntPtr MyTermSelectionText(IntPtr terminal);
    [DllImport("Microsoft.Terminal.Control.dll",CallingConvention=CallingConvention.StdCall)]private static extern void MyTermClearSelection(IntPtr terminal);
    internal string SelectionText(){var memory=MyTermSelectionText(core);try{return Marshal.PtrToStringUni(memory)??"";}finally{if(memory!=IntPtr.Zero)Marshal.FreeCoTaskMem(memory);}}
    internal void ClearSelection()=>MyTermClearSelection(core);
    internal bool Wheel(IntPtr w,IntPtr l)=>MyTermMouseWheel(core,(UIntPtr)unchecked((ulong)w.ToInt64()),l)!=0;
    internal void Configure(){
        var settings=SettingsStore.Current;int lines=Math.Min(settings.Scrollback,32700);
        if(settings.History.MemoryMiB>0){long rowBytes=256L+Math.Max(2,control.Columns)*16L;long share=(long)settings.History.MemoryMiB*1024*1024/Math.Max(1,instances.Count);lines=(int)Math.Clamp(Math.Min(lines,share/rowBytes-Math.Max(1,control.Rows)),0,32700);}
        if(lines!=configuredHistory||configuredBright!=settings.Appearance.BrightBold){Marshal.ThrowExceptionForHR(MyTermConfigure(core,lines,settings.Appearance.BrightBold?1:0));configuredHistory=lines;configuredBright=settings.Appearance.BrightBold;}
    }
    internal void Detach(){instances.Remove(this);Rebalance();if(instances.Count==0)maintenance.Stop();}
    internal void Refresh(){Configure();Marshal.ThrowExceptionForHR(MyTermRefreshKeywords(core));}
    internal (int Count,int Current) Find(string query,bool previous,bool sensitive,bool reset){Marshal.ThrowExceptionForHR(MyTermFind(core,query,(sensitive?1u:0)|(previous?2u:0)|(reset?4u:0),out int count,out int current));return(count,current);}
}
