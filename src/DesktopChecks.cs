using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MyTerm.Windows;
internal static class DesktopChecks
{
    public static async Task Run(Window owner,TerminalPane first,TerminalPane second)
    {
        var lines=new List<string>();var report=Path.Combine(AppContext.BaseDirectory,"desktop-details.txt");
        void Check(bool ok,string name){if(!ok)throw new Exception(name);lines.Add("PASS "+name);File.WriteAllLines(report,lines);}
        async Task<bool> Until(Func<Task<bool>> predicate,int seconds=9){var time=Stopwatch.StartNew();while(time.Elapsed.TotalSeconds<seconds){if(await predicate())return true;await Task.Delay(80);}return false;}
        var original=SettingsStore.Current;
        SettingsStore.Save(original with{CodexDirectory=Path.GetTempPath(),CodexProxyMode=CodexProxyMode.Http,CodexProxyHost="127.0.0.1",CodexProxyPort=12345});
        var dialog=new SettingsWindow{Owner=owner};Exception? failure=null;
        dialog.Loaded+=(_,_)=>{
            try{
                var navigation=(ListBox)dialog.FindName("settingsCategories");
                Check(navigation.Items.Count==12,"settings includes macOS language, theme, highlighting, terminal, jumps, passwords and keys categories");
                for(int i=0;i<12;i++){navigation.SelectedIndex=i;dialog.UpdateLayout();}
                ((ComboBox)dialog.FindName("appTheme")).SelectedIndex=1;
                ((ComboBox)dialog.FindName("terminalTheme")).SelectedIndex=0;
                ((ComboBox)dialog.FindName("terminalPalette")).SelectedIndex=0;
                ((ComboBox)dialog.FindName("terminalFont")).Text="Consolas";
                ((TextBox)dialog.FindName("terminalSize")).Text="18";
                ((TextBox)dialog.FindName("terminalScrollback")).Text="16000";
                ((ComboBox)dialog.FindName("terminalCursor")).SelectedIndex=1;
                ((CheckBox)dialog.FindName("cursorBlink")).IsChecked=false;
                ((ComboBox)dialog.FindName("localShell")).SelectedIndex=1;
                navigation.SelectedIndex=2;dialog.UpdateLayout();
                Capture(dialog,Path.Combine(AppContext.BaseDirectory,"settings-smoke.png"));
                ((Button)dialog.FindName("saveSettings")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }catch(Exception ex){failure=ex;dialog.Close();}
        };
        var saved=dialog.ShowDialog();if(failure!=null)throw failure;
        Check(saved==true&&SettingsStore.Current.FontSize==18,"settings dialog saves through real controls");
        Check(SettingsStore.Current.CodexProxyPort==12345&&SettingsStore.Current.CodexDirectory==Path.GetTempPath(),"ordinary settings save preserves separate Codex configuration");
        Check(SettingsStore.LoadFrom(SettingsStore.FilePath)==SettingsStore.Current,"settings survive reload");
        Check(await Until(async()=>{var a=await first.ReadOptions();var b=await second.ReadOptions();return a.GetProperty("fontSize").GetInt32()==18&&b.GetProperty("fontSize").GetInt32()==18&&a.GetProperty("scrollback").GetInt32()==16000&&a.GetProperty("cursorStyle").GetString()=="bar"&&!a.GetProperty("cursorBlink").GetBoolean()&&a.GetProperty("background").GetString()=="#FAFAFC";}),"font, buffer, cursor and theme apply to both live tabs");
        var draft=new SettingsWindow{Owner=owner};
        draft.Loaded+=(_,_)=>{
            try{
                ((TextBox)draft.FindName("terminalSize")).Text="27";
                ((Button)draft.FindName("restoreSettings")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(SettingsStore.Current.FontSize==18&&((TextBox)draft.FindName("terminalSize")).Text=="12","restore defaults does not apply before save");
            }catch(Exception ex){failure=ex;}
            draft.DialogResult=false;
        };
        draft.ShowDialog();if(failure!=null)throw failure;
        Check(SettingsStore.Current.FontSize==18,"cancel preserves current settings");
        var beforeLanguage=SettingsStore.Current;var instant=new SettingsWindow{Owner=owner};
        instant.Loaded+=(_,_)=>{
            try{
                var choice=(ComboBox)instant.FindName("interfaceLanguage");var draftSize=(TextBox)instant.FindName("terminalSize");draftSize.Text="invalid unsaved draft";
                foreach(var selected in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English,InterfaceLanguage.System,InterfaceLanguage.Chinese}){
                    choice.SelectedIndex=(int)selected;
                    Check(SettingsStore.Current.Language==selected&&SettingsStore.LoadFrom(SettingsStore.FilePath).Language==selected,"language selection applies and persists immediately: "+selected);
                    Check(SettingsStore.Current.FontSize==beforeLanguage.FontSize&&draftSize.Text=="invalid unsaved draft","language autosave preserves unrelated unsaved and persisted settings");
                    Check(instant.Title==L10n.T("MyTerm 设置"),"open settings window changes language immediately");
                }
                instant.DialogResult=false;
            }catch(Exception ex){failure=ex;instant.Close();}
        };
        instant.ShowDialog();if(failure!=null)throw failure;
        Check(SettingsStore.Current.Language==InterfaceLanguage.Chinese&&SettingsStore.Current.FontSize==beforeLanguage.FontSize,"cancel keeps the chosen language without saving other drafts");
        var reopened=new SettingsWindow{Owner=owner};reopened.Loaded+=(_,_)=>{try{Check(((ComboBox)reopened.FindName("interfaceLanguage")).SelectedIndex==(int)InterfaceLanguage.Chinese,"reopened settings retain the immediately saved language");}catch(Exception ex){failure=ex;}reopened.Close();};reopened.ShowDialog();if(failure!=null)throw failure;SettingsStore.Save(beforeLanguage);
        var keys=await first.EvaluateForCheck(@"(()=>{
            const e=(code,ctrlKey=false,shiftKey=false,altKey=false)=>({code,ctrlKey,shiftKey,altKey,metaKey:false});
            const action=window.mytermKeyAction;
            return action(e('Insert',true))==='copy'&&action(e('Insert',false,true))==='paste'&&
            action(e('KeyC',true))===null&&action(e('KeyV',true))===null&&
            action(e('KeyC',true,true))===null&&action(e('PageUp',false,true))==='pageUp'&&
            action(e('Equal',true))==='zoomIn'&&action(e('ContextMenu'))==='menu'&&
            action(e('Tab',true))==='nextTab'&&action(e('Tab',true,true))==='previousTab'&&
            action(e('KeyW',true))===null&&action(e('KeyW',true,true))==='closeTab'&&
            action(e('KeyV',true),{...preferences,windowsClipboardShortcuts:true})==='paste'&&
            action(e('KeyC',true,true),{...preferences,windowsClipboardShortcuts:true})==='interrupt';
        })()");
        Check(keys=="true","mintty clipboard, scrolling, zoom and optional Windows key mappings");
        await first.PasteText(string.Join("\r\n",Enumerable.Range(1,120).Select(i=>"echo PASTE_"+i+"_中文"))+"\r\n");
        var pasteComplete=await Until(async()=>Regex.Matches(await first.ReadScreen(),@"(?m)^PASTE_[0-9]+_中文\s*$").Count==120);
        if(!pasteComplete)File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"paste-failure.txt"),await first.ReadScreen());
        Check(pasteComplete,"120-line CRLF paste executes and renders every line");
        first.SendInput("for /L %i in (1,1,4000) do @echo OUTPUT_%i_中文\r");
        Check(await Until(async()=>Regex.Matches(await first.ReadScreen(),@"(?m)^OUTPUT_[0-9]+_中文\s*$").Count==4000,14),"4000 numbered Unicode output lines render without gaps");
        var rendered=await first.ReadScreen();
        var ids=Regex.Matches(rendered,@"(?m)^OUTPUT_([0-9]+)_中文\s*$").Select(m=>int.Parse(m.Groups[1].Value)).ToHashSet();
        Check(ids.SetEquals(Enumerable.Range(1,4000)),"output sequence contains every numbered line");
        var wrapped="WRAPPED_"+string.Concat(Enumerable.Repeat("中文abc😀",80))+"_END";
        first.SendInput("echo "+wrapped+"\r");
        async Task<bool> HasLogicalLine(){var literal=System.Text.Json.JsonSerializer.Serialize(wrapped);return await first.EvaluateForCheck("(()=>{terminal.selectAll();const value=terminal.getSelection();terminal.clearSelection();return value.includes("+literal+");})()")=="true";}
        if(!await Until(HasLogicalLine)){
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"wrap-screen.txt"),await first.ReadScreen());
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"wrap-buffer.json"),await first.EvaluateForCheck("JSON.stringify(Array.from({length:terminal.buffer.active.length},(_,i)=>({text:terminal.buffer.active.getLine(i)?.translateToString(true),wrapped:terminal.buffer.active.getLine(i)?.isWrapped})).slice(-30))"));
            throw new Exception("wrapped Chinese and emoji copy as one logical line");
        }
        Check(true,"wrapped Chinese and emoji copy as one logical line");
        double width=owner.Width;owner.Width=1000;await Task.Delay(500);
        Check(await Until(HasLogicalLine),"resize preserves wrapped Unicode output and copy boundaries");owner.Width=width;
        var beforeFeatures=SettingsStore.Current;
        SettingsStore.Save(beforeFeatures with{Highlighting=beforeFeatures.Highlighting with{Enabled=true,IncludeLocal=true,PreserveAnsi=false},Selection=TerminalSelection.SingleClickWord});
        first.SendInput("echo error MYTERM_HIGHLIGHT_OK\r");
        Check(await Until(async()=>await first.EvaluateForCheck("window.mytermHighlightCount()>0")=="true"),"keyword coloring creates render-only terminal decorations");
        Check((await first.ReadScreen()).Contains("error MYTERM_HIGHLIGHT_OK"),"keyword coloring preserves original terminal text");
        var selection=await first.EvaluateForCheck(@"(()=>{const buffer=terminal.buffer.active;let line=-1;for(let i=0;i<buffer.length;i++)if(buffer.getLine(i).translateToString(true).startsWith('error MYTERM_HIGHLIGHT_OK'))line=i;if(line<0)return false;terminal.scrollToBottom();const box=terminal.element.querySelector('.xterm-screen').getBoundingClientRect();selectClickedWord({clientX:box.left+2.5*box.width/terminal.cols,clientY:box.top+(line-buffer.viewportY+0.5)*box.height/terminal.rows,detail:1});const word=terminal.getSelection();terminal.clearSelection();return word==='error';})()");
        Check(selection=="true","macOS-style single-click word selection uses terminal cells");
        SettingsStore.Save(beforeFeatures with{History=beforeFeatures.History with{MemoryMiB=16}});
        Check(await Until(async()=>(await first.ReadOptions()).GetProperty("scrollback").GetInt32()<16000),"shared history memory budget reduces effective scrollback");
        SettingsStore.Save(beforeFeatures);
        second.SendInput("echo FINAL_OUTPUT_BEFORE_EXIT&exit 0\r");
        Check(await Until(()=>Task.FromResult(second.Stopped)),"session exit waits until output is drained");
        Check((await second.ReadScreen()).Contains("FINAL_OUTPUT_BEFORE_EXIT"),"final output remains visible after exit");
        await CygwinDesktopCheck.Run(owner,Check);
        await ThemeDesktopChecks.Run(owner,Check);
        WindowThemeAudit.Run(owner,Check);
        SettingsStore.Save(original);
        Check(SettingsStore.Current.LocalShell==LocalShell.WindowsPowerShell,"test settings restored in isolated test file");
    }
    internal static void Capture(Window window,string path)
    {
        window.UpdateLayout();var content=(FrameworkElement)window.Content;var width=Math.Max(1,(int)Math.Ceiling(content.ActualWidth));var height=Math.Max(1,(int)Math.Ceiling(content.ActualHeight));var target=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        var drawing=new DrawingVisual();using(var context=drawing.RenderOpen()){context.DrawRectangle(window.Background,null,new Rect(0,0,width,height));context.DrawRectangle(new VisualBrush(content){Stretch=Stretch.Fill},null,new Rect(0,0,width,height));}target.Render(drawing);var pixels=new byte[width*height*4];target.CopyPixels(pixels,width*4,0);bool drawn=false;for(int i=0;i<pixels.Length;i+=4)if(pixels[i]!=pixels[0]||pixels[i+1]!=pixels[1]||pixels[i+2]!=pixels[2]){drawn=true;break;}if(!drawn)throw new InvalidOperationException("Window screenshot contains no rendered content: "+window.GetType().Name+" visible="+window.IsVisible+" contentVisible="+content.IsVisible+" opacity="+content.Opacity+" size="+content.RenderSize);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));using var file=File.Create(path);encoder.Save(file);
    }
}
