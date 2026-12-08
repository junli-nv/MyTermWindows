using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
namespace MyTerm.Windows;
public static class UiTheme
{
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int v,int size);
    public static bool Dark{get;private set;}
    public static event Action? Changed;
    public static bool IsDark(AppTheme mode)=>mode==AppTheme.Dark||(mode==AppTheme.System&&Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is int n&&n==0);
    public static void Initialize(Application app)
    {
        app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/MyTerm.Windows;component/Theme.xaml",UriKind.Relative)});
        app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/MyTerm.Windows;component/Theme.Controls.xaml",UriKind.Relative)});
        Apply();
        SettingsStore.Changed+=Apply;
        UserPreferenceChangedEventHandler systemChanged=(_,_)=>{
            if(SettingsStore.Current.Theme==AppTheme.System&&!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(Apply);
        };
        SystemEvents.UserPreferenceChanged+=systemChanged;
        app.Exit+=(_,_)=>{SystemEvents.UserPreferenceChanged-=systemChanged;SettingsStore.Changed-=Apply;};
    }
    private static void Apply()
    {
        var app=Application.Current;Dark=IsDark(SettingsStore.Current.Theme);
        var colors=new Dictionary<string,(string Light,string Dark)>{
            ["WindowBrush"]=("#F3F5F7","#1E232B"),["PanelBrush"]=("#E9EDF2","#252C36"),["SurfaceBrush"]=("#FFFFFF","#2B333F"),
            ["BorderBrush"]=("#CDD4DD","#3C4858"),["TextBrush"]=("#202B3A","#E7EDF5"),["MutedBrush"]=("#58677A","#AAB8CA"),
            ["AccentBrush"]=("#1767B8","#4399ED"),["SelectionBrush"]=("#D7E8FA","#284966"),["HoverBrush"]=("#DFE6EE","#354252"),["WarningBrush"]=("#B3261E","#FFB4AB")
        };
        foreach(var(c,v)in colors)app.Resources[c]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(Dark?v.Dark:v.Light));
        foreach(var pair in new[]{(SystemColors.WindowBrushKey,"SurfaceBrush"),(SystemColors.WindowTextBrushKey,"TextBrush"),(SystemColors.ControlBrushKey,"PanelBrush"),(SystemColors.ControlTextBrushKey,"TextBrush"),(SystemColors.MenuBrushKey,"SurfaceBrush"),(SystemColors.MenuTextBrushKey,"TextBrush"),(SystemColors.HighlightBrushKey,"SelectionBrush"),(SystemColors.HighlightTextBrushKey,"TextBrush"),(SystemColors.GrayTextBrushKey,"MutedBrush"),(SystemColors.InactiveSelectionHighlightBrushKey,"SelectionBrush"),(SystemColors.InactiveSelectionHighlightTextBrushKey,"TextBrush")})app.Resources[pair.Item1]=app.Resources[pair.Item2];
        foreach(Window window in app.Windows)ApplyTitleBar(window);
        Changed?.Invoke();
    }
    public static void ApplyTitleBar(Window window)
    {
        var handle=new WindowInteropHelper(window).Handle;if(handle==IntPtr.Zero)return;
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,17763))return;
        int value=Dark?1:0;if(DwmSetWindowAttribute(handle,20,ref value,4)!=0)DwmSetWindowAttribute(handle,19,ref value,4);
    }
}
