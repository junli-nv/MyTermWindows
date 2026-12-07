using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
namespace MyTerm.NativePrototype;
internal static class PrototypeChecks
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
    internal static async Task Run(PrototypeWindow window,NativeSession first)
    {
        var lines=new List<string>();void Check(bool ok,string text){if(!ok)throw new Exception(text);lines.Add("PASS "+text);File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"native-checks.txt"),lines);}
        await Until(()=>Task.FromResult(first.Running),10);await Task.Delay(400);
        first.WriteInput("echo NATIVE_INPUT_中文_42\r");
        await Until(()=>Task.FromResult(System.Text.RegularExpressions.Regex.Matches(first.RawOutput,"NATIVE_INPUT_中文_42").Count>=2),8);
        Check(true,"production ConPTY session accepts terminal input and returns independent Unicode shell output");
        var hwnd=new WindowInteropHelper(window).Handle;
        var inspection=await Task.Run(()=>{
            var root=AutomationElement.FromHandle(hwnd);var all=root.FindAll(TreeScope.Descendants,System.Windows.Automation.Condition.TrueCondition);var found=new List<object>();string? screen=null;
            foreach(AutomationElement element in all){
                string name=element.Current.Name,cls=element.Current.ClassName;
                if(element.TryGetCurrentPattern(TextPattern.Pattern,out var p)){var text=((TextPattern)p).DocumentRange.GetText(-1);found.Add(new{cls,name,pattern="TextPattern",text});if(text.Contains("NATIVE_INPUT_中文_42"))screen=text;}
                else found.Add(new{cls,name,pattern="none"});
            }
            return (screen,found);
        }).WaitAsync(TimeSpan.FromSeconds(8));
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"native-uia.json"),JsonSerializer.Serialize(inspection.found,new JsonSerializerOptions{WriteIndented=true}));
        Check(inspection.screen!=null,"native rendered terminal exposes actual screen text through UI Automation");
        var view=window.Terminals[0].View;var terminalHwnd=NativeScreen.Handle(view);
        foreach(char c in "echo NATIVE_KEY_中文_43\r")PostMessage(terminalHwnd,0x102,(IntPtr)c,(IntPtr)1);
        await Until(async()=>Regex.IsMatch(await NativeScreen.Read(terminalHwnd),@"(?m)^NATIVE_KEY_中文_43\s*$"),8);
        Check(true,"native HWND character input reaches the real shell and renders independently verified output");
        await NativeScreen.Select(terminalHwnd,"NATIVE_KEY_中文_43");
        Check(view.GetSelectedText()=="NATIVE_KEY_中文_43","native Unicode selection returns exact text through the public copy API");
        var clock=Stopwatch.StartNew();first.WriteInput("for /L %i in (1,1,4000) do @echo NATIVE_OUT_%i_中文\r");
        await Until(async()=>Regex.Matches(await NativeScreen.Read(terminalHwnd,2*1024*1024),@"(?m)^NATIVE_OUT_[0-9]+_中文\s*$").Count==4000,15);
        long outputMilliseconds=clock.ElapsedMilliseconds;
        Check(true,"native screen contains all 4000 actual Unicode shell output lines");
        var last=await NativeScreen.Read(terminalHwnd,2*1024*1024);window.Width=840;await Task.Delay(200);
        Check(Regex.Matches(await NativeScreen.Read(terminalHwnd,2*1024*1024),@"(?m)^NATIVE_OUT_[0-9]+_中文\s*$").Count==4000,"resize preserves actual scrollback content");
        var second=window.AddCmd();await Until(()=>Task.FromResult(second.Running),8);first.WriteInput("echo HIDDEN_NATIVE_44\r");
        await Until(()=>Task.FromResult(Regex.Matches(first.RawOutput,"HIDDEN_NATIVE_44").Count>=2),8);
        window.SelectedIndex=0;await Task.Delay(150);
        Check((await NativeScreen.Read(terminalHwnd)).Contains("HIDDEN_NATIVE_44")&&first.Running&&second.Running,"tab switching preserves native buffer and hidden sessions continue receiving output");
        first.RenderFixture("\x1b[2J\x1b[HOLD_VISIBLE\rNEW_VISIBLE\x1b[K");await Task.Delay(80);
        var rewritten=await NativeScreen.Read(terminalHwnd);
        Check(rewritten.Contains("NEW_VISIBLE")&&!rewritten.Contains("OLD_VISIBLE"),"screen reads respect carriage return and erase rather than stripping raw ANSI logs");
        first.RenderFixture("\x1b[?1049h\x1b[2J\x1b[H独立备用屏_45");await Task.Delay(80);
        var alternate=await NativeScreen.Read(terminalHwnd);
        Check(alternate.Contains("独立备用屏_45")&&!alternate.Contains("NATIVE_OUT_"),"screen reads track active alternate screen without leaking primary scrollback");
        first.RenderFixture("\x1b[?1049l");await Task.Delay(80);
        Check((await NativeScreen.Read(terminalHwnd)).Contains("NEW_VISIBLE"),"leaving alternate screen restores primary content");
        var pixels=NativeScreen.Capture(hwnd,Path.Combine(AppContext.BaseDirectory,"native-terminal-smoke.png"));
        Check(pixels.NordPixels>50000&&pixels.OtherPixels>1000,"actual native window capture contains Nord background and rendered content");
        Check(!Process.GetCurrentProcess().Modules.Cast<ProcessModule>().Any(module=>module.ModuleName.Contains("WebView",StringComparison.OrdinalIgnoreCase)),"native process loads no WebView module");
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"native-metrics.json"),JsonSerializer.Serialize(new{window.FirstReadyMilliseconds,Output4000Milliseconds=outputMilliseconds,WorkingSetBytes=Process.GetCurrentProcess().WorkingSet64,PrivateBytes=Process.GetCurrentProcess().PrivateMemorySize64}));
        lines.Add("SCOPE manual IME, selection, DPI, graphics, SSH and Codex not yet accepted");File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"native-checks.txt"),lines);
        Application.Current.Shutdown(0);
    }
    internal static async Task Until(Func<Task<bool>> test,int seconds){var clock=Stopwatch.StartNew();while(clock.Elapsed.TotalSeconds<seconds){if(await test())return;await Task.Delay(40);}throw new TimeoutException("Native prototype check timed out");}
}
