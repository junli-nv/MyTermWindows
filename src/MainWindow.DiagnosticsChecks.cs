using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    private async Task CheckDiagnosticInteractions(Action<bool,string> check)
    {
        IEnumerable<T> Find<T>(DependencyObject root)where T:DependencyObject{if(root is T item)yield return item;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var child in Find<T>(VisualTreeHelper.GetChild(root,i)))yield return child;}
        async Task Wait(Func<bool> predicate,string name){for(int i=0;i<60&&!predicate();i++)await Task.Delay(100);check(predicate(),name);}
        async Task<DiagnosticsWindow> Open(){await DesktopInput.Activate(this);await DesktopInput.Menu(mainMenu,4,diagnosticsMenu);await Wait(()=>OwnedWindows.OfType<DiagnosticsWindow>().Any(w=>w.IsVisible),"real diagnostic menu opens recorder");var result=OwnedWindows.OfType<DiagnosticsWindow>().Single(w=>w.IsVisible);await DesktopInput.Activate(result);return result;}
        Button Button(Window window,string name)=>Find<Button>(window).Single(b=>b.Name==name);
        var path=Path.Combine(AppContext.BaseDirectory,"synthetic diagnostic export.zip");
        try{
            var window=await Open();await DesktopInput.Click(Button(window,"startDiagnosticRecording"));await Wait(()=>DiagnosticLog.Current.Recording&&Button(window,"markDiagnosticIssue").IsEnabled,"start recording enables marker");await DesktopInput.Click(Button(window,"markDiagnosticIssue"));
            await DesktopInput.Keys(0x12,0x73);await Wait(()=>!window.IsVisible,"diagnostic window closes");check(DiagnosticLog.Current.Recording,"closing diagnostic window preserves recording");
            var pane=Current!.Pane;await DesktopInput.Click(pane);string secret="DIAGNOSTIC_PRIVATE_TEXT_"+Guid.NewGuid().ToString("N");
            await DesktopInput.Text("echo "+secret);await DesktopInput.Keys(0x0D);
            bool executed=false;for(int i=0;i<60;i++){if((await pane.ReadScreen()).Split('\n').Any(l=>l.Trim()==secret)){executed=true;break;}await Task.Delay(100);}check(executed,"diagnostic test executes actual synthetic shell text");
            window=await Open();await DesktopInput.Click(Button(window,"startDiagnosticRecording"));check(!DiagnosticLog.Current.Recording,"stop recording freezes trace");
            await DesktopInput.Click(Button(window,"exportDiagnostics"));bool picked=false;
            for(int i=0;i<60&&!picked;i++){picked=await DesktopInput.TransferPicker(path,appOwned:true);if(!picked)await Task.Delay(100);}
            check(picked,"real diagnostic ZIP save picker confirms destination");await Wait(()=>File.Exists(path)&&new FileInfo(path).Length>0,"diagnostic ZIP is written");
            using(var zip=ZipFile.OpenRead(path)){
                check(zip.Entries.Select(e=>e.FullName).Order().SequenceEqual(new[]{"codex-interface.json","diagnostic.json","summary.en.txt","summary.zh-CN.txt"}),"diagnostic ZIP contains terminal metadata, MCP interface result and both language summaries only");
                foreach(var entry in zip.Entries){using var content=new StreamReader(entry.Open());string value=content.ReadToEnd();check(!value.Contains(secret)&&!value.Contains(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),"every diagnostic entry excludes terminal contents and private user paths");}
                using(var healthReader=new StreamReader(zip.GetEntry("codex-interface.json")!.Open())){using var health=JsonDocument.Parse(healthReader.ReadToEnd());check(health.RootElement.ValueKind==JsonValueKind.Null||health.RootElement.ValueKind==JsonValueKind.Object&&health.RootElement.EnumerateObject().All(p=>new[]{"Success","Stage","Message","CheckedAt"}.Contains(p.Name)),"MCP diagnostics retain only bounded health fields");if(CodexServices.LastHealth is{} expected)check(health.RootElement.GetProperty("Success").GetBoolean()==expected.Success&&health.RootElement.GetProperty("Stage").GetString()==expected.Stage,"exported MCP observation matches actual helper check");}
                using var reader=new StreamReader(zip.GetEntry("diagnostic.json")!.Open());string json=reader.ReadToEnd();using var doc=JsonDocument.Parse(json);
                check(!json.Contains(secret)&&!json.Contains(pane.DiagnosticState)&&!json.Contains(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)),"export excludes actual terminal text and private user path");
                var entries=doc.RootElement.GetProperty("Trace").GetProperty("Entries").EnumerateArray().ToArray();
                check(entries.Any(e=>e.GetProperty("Event").GetString()=="Marker")&&entries.Any(e=>e.GetProperty("Event").GetString()=="Input")&&entries.Any(e=>e.GetProperty("Event").GetString()=="Output"),"export includes real marker and input/output metadata");
            }
            await DesktopInput.Click(Button(window,"clearDiagnosticRecording"));check(DiagnosticLog.Current.Snapshot().Entries.Length==0,"clear removes diagnostic trace");await DesktopInput.Keys(0x12,0x73);await Wait(()=>!window.IsVisible,"cleared diagnostic window closes");
        }finally{DiagnosticLog.Current.Clear();if(File.Exists(path))File.Delete(path);}
    }
}
