using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
namespace MyTerm.Windows;

internal static class TerminalRenderingChecks
{
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]private static extern bool PostMessage(IntPtr hwnd,uint message,IntPtr w,IntPtr l);
    public static async Task Run(Window owner)
    {
        var original=SettingsStore.Current;var lines=new List<string>();
        void Check(bool ok,string name){if(!ok)throw new Exception(name);lines.Add("PASS "+name);File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"rendering-result.txt"),lines);}
        try{
            foreach(var preset in new[]{"nord","light","midnight"}){
                SettingsStore.Save(original with{Theme=preset=="light"?AppTheme.Dark:AppTheme.Light,FontSize=17,Appearance=new(){Preset=preset}});
                // A session override deliberately differs from the application theme/global preset.
                var profile=preset=="midnight"?new ServerProfile{TabAppearance=new(){Preset="midnight",Background="#142839"},TabFontSize=19,TabFontFamily="Consolas"}:null;
                var appearance=profile?.TabAppearance??SettingsStore.Current.Appearance;
                var expected=appearance.Palette(true)["background"];
                var native="FF"+expected[1..].ToUpperInvariant();
                using var pane=new TerminalPane(Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"],_=>{},appearanceProfile:profile);
                Check(pane.SurfaceBackgroundForCheck=="#"+native,preset+": pane background set before native HWND initialization");
                Check(pane.Background is SolidColorBrush brush&&brush.Color.ToString()=="#"+native,preset+": WPF surface matches terminal palette");
                var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);pane.Started+=()=>started.TrySetResult();
                var window=new Window{Owner=owner,Width=810,Height=470,Content=pane,ShowInTaskbar=false,Title="Terminal rendering regression"};
                try{
                    window.Show();await started.Task.WaitAsync(TimeSpan.FromSeconds(12));
                    Check(pane.StartupSnapshot is{} first&&first.Background==expected&&first.FontSize==(profile==null?17:19),preset+": saved/session palette and font applied before process launch");
                    Check(pane.NativeHandleForCheck!=IntPtr.Zero,preset+": real native terminal HWND initialized");
                    if(preset=="nord"){
                        pane.SendInput("echo RENDER_中文_123\r");
                        var watch=Stopwatch.StartNew();while(!(await pane.ReadScreen()).Split('\n').Any(line=>line.Trim()=="RENDER_中文_123")){if(watch.Elapsed.TotalSeconds>6)throw new Exception("First themed terminal lost input/output");await Task.Delay(40);}
                        var before=await pane.ReadScreen();SettingsStore.Save(SettingsStore.Current with{Appearance=new(){Preset="cream"}});await Task.Delay(100);
                        Check(pane.SurfaceBackgroundForCheck=="#FFFBF5E8"&&(await pane.ReadOptions()).GetProperty("background").GetString()=="#FBF5E8","live palette updates native and terminal backgrounds");
                        Check((await pane.ReadScreen()).Contains("RENDER_中文_123"),"live palette change preserves terminal output");
                        foreach(char value in "echo NATIVE_KEYS_中文_789\r")PostMessage(pane.NativeHandleForCheck,0x102,(IntPtr)value,(IntPtr)1);
                        watch.Restart();while(!(await pane.ReadScreen()).Split('\n').Any(line=>line.Trim()=="NATIVE_KEYS_中文_789")){if(watch.Elapsed.TotalSeconds>6)throw new Exception("Native HWND input did not execute");await Task.Delay(40);}
                        Check(true,"native HWND character input executes and renders independent Unicode output");
                        PostMessage(pane.NativeHandleForCheck,0x205,IntPtr.Zero,IntPtr.Zero);watch.Restart();while(!pane.ContextMenuOpenForCheck){if(watch.Elapsed.TotalSeconds>3)throw new Exception("Native right-click menu did not open");await Task.Delay(30);}pane.CloseContextForCheck();Check(true,"native right-button event opens actual MyTerm terminal context menu");
                    }
                    await Task.Delay(120);await pane.CaptureForCheck(Path.Combine(AppContext.BaseDirectory,"startup-"+preset+"-smoke.png"));
                }finally{window.Close();}
            }
        }finally{SettingsStore.Save(original);owner.Activate();}
    }
}
