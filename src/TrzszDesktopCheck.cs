using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Threading;
namespace MyTerm.Windows;

internal static class TrzszDesktopCheck
{
    internal static void Run(ServerProfile profile,string directory,Action<bool,string> check,string label)
    {
        if(Application.Current==null){var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};SettingsStore.Initialize(true);L10n.Initialize(app);UiTheme.Initialize(app);}
        var root=Path.Combine(directory,"desktop-transfer-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        var home=Path.Combine(root,"home");var uploads=Path.Combine(root,"uploaded");var downloads=Path.Combine(root,"downloaded");foreach(var d in new[]{home,uploads,downloads})Directory.CreateDirectory(d);
        Directory.CreateDirectory(Path.Combine(home,"Desktop"));Directory.CreateDirectory(Path.Combine(home,"Downloads"));File.WriteAllText(Path.Combine(home,".trzsz.conf"),"DefaultUploadPath = "+root.Replace('\\','/')+"\n");
        var source=Path.Combine(root,"binary payload 中文.bin");var payload=RandomNumberGenerator.GetBytes(65579);File.WriteAllBytes(source,payload);
        var owner=new Window{Title="Isolated trzsz acceptance: "+label,Width=1000,Height=680,ShowInTaskbar=false};
        using var auth=SshAuthentication.Create(profile,owner).GetAwaiter().GetResult();
        var env=auth.Environment.ToDictionary(p=>p.Key,p=>p.Value);env["USERPROFILE"]=home;
        using var pane=new TerminalPane(SshTools.Executable,auth.Arguments(false).Concat(["cmd.exe /d /q /k"]).ToArray(),_=>{},workingDirectory:root,environment:env,remote:true,logging:SessionLogging.Never);
        owner.Content=pane;var frame=new DispatcherFrame();Exception? failure=null;owner.Closed+=(_,_)=>frame.Continue=false;
        owner.Loaded+=async(_,_)=>{
            async Task Wait(Func<Task<bool>> test,string message){for(int i=0;i<200;i++){if(await test())return;await Task.Delay(100);}throw new Exception(label+": "+message+"; "+pane.DiagnosticState);}
            async Task Command(string text){await DesktopInput.Activate(owner);await DesktopInput.Click(pane);await DesktopInput.Text(text);await DesktopInput.Keys(0x0D);}
            async Task Hash(string path){await Wait(()=>{try{return Task.FromResult(File.Exists(path)&&SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(SHA256.HashData(payload)));}catch(IOException){return Task.FromResult(false);}},"complete transferred binary SHA256 missing");}
            string Q(string value)=>"\""+value+"\"";
            try{
                DesktopInput.Trace=s=>File.AppendAllText(Path.Combine(AppContext.BaseDirectory,"trzsz-ui-trace.txt"),s+"\n");DesktopInput.RequireDesktop();await DesktopInput.Activate(owner);await Wait(()=>Task.FromResult(auth.IsAuthenticated&&pane.Running),"authentication");DesktopInput.AllowTransferHelper(pane.ProcessIdForCheck);
                await Command("cd /d "+Q(uploads));await Command("set \"PATH="+Path.Combine(AppContext.BaseDirectory,"Transfer")+";%PATH%\"");
                // A real remote command must trigger the helper's visible Windows picker.
                await Command("trz -y");await Wait(()=>DesktopInput.TransferPicker(source),"upload chooser did not open");await Hash(Path.Combine(uploads,Path.GetFileName(source)));await Wait(async()=> (await pane.ReadScreen()).Contains("Saved 1 file/directory"),"upload completion output");await Task.Delay(700);check(true,label+" actual native terminal trz upload picker and binary SHA256");
                await Command("tsz -y "+Q(source));await Wait(()=>DesktopInput.TransferPicker(downloads),"download destination chooser did not open");await Hash(Path.Combine(downloads,Path.GetFileName(source)));await Task.Delay(700);check(true,label+" actual native terminal tsz destination picker and binary SHA256");
                await Command("trz");await Wait(()=>DesktopInput.TransferPicker(null),"cancellation chooser did not open");await Task.Delay(500);await Command("echo MYTERM_TRZSZ_CANCEL_OK");await Wait(async()=> (await pane.ReadScreen()).Split('\n').Any(s=>s.Trim()=="MYTERM_TRZSZ_CANCEL_OK"),"shell did not recover after picker cancellation");check(true,label+" cancelled real transfer picker returns to usable SSH shell");
                File.Delete(Path.Combine(uploads,Path.GetFileName(source)));
                await DesktopInput.Click(pane,true);await Wait(()=>Task.FromResult(pane.ContextMenuOpenForCheck),"terminal context menu");
                var uploadMenu=pane.ContextMenuForCheck!.Items.OfType<System.Windows.Controls.MenuItem>().Single(m=>Equals(m.Header,L10n.T("trzsz 上传文件…")));
                var uploadAction=DesktopInput.Click(uploadMenu);await Wait(()=>DesktopInput.TransferPicker(source,true),"MyTerm right-click upload picker");
                await Wait(()=>Task.FromResult(Application.Current!.Windows.OfType<ThemedMessageWindow>().Any(w=>w.IsVisible)),"upload shell confirmation");
                var confirm=Application.Current!.Windows.OfType<ThemedMessageWindow>().Single(w=>w.IsVisible);var rootPanel=(System.Windows.Controls.DockPanel)confirm.Content;
                var button=rootPanel.Children.OfType<System.Windows.Controls.StackPanel>().SelectMany(p=>p.Children.OfType<System.Windows.Controls.Button>()).Single(b=>Equals(b.Tag,MessageBoxResult.OK));await DesktopInput.Click(button);await uploadAction;
                await Hash(Path.Combine(uploads,Path.GetFileName(source)));await Task.Delay(700);check(true,label+" terminal context upload uses actual MyTerm picker, confirmation and binary SHA256");
                await DesktopInput.Click(pane,true);await Wait(()=>Task.FromResult(pane.ContextMenuOpenForCheck),"transfer help context menu");await DesktopInput.Click(pane.ContextMenuForCheck!.Items.OfType<System.Windows.Controls.MenuItem>().Single(m=>Equals(m.Header,L10n.T("trzsz 使用说明…"))));
                await Wait(()=>Task.FromResult(Application.Current!.Windows.OfType<Window>().Any(w=>w.Owner==owner&&w.IsVisible)),"transfer usage help opens");await DesktopInput.Keys(0x1B);check(!Application.Current!.Windows.OfType<Window>().Any(w=>w.Owner==owner&&w.IsVisible),label+" transfer usage help closes with Escape");
                await Command("exit");await Wait(()=>Task.FromResult(pane.Stopped),"SSH exit");
            }catch(Exception ex){failure=new Exception(ex.Message+"; synthetic terminal: "+await pane.ReadScreen().WaitAsync(TimeSpan.FromSeconds(2)),ex);}finally{DesktopInput.Trace=null;DesktopInput.ClearTransferHelper();pane.Dispose();owner.Close();}
        };owner.Show();Dispatcher.PushFrame(frame);if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
