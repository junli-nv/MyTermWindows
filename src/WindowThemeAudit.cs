using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MyTerm.Windows;

internal static class WindowThemeAudit
{
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root){yield return root;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var item in Descendants(VisualTreeHelper.GetChild(root,i)))yield return item;}
    public static void Run(Window owner,Action<bool,string> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--smoke-test"))throw new InvalidOperationException("Window audit requires the isolated smoke profile store");
        var original=SettingsStore.Current;var originalJumps=JumpLibrary.Load();var keyDirectory=Path.Combine(ProfileStore.DirectoryPath,"Keys");Directory.CreateDirectory(keyDirectory);var key=Path.Combine(keyDirectory,"synthetic-audit-"+Guid.NewGuid().ToString("N"));File.WriteAllText(key,"-----BEGIN OPENSSH PRIVATE KEY-----\nSYNTHETIC_UI_ONLY\n-----END OPENSSH PRIVATE KEY-----\n");
        var jump=new ServerProfile{Name="Synthetic jump",Host="gateway.invalid",User="fixture",KeyFile=key};JumpLibrary.Save(originalJumps.Append(jump));var profile=new ServerProfile{Name="Synthetic window audit",Host="example.invalid",DetailedJumps=new([JumpServer.From(jump)])};
        try{
            foreach(var mode in new[]{AppTheme.Dark,AppTheme.Light}){
                SettingsStore.Save(original with{Theme=mode});
                var windows=new Window[]{new SettingsWindow(),new ProfileDialog(profile),new JumpManagerWindow(),new SshKeyWindow(),new CredentialWindow(),new HistoryWindow(),new SftpWindow(profile),new SshConnectionTestWindow(profile),new SshPasswordWindow("Synthetic authentication","Synthetic prompt",false),new CodexConnectionWindow(_=>false),new CodexExecutionWindow(()=>[]),new AboutWindow(),new ForwardManagerWindow([]),new TransferConflictWindow("Synthetic file"),new RenameTabWindow("Synthetic tab"),new SshKeyPermissionWindow()};
                foreach(var window in windows){window.Owner=owner;Exception? failure=null;window.Loaded+=async(_,_)=>{try{await Task.Delay(80);
                    var elements=Descendants(window).ToArray();foreach(var expander in elements.OfType<Expander>())expander.IsExpanded=true;
                    if(window is ProfileDialog&&mode==AppTheme.Dark){var panels=elements.OfType<Border>().Where(border=>border.CornerRadius.TopLeft==7).ToArray();SettingsStore.Save(original with{Theme=AppTheme.Light});window.UpdateLayout();var expected=((SolidColorBrush)window.FindResource("SurfaceBrush")).Color;check(panels.Length>0&&panels.All(border=>border.Background is SolidColorBrush brush&&brush.Color==expected),"open jump/SSH editor updates card colors on live theme change");SettingsStore.Save(original with{Theme=AppTheme.Dark});}
                    var pages=window is CodexConnectionWindow?(ListBox)window.FindName("codexCategories"):null;
                    int count=pages?.Items.Count??1;for(int page=0;page<count;page++){
                        if(pages!=null)pages.SelectedIndex=page;window.UpdateLayout();L10n.Refresh();await Task.Delay(40);
                        if(mode==AppTheme.Dark){foreach(var item in Descendants(window).OfType<FrameworkElement>().Where(item=>item.IsVisible&&item.IsEnabled)){
                            Brush? brush=item switch{TextBlock text when text.Text.Length>0=>text.Foreground,Control control=>control.Foreground,_=>null};
                            if(brush is SolidColorBrush color&&color.Color.R<50&&color.Color.G<50&&color.Color.B<50)throw new Exception("Dark text in "+window.GetType().Name+": "+item.GetType().Name);
                        }}
                        DesktopChecks.Capture(window,Path.Combine(AppContext.BaseDirectory,"audit-"+window.GetType().Name+"-"+mode+"-"+page+"-smoke.png"));
                        if(window is ProfileDialog){var section=Descendants(window).OfType<Expander>().First();section.BringIntoView();window.UpdateLayout();await Task.Delay(40);DesktopChecks.Capture(window,Path.Combine(AppContext.BaseDirectory,"audit-jump-chain-"+mode+"-smoke.png"));}
                    }
                    check(true,"window theme audit "+mode+": "+window.GetType().Name);
                }catch(Exception ex){failure=ex;}finally{window.Close();}};window.ShowDialog();if(failure!=null)throw failure;}
                foreach(var buttons in new[]{MessageBoxButton.OK,MessageBoxButton.OKCancel,MessageBoxButton.YesNo,MessageBoxButton.YesNoCancel}){
                    var dialog=new ThemedMessageWindow("关闭窗口将结束所有会话。继续？","MyTerm",buttons,MessageBoxImage.Question){Owner=owner};
                    dialog.Loaded+=async(_,_)=>{dialog.UpdateLayout();L10n.Refresh();await Task.Delay(80);DesktopChecks.Capture(dialog,Path.Combine(AppContext.BaseDirectory,"audit-confirm-"+mode+"-"+buttons+"-smoke.png"));dialog.Close();};dialog.ShowDialog();
                    check(dialog.Result==(buttons==MessageBoxButton.OK?MessageBoxResult.OK:buttons==MessageBoxButton.YesNo?MessageBoxResult.No:MessageBoxResult.Cancel),"caption close retains safe themed dialog result: "+buttons+" "+mode);
                    var affirmative=buttons is MessageBoxButton.YesNo or MessageBoxButton.YesNoCancel?MessageBoxResult.Yes:MessageBoxResult.OK;var accept=new ThemedMessageWindow("Synthetic confirmation","MyTerm",buttons,MessageBoxImage.None){Owner=owner};accept.Loaded+=(_,_)=>Descendants(accept).OfType<Button>().Single(button=>Equals(button.Tag,affirmative)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));accept.ShowDialog();check(accept.Result==affirmative,"themed dialog affirmative button result: "+buttons+" "+mode);
                }
            }
            using var association=new CodexSshAssociation(owner,profile,new(Guid.NewGuid(),"Synthetic quota",profile.Endpoint),()=>Task.FromResult(""),()=>true,"",false,true);
            var execution=new CodexExecutionWindow(()=>[association],association){Owner=owner};Exception? quotaFailure=null;
            execution.Loaded+=(_,_)=>{try{((TextBox)execution.FindName("executionCommands")).Text="42";((Button)execution.FindName("applyExecution")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check(association.ExecutionState.Preferences.Commands==42&&association.ExecutionState.Used==0,"execution quota editor updates the existing association immediately");check(SettingsStore.Current.CodexExecution==original.CodexExecution,"live quota edit preserves new-session defaults unless requested");}catch(Exception ex){quotaFailure=ex;}finally{execution.Close();}};execution.ShowDialog();if(quotaFailure!=null)throw quotaFailure;
        }finally{SettingsStore.Save(original);JumpLibrary.Save(originalJumps);File.Delete(key);}
    }
}
