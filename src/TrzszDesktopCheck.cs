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
                DesktopInput.Trace=s=>File.AppendAllText(Path.Combine(AppContext.BaseDirectory,"trzsz-ui-trace.txt"),s+"\n");DesktopInput.RequireDesktop();await DesktopInput.Activate(owner);await Wait(()=>Task.FromResult(auth.IsAuthenticated&&pane.Running),"authentication");DesktopInput.AllowTransferHelper(pane.TransferHelperProcessIdForCheck);
                await Command("cd /d "+Q(uploads));await Command("set \"PATH="+Path.Combine(AppContext.BaseDirectory,"Transfer")+";%PATH%\"");
                async Task InterruptTransfer(){
                    var large=Path.Combine(root,"interrupted transfer.bin");const long length=128L*1024*1024;var chunk=new byte[1024*1024];using(var file=File.Create(large)){for(long n=0;n<length;n+=chunk.Length){RandomNumberGenerator.Fill(chunk);file.Write(chunk);}}
                    var remote=Path.Combine(uploads,Path.GetFileName(large));var before=SettingsStore.Current;SettingsStore.Save(before with{WindowsClipboardShortcuts=false});
                    try{
                        await Command("trz -y -c no -B 64K");await Wait(()=>DesktopInput.TransferPicker(large),"interrupt fixture chooser did not open");await Wait(()=>{try{return Task.FromResult(File.Exists(remote)&&new FileInfo(remote).Length>0&&new FileInfo(remote).Length<length);}catch(IOException){return Task.FromResult(false);}},"actual interrupt fixture upload did not start");
                        await DesktopInput.Activate(owner);await DesktopInput.Click(pane);await DesktopInput.Keys(0x11,0x43);await Wait(async()=>{string screen=await pane.ReadScreen();return screen.Contains("\nStopped")&&System.Text.RegularExpressions.Regex.IsMatch(screen,@">\s*\z");},"active transfer did not stop and return to the actual shell prompt");await Command("echo MYTERM_TRZSZ_INTERRUPT_OK");await Wait(async()=> (await pane.ReadScreen()).Split('\n').Any(line=>line.Trim()=="MYTERM_TRZSZ_INTERRUPT_OK"),"Ctrl+C did not cancel active transfer and restore shell input");
                        check(File.Exists(remote)&&new FileInfo(remote).Length<length,label+" cancelled transfer retains a partial file without completing");check(true,label+" active trzsz transfer Ctrl+C cancels and returns to shell");
                    }finally{SettingsStore.Save(before);try{File.Delete(large);}catch(IOException){}}
                }
                if(Environment.GetCommandLineArgs().Contains("--trzsz-interrupt-test")){await InterruptTransfer();await Command("exit");await Wait(()=>Task.FromResult(pane.Stopped),"SSH exit");return;}
                if(!Environment.GetCommandLineArgs().Contains("--drop-ui-test")){
                await InterruptTransfer();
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
                }
                async Task Drop(string[] paths,bool accept){
                    await DesktopInput.Activate(owner);
                    var manifest=Path.Combine(root,"drag-manifest-"+Guid.NewGuid().ToString("N")+".json");File.WriteAllText(manifest,System.Text.Json.JsonSerializer.Serialize(paths));File.WriteAllText(manifest+".position",System.Text.Json.JsonSerializer.Serialize(new[]{owner.Left+owner.ActualWidth-230,owner.Top+45}));
                    var start=new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true};foreach(var arg in new[]{"--file-drag-fixture",manifest,"--ssh-integration"})start.ArgumentList.Add(arg);
                    using var helper=System.Diagnostics.Process.Start(start)!;
                    try{
                        await Wait(()=>Task.FromResult(File.Exists(manifest+".hwnd")),"independent file drag fixture window");
                        await DesktopInput.DragFiles(helper,pane,new IntPtr(long.Parse(File.ReadAllText(manifest+".hwnd"))),manifest+".trace");
                        await Wait(()=>Task.FromResult(Application.Current!.Windows.OfType<ThemedMessageWindow>().Any(w=>w.IsVisible)),"dropped files confirmation");
                        var dialog=Application.Current!.Windows.OfType<ThemedMessageWindow>().Single(w=>w.IsVisible);var content=(System.Windows.Controls.DockPanel)dialog.Content;
                        var action=content.Children.OfType<System.Windows.Controls.StackPanel>().SelectMany(p=>p.Children.OfType<System.Windows.Controls.Button>()).Single(b=>Equals(b.Tag,accept?MessageBoxResult.OK:MessageBoxResult.Cancel));await DesktopInput.Click(action);
                        await Wait(()=>Task.FromResult(File.Exists(manifest+".effect")),"actual OLE drop result");
                        check(File.ReadAllText(manifest+".effect")=="Copy",label+" native HWND accepts actual cross-process file drag as Copy");
                    }catch(Exception e){throw new Exception(e.Message+"; drag fixture exited="+helper.HasExited+(helper.HasExited?" exit="+helper.ExitCode:"")+"; trace="+(File.Exists(manifest+".trace")?File.ReadAllText(manifest+".trace"):"none")+"; error="+(File.Exists(manifest+".error")?File.ReadAllText(manifest+".error"):"none"),e);}
                    finally{if(!helper.HasExited){helper.CloseMainWindow();if(!helper.WaitForExit(3000))helper.Kill();}}
                    await DesktopInput.Activate(owner);await Task.Delay(1000);
                }
                var cancelled=Path.Combine(root,"cancelled drag 中文.bin");File.WriteAllBytes(cancelled,payload);var originalSettings=SettingsStore.Current;
                foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){SettingsStore.Save(SettingsStore.Current with{Theme=theme,Language=language});await Drop([cancelled],false);check(!File.Exists(Path.Combine(uploads,Path.GetFileName(cancelled))),label+" real file drop confirmation cancellation "+theme+"/"+language);}
                SettingsStore.Save(originalSettings);
                check(!File.Exists(Path.Combine(uploads,Path.GetFileName(cancelled))),label+" cancelling file drop does not upload");await Command("echo MYTERM_DROP_CANCEL_OK");await Wait(async()=> (await pane.ReadScreen()).Split('\n').Any(s=>s.Trim()=="MYTERM_DROP_CANCEL_OK"),"shell input after cancelled drop");
                var dragFile=Path.Combine(root,"drag payload 中文.bin");File.WriteAllBytes(dragFile,payload);var dragFolder=Path.Combine(root,"drag folder 中文");Directory.CreateDirectory(Path.Combine(dragFolder,"nested"));File.WriteAllBytes(Path.Combine(dragFolder,"nested","inner 😀.bin"),payload);
                await Drop([dragFile,dragFolder],true);await Hash(Path.Combine(uploads,Path.GetFileName(dragFile)));await Hash(Path.Combine(uploads,Path.GetFileName(dragFolder),"nested","inner 😀.bin"));await Task.Delay(1000);
                check(File.Exists(dragFile)&&File.Exists(Path.Combine(dragFolder,"nested","inner 😀.bin")),label+" uploaded drag sources remain on local machine");check(true,label+" dragged file and recursive folder Unicode binary SHA256");
                await Command("echo MYTERM_DROP_UPLOAD_OK");await Wait(async()=> (await pane.ReadScreen()).Split('\n').Any(s=>s.Trim()=="MYTERM_DROP_UPLOAD_OK"),"shell input after file/folder drop upload");
                await Command("exit");await Wait(()=>Task.FromResult(pane.Stopped),"SSH exit");
            }catch(Exception ex){failure=new Exception(ex.Message+"; synthetic terminal: "+await pane.ReadScreen().WaitAsync(TimeSpan.FromSeconds(2)),ex);}finally{DesktopInput.Trace=null;DesktopInput.ClearTransferHelper();pane.Dispose();owner.Close();}
        };owner.Show();Dispatcher.PushFrame(frame);if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
