using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Windows.Media;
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
    // Use the public COM client API in a separate process. Legacy managed UIA
    // visible-range handles can fault in RawTextRange_GetText on this OS.
    internal static Task<string> ReadVisible(IntPtr hwnd)=>ReadVisibleCore(hwnd,false);
    internal static async Task<string[]> ReadVisibleRows(IntPtr hwnd){var text=await ReadVisibleCore(hwnd,true);return (text.EndsWith('\x1e')?text[..^1]:text).Split('\x1e').Select(row=>row.TrimEnd(' ')).ToArray();}
    private static async Task<string> ReadVisibleCore(IntPtr hwnd,bool rows)
    {
        if(!Environment.GetCommandLineArgs().Contains("--ssh-integration")&&(!Environment.GetCommandLineArgs().Contains("--smoke-test")||!Environment.GetCommandLineArgs().Contains("--interactive-ui")))throw new InvalidOperationException("Visible-range probe requires an isolated desktop test");
        var result=Path.Combine(AppContext.BaseDirectory,"visible-query-"+Guid.NewGuid().ToString("N")+".txt");
        using var process=new System.Diagnostics.Process{StartInfo=new System.Diagnostics.ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"MyTerm.UiaProbe.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true}};
        foreach(var arg in new[]{hwnd.ToInt64().ToString(),Environment.ProcessId.ToString(),result})process.StartInfo.ArgumentList.Add(arg);
        if(rows)process.StartInfo.ArgumentList.Add("rows");
        try{process.Start();var error=process.StandardError.ReadToEndAsync();try{await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(12));}catch(TimeoutException){process.Kill(true);throw;}if(process.ExitCode!=0)throw new IOException("External COM visible-range client failed: "+process.ExitCode+" "+await error);return File.ReadAllText(result);}
        finally{if(File.Exists(result))File.Delete(result);}
    }

    internal static Task Select(IntPtr hwnd,string value)=>Run(()=>{var pattern=(TextPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(TextPattern.Pattern);var match=pattern.DocumentRange.FindText(value,false,false)??throw new InvalidOperationException("Selection target is missing");match.Select();return true;});
    internal static Task SelectAll(IntPtr hwnd)=>Run(()=>{((TextPattern)AutomationElement.FromHandle(hwnd).GetCurrentPattern(TextPattern.Pattern)).DocumentRange.Select();return true;});
}
