using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Terminal.Wpf;
namespace MyTerm.Windows;
internal static class NativeTerminalAutomation
{
    // UIA ranges belong to the apartment that created them. Keep all automation
    // work on one bounded MTA worker, including searches that retain a range.
    private static readonly System.Collections.Concurrent.BlockingCollection<Action> work=new(32);
    static NativeTerminalAutomation(){var thread=new Thread(()=>{foreach(var action in work.GetConsumingEnumerable())action();}){IsBackground=true,Name="MyTerm terminal accessibility"};thread.SetApartmentState(ApartmentState.MTA);thread.Start();}
    internal static Task<T> Run<T>(Func<T> action){var done=new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);if(!work.TryAdd(()=>{try{done.TrySetResult(action());}catch(Exception e){done.TrySetException(e);}}))done.TrySetException(new IOException("Terminal screen reader is busy"));return done.Task.WaitAsync(TimeSpan.FromSeconds(5));}
    internal static IntPtr Handle(TerminalControl view)
    {
        IntPtr Find(DependencyObject parent){if(parent is HwndHost host)return host.Handle;for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var found=Find(VisualTreeHelper.GetChild(parent,i));if(found!=0)return found;}return 0;}
        var result=Find(view);return result!=0?result:throw new InvalidOperationException("Native terminal HWND is unavailable");
    }
    // UIA calls run off the UI thread; never strip ANSI from a raw output log to fake a screen.
    internal static Task<string> Read(IntPtr hwnd,int maximum=1024*1024)=>Run(()=>((TextPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(TextPattern.Pattern)).DocumentRange.GetText(maximum));
    internal static Task Select(IntPtr hwnd,string value)=>Run(()=>{var pattern=(TextPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(TextPattern.Pattern);var match=pattern.DocumentRange.FindText(value,false,false)??throw new InvalidOperationException("Selection target is missing");match.Select();return true;});
    internal static Task SelectAll(IntPtr hwnd)=>Run(()=>{((TextPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(TextPattern.Pattern)).DocumentRange.Select();return true;});
    [StructLayout(LayoutKind.Sequential)]private struct Rect{public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")]private static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32.dll")]private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")]private static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateCompatibleDC(IntPtr h);
    [DllImport("gdi32.dll")]private static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int width,int height);
    [DllImport("gdi32.dll")]private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]private static extern bool DeleteDC(IntPtr dc);
    internal static (int NordPixels,int OtherPixels) Capture(IntPtr hwnd,string path)
    {
        if(!GetWindowRect(hwnd,out var rect))throw new InvalidOperationException("Capture rectangle unavailable");int width=rect.Right-rect.Left,height=rect.Bottom-rect.Top;
        var dc=GetDC(hwnd);var memory=CreateCompatibleDC(dc);var bitmap=CreateCompatibleBitmap(dc,width,height);var previous=SelectObject(memory,bitmap);
        try{
            if(!PrintWindow(hwnd,memory,2))throw new InvalidOperationException("Native PrintWindow capture failed");
            var image=Imaging.CreateBitmapSourceFromHBitmap(bitmap,0,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using(var stream=File.Create(path))encoder.Save(stream);
            var bgra=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);var pixels=new byte[width*height*4];bgra.CopyPixels(pixels,width*4,0);int nord=0,other=0;
            for(int i=0;i<pixels.Length;i+=4){if(pixels[i]==58&&pixels[i+1]==47&&pixels[i+2]==41)nord++;else other++;}
            bool varied=false;for(int i=4;i<pixels.Length;i+=4)if(pixels[i]!=pixels[0]||pixels[i+1]!=pixels[1]||pixels[i+2]!=pixels[2]){varied=true;break;}if(!varied)throw new InvalidOperationException("Native terminal capture contains no rendered variation");
            return(nord,other);
        }finally{SelectObject(memory,previous);DeleteObject(bitmap);DeleteDC(memory);ReleaseDC(hwnd,dc);}
    }
}
