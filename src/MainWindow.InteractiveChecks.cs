using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private async Task InteractiveWalkthrough()
    {
        string report=Path.Combine(AppContext.BaseDirectory,Environment.GetCommandLineArgs().Contains("--mouse-ui-test")?"mouse-ui-result.txt":Environment.GetCommandLineArgs().Contains("--tmux-ui-test")?"tmux-ui-result.txt":"interactive-ui-result.txt");
        File.WriteAllText(report,$"BUILD {Environment.ProcessPath} {GetType().Assembly.GetName().Version}\nINPUT {(Environment.GetCommandLineArgs().Contains("--uia-input")?"Windows UI Automation + real keyboard":"Windows SendInput mouse + keyboard")}\n");
        DesktopInput.Trace=text=>File.AppendAllText(report,text+"\n");
        System.Windows.Input.InputManager.Current.PreProcessInput+=(_,e)=>{if(e.StagingItem.Input is System.Windows.Input.KeyEventArgs key&&key.RoutedEvent==System.Windows.Input.Keyboard.PreviewKeyDownEvent)File.AppendAllText(report,$"KEY input focus={System.Windows.Input.Keyboard.FocusedElement?.GetType().Name} modifiers={System.Windows.Input.Keyboard.Modifiers}\n");};
        System.Windows.Input.InputManager.Current.PreProcessInput+=(_,e)=>{if(e.StagingItem.Input is System.Windows.Input.MouseButtonEventArgs mouse&&mouse.RoutedEvent==System.Windows.Input.Mouse.PreviewMouseDownEvent){var hit=System.Windows.Input.Mouse.DirectlyOver as DependencyObject;var chain=new List<string>();while(hit!=null){chain.Add(hit.GetType().Name+"/"+(hit as FrameworkElement)?.Name);hit=hit is Visual?VisualTreeHelper.GetParent(hit):LogicalTreeHelper.GetParent(hit);}File.AppendAllText(report,$"INPUT mouse={mouse.ChangedButton} hit={string.Join('>',chain)}\n");}};
        AddHandler(System.Windows.Input.Mouse.PreviewMouseDownEvent,new System.Windows.Input.MouseButtonEventHandler((_,e)=>File.AppendAllText(report,$"MOUSE {e.ChangedButton} source={e.OriginalSource?.GetType().Name}/{(e.OriginalSource as FrameworkElement)?.Name} selected={tabs.SelectedIndex}\n")),true);
        void Pass(string text)=>File.AppendAllText(report,"PASS "+text+"\n");
        void Assert(bool condition,string text){if(!condition)throw new Exception(text);Pass(text);}
        async Task Wait(Func<bool> condition,string text){for(int i=0;i<50&&!condition();i++)await Task.Delay(100);Assert(condition(),text);}
        IEnumerable<T> Visuals<T>(DependencyObject root) where T:DependencyObject
        {
            if(root is T value)yield return value;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var child in Visuals<T>(VisualTreeHelper.GetChild(root,i)))yield return child;
        }
        async Task Menu(int index,MenuItem item){await DesktopInput.Menu(mainMenu,index,item);Pass("menu command invoked through visible ancestors: "+item.Name);}
        async Task<Window> Dialog(int index,MenuItem item,Type expected)
        {
            await Menu(index,item);
            await Wait(()=>Application.Current.Windows.OfType<Window>().Any(w=>w!=this&&w.GetType()==expected&&w.IsVisible),"real menu opened "+expected.Name);
            var result=Application.Current.Windows.OfType<Window>().Single(w=>w!=this&&w.GetType()==expected&&w.IsVisible);
            result.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((_,e)=>File.AppendAllText(report,"BUTTON "+(e.OriginalSource as FrameworkElement)?.Name+"\n")),true);
            return result;
        }
        async Task Dismiss(Window window){await DesktopInput.Keys(0x12,0x73);await Wait(()=>!window.IsVisible,"caption close returns from "+window.GetType().Name);}
        async Task Choose(ComboBox combo,int index){await DesktopInput.Click(combo);await DesktopInput.Keys(0x24);for(int i=0;i<index;i++)await DesktopInput.Keys(0x28);await DesktopInput.Keys(0x0D);Assert(combo.SelectedIndex==index,"keyboard selected "+combo.Name+"="+index);await Wait(()=>!combo.IsDropDownOpen,"dropdown dismissed: "+combo.Name);}
        async Task Category(SettingsWindow window,int index)
        {
            var list=(ListBox)window.FindName("settingsCategories");
            list.UpdateLayout();await Wait(()=>list.ItemContainerGenerator.ContainerFromIndex(index) is FrameworkElement,"settings category container ready "+index);
            await DesktopInput.Click((FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(index));
            Assert(list.SelectedIndex==index,"settings category "+index);
        }
        void Surface(ContextMenu menu,string label)
        {
            if(!menu.IsOpen||!menu.IsVisible||PresentationSource.FromVisual(menu)==null)throw new Exception("No live popup: "+label);
            var border=menu.Template.FindName("contextSurface",menu) as Border;
            if(border?.Background is not SolidColorBrush actual||FindResource("SurfaceBrush") is not SolidColorBrush expected||actual.Color!=expected.Color)throw new Exception("Live popup still uses unowned/default surface: "+label);
            foreach(var separator in menu.Items.OfType<Separator>()){
                separator.ApplyTemplate();
                if(!Visuals<Border>(separator).Any(b=>b.Background is SolidColorBrush brush&&brush.Color==((SolidColorBrush)FindResource("BorderBrush")).Color))throw new Exception("Unthemed actual separator: "+label);
            }
            Pass("visible popup uses current surface/separator templates: "+label);
        }
        using var pointerOrigins=new PointerOriginTrace();
        try{
            DesktopInput.RequireDesktop();Activate();await Task.Delay(400);await DesktopInput.Activate(this);using var keyboardLayout=DesktopInput.EnglishKeyboard();
            if(Environment.GetCommandLineArgs().Contains("--focus-ui-test")){await CheckFocusInteractions(Assert);SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("focused automatic-input walkthrough complete");Application.Current.Shutdown();return;}
            if(Environment.GetCommandLineArgs().Contains("--session-exit-ui-test")){await CheckSessionExitInteractions(Assert);SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("focused session exit walkthrough complete");Application.Current.Shutdown();return;}
            await Menu(1,newLocalMenu);await Wait(()=>tabs.Items.Count==1&&Current!.Pane.Running,"first real local shell running");
            await DesktopInput.Keys(0x11,0x54);await Wait(()=>tabs.Items.Count==2&&Current!.Pane.Running,"Ctrl+T opens independent shell");
            if(Environment.GetCommandLineArgs().Contains("--tab-close-ui-test")){await CheckTabCloseInteractions(Assert);SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("tab close walkthrough complete");Application.Current.Shutdown();return;}
            if(Environment.GetCommandLineArgs().Contains("--diagnostics-ui-test")){foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){SettingsStore.Save(SettingsStore.Current with{Theme=theme,Language=language});await CheckDiagnosticInteractions(Assert);}SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("diagnostic walkthrough complete");Application.Current.Shutdown();return;}
            if(Environment.GetCommandLineArgs().Contains("--management-ui-test")){foreach(var theme in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){SettingsStore.Save(SettingsStore.Current with{Theme=theme,Language=language});await CheckManagementInteractions(Assert,$"{theme}/{language}");}SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("management walkthrough complete");Application.Current.Shutdown();return;}
            if(Environment.GetCommandLineArgs().Contains("--interop-ui-test")||Environment.GetCommandLineArgs().Contains("--popup-ui-test")){await CheckInteropInteractions(Assert);SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("interop walkthrough complete");Application.Current.Shutdown();return;}
            if(Environment.GetCommandLineArgs().Contains("--workspace-interop-ui-test")){await CheckWorkspaceInteractions();await CheckInteropInteractions(Assert);SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("workspace interop walkthrough complete");Application.Current.Shutdown();return;}
            if(Environment.GetCommandLineArgs().Contains("--tmux-ui-test")){await TmuxDesktopCheck.Run(this,Assert);await TmuxDesktopCheck.Run(this,Assert,label:"filter",transferFilter:true);File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"tmux-result.txt"),File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"tmux-local-result.txt"))+File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"tmux-filter-result.txt"))+"\nPASS local and production-filter tmux matrix complete\n");SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("focused tmux walkthrough complete");Application.Current.Shutdown();return;}
            if(Environment.GetCommandLineArgs().Contains("--mouse-ui-test")){await CheckMouseInteractions(Assert);SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("focused mouse walkthrough complete");Application.Current.Shutdown();return;}
            if(Environment.GetCommandLineArgs().Contains("--native-extension-ui-test")){await CheckNativeExtensionInteractions();SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("focused native extension walkthrough complete");Application.Current.Shutdown();return;}
            if(Environment.GetCommandLineArgs().Contains("--local-terminal-ui-test")){await CheckLocalTerminalSettings(Assert);await CheckSessionExitInteractions(Assert);SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Pass("local terminal settings and exit walkthrough complete");Application.Current.Shutdown();return;}
            await CheckFocusInteractions(Assert);
            await CheckLocalTerminalSettings(Assert);
            await CheckSessionExitInteractions(Assert);
            await CheckTabCloseInteractions(Assert);
            await CheckWorkspaceInteractions();
            await CheckInteropInteractions(Assert);
            await CygwinDesktopCheck.Run(this,Assert);
            for(int theme=2;theme>=1;theme--)for(int language=1;language<=2;language++){
                var settings=(SettingsWindow)await Dialog(0,settingsButton,typeof(SettingsWindow));
                for(int category=0;category<((ListBox)settings.FindName("settingsCategories")).Items.Count;category++)await Category(settings,category);
                await Category(settings,0);await Choose((ComboBox)settings.FindName("interfaceLanguage"),language);
                Assert((int)SettingsStore.Current.Language==language,"language applies immediately before save");
                await Category(settings,1);await Choose((ComboBox)settings.FindName("appTheme"),theme);
                await DesktopInput.Click((FrameworkElement)settings.FindName("saveSettings"));
                if(settings.IsVisible)File.AppendAllText(report,"SETTINGS STATE "+string.Join(" | ",Visuals<TextBlock>(settings).Where(t=>t.IsVisible).Select(t=>t.Text))+"\n");
                await Wait(()=>!settings.IsVisible,"settings save closes window");
                Assert((int)SettingsStore.LoadFrom(SettingsStore.FilePath).Theme==theme,"theme persisted through real Save");
                string state=$"theme={theme}, language={language}";
                await CheckManagementInteractions(Assert,state);
                foreach(var tab in tabs.Items.Cast<TabItem>().ToArray()){
                    var header=(FrameworkElement)tab.Header;await DesktopInput.Click(header);Assert(tabs.SelectedItem==tab,"actual tab selection: "+state);
                    await DesktopInput.Click(header,true);await Wait(()=>header.ContextMenu!.IsOpen,"actual context command opens tab popup: "+state);
                    var menu=header.ContextMenu!;Surface(menu,state);
                    menu.Closed+=(_,_)=>File.AppendAllText(report,$"POPUP CLOSED focus={System.Windows.Input.Keyboard.FocusedElement?.GetType().Name}\n");
                    File.AppendAllText(report,$"FOCUS popup={menu.IsKeyboardFocusWithin}, focused={System.Windows.Input.Keyboard.FocusedElement?.GetType().Name}, captured={System.Windows.Input.Mouse.Captured?.GetType().Name}\n");
                    await DesktopInput.Keys(0x28);Assert(menu.IsOpen,"menu remains usable after keyboard highlight: "+state);
                    await DesktopInput.Keys(0x1B);await Wait(()=>!menu.IsOpen,"Esc dismisses popup: "+state);
                    Assert(tabs.SelectedItem==tab&&Current!.Pane.Running,"selected shell survives popup: "+state);
                }
                // Right-click an unselected header too; the menu action must target that header.
                var last=(TabItem)tabs.Items[1];await DesktopInput.Click((FrameworkElement)last.Header,true);
                var lastMenu=((FrameworkElement)last.Header).ContextMenu!;await Wait(()=>lastMenu.IsOpen,"last tab context opened");
                Assert(!lastMenu.Items.OfType<MenuItem>().Last().IsEnabled,"close-right disabled on last tab");
                await DesktopInput.Click(lastMenu.Items.OfType<MenuItem>().First());
                await Wait(()=>Application.Current.Windows.OfType<RenameTabWindow>().Any(w=>w.IsVisible),"rename opens through real context action");
                var rename=Application.Current.Windows.OfType<RenameTabWindow>().Single(w=>w.IsVisible);
                await DesktopInput.Text("walkthrough-"+theme+"-"+language);await DesktopInput.Keys(0x0D);
                await Wait(()=>!rename.IsVisible,"Enter confirms rename");Assert(sessions[last].Title=="walkthrough-"+theme+"-"+language,"rename changes intended tab");
                foreach(var entry in new (int,MenuItem,Type)[]{(0,keysMenu,typeof(SshKeyWindow)),(0,credentialsMenu,typeof(CredentialWindow)),(0,jumpsMenu,typeof(JumpManagerWindow)),(0,codexSettingsMenu,typeof(CodexConnectionWindow)),(0,codexExecutionMenu,typeof(CodexExecutionWindow)),(1,newSshMenu,typeof(ProfileDialog))}){
                    var window=await Dialog(entry.Item1,entry.Item2,entry.Item3);await Dismiss(window);
                }
                await Menu(4,aboutMenu);await Wait(()=>Application.Current.Windows.OfType<Window>().Any(w=>w!=this&&w.IsVisible),"About opened");await Dismiss(Application.Current.Windows.OfType<Window>().Single(w=>w!=this&&w.IsVisible));
                await CheckDiagnosticInteractions(Assert);
                var pane=Current!.Pane;await DesktopInput.Click(pane);
                string marker="UI_WALK_"+theme+"_"+language;
                await DesktopInput.Text("echo "+marker);await DesktopInput.Keys(0x0D);
                string screen="";for(int i=0;i<40;i++){screen=await pane.ReadScreen();if(screen.Split('\n').Any(line=>line.Trim()==marker))break;await Task.Delay(100);}
                if(!screen.Split('\n').Any(line=>line.Trim()==marker))File.AppendAllText(report,"SYNTHETIC SHELL FAILURE "+pane.DiagnosticState+"\n"+screen+"\n");
                Assert(screen.Split('\n').Any(line=>line.Trim()==marker),"actual native shell executes keyboard input after menu/focus changes: "+state);
                await Menu(2,findMenu);Assert(pane.SearchVisible,"Edit menu opens real terminal search");await DesktopInput.Text(marker);await DesktopInput.Keys(0x1B);Assert(!pane.SearchVisible,"Esc closes search and returns to terminal");
                var before=sidebar.Visibility;await Menu(3,toggleSidebarMenu);Assert(sidebar.Visibility!=before,"View menu toggles sidebar");await Menu(3,toggleSidebarMenu);
                bool toolbar=SettingsStore.Current.ShowToolbar;await Menu(3,toggleToolbarMenu);Assert(SettingsStore.Current.ShowToolbar!=toolbar,"View menu persists toolbar toggle");
                double oldWidth=ActualWidth,oldHeight=ActualHeight;await DesktopInput.Resize(this,MinWidth,oldHeight);
                var commands=new[]{quickLocalButton,quickSshButton,quickReconnectButton,sftpButton,codexButton,codexExecutionButton,quickForwardButton};
                var toolbarBounds=new Rect(0,0,commandToolbar.ActualWidth,commandToolbar.ActualHeight);double right=0;
                foreach(var button in commands){var bounds=new Rect(button.TranslatePoint(new Point(),commandToolbar),button.RenderSize);Assert(button.IsVisible&&toolbarBounds.Contains(bounds)&&bounds.Left>=right,"minimum-width toolbar command fits without overlap: "+button.Name+" "+state);right=bounds.Right;}
                Assert(!quickReconnectButton.IsEnabled&&!sftpButton.IsEnabled&&!quickForwardButton.IsEnabled,"SSH-only toolbar actions disabled without SSH target");
                if(theme==2&&language==1){
                    await DesktopInput.Click(quickLocalButton);await Wait(()=>tabs.Items.Count==3&&Current!.Pane.Running,"toolbar opens real local shell");
                    await DesktopInput.Click(quickSshButton);await Wait(()=>Application.Current.Windows.OfType<ProfileDialog>().Any(w=>w.IsVisible),"toolbar opens new SSH editor");await Dismiss(Application.Current.Windows.OfType<ProfileDialog>().Single(w=>w.IsVisible));
                    await DesktopInput.Click(codexButton);await Wait(()=>Application.Current.Windows.OfType<CodexConnectionWindow>().Any(w=>w.IsVisible),"toolbar opens Codex integration");await Dismiss(Application.Current.Windows.OfType<CodexConnectionWindow>().Single(w=>w.IsVisible));
                    await DesktopInput.Click(codexExecutionButton);await Wait(()=>OwnedWindows.OfType<CodexExecutionWindow>().Any(w=>w.IsVisible),"toolbar opens execution authorization");await Dismiss(OwnedWindows.OfType<CodexExecutionWindow>().Single(w=>w.IsVisible));
                    await ConfirmClose(MessageBoxResult.Yes,2);
                }
                await DesktopInput.Resize(this,oldWidth,oldHeight);await Menu(3,toggleToolbarMenu);Assert(!commandToolbar.IsVisible,"toolbar hides after view toggle");
            }
            var cancelSettings=(SettingsWindow)await Dialog(0,settingsButton,typeof(SettingsWindow));await Category(cancelSettings,1);
            var savedTheme=SettingsStore.Current.Theme;await Choose((ComboBox)cancelSettings.FindName("appTheme"),savedTheme==AppTheme.Dark?1:2);
            await DesktopInput.Click((FrameworkElement)cancelSettings.FindName("cancelSettings"));Assert(SettingsStore.Current.Theme==savedTheme,"Cancel discards unsaved theme draft");
            async Task ConfirmClose(MessageBoxResult answer,int expected)
            {
                await Menu(1,closeMenu);
                await Wait(()=>Application.Current.Windows.OfType<ThemedMessageWindow>().Any(w=>w.IsVisible),"actual close confirmation visible");
                var confirmation=Application.Current.Windows.OfType<ThemedMessageWindow>().Single(w=>w.IsVisible);
                var button=Visuals<Button>(confirmation).Single(b=>Equals(b.Tag,answer));
                await DesktopInput.Click(button);await Wait(()=>!confirmation.IsVisible,"close confirmation answered "+answer);
                Assert(tabs.Items.Count==expected,"close confirmation preserves correct tab count "+expected);
            }
            await ConfirmClose(MessageBoxResult.No,2);
            await ConfirmClose(MessageBoxResult.Yes,1);
            await ConfirmClose(MessageBoxResult.Yes,0);
            File.AppendAllText(report,"NOT RUN in this suite: unrelated native file pickers (trzsz pickers run in isolated SSH suite), user clipboard, IME, DPI/GPU matrix, live SSH/SFTP/Codex workflows (separate isolated integration suite); most controls use UI Automation; group drag/drop uses actual SendInput pointer movement. UI Automation mode is recorded explicitly.\n");
            Closed+=(_,_)=>File.AppendAllText(report,"PASS interactive walkthrough complete; actual Configuration/Exit MyTerm closed the window; no screenshots used\n");
            await Menu(0,exitMenu);
        }catch(Exception e){File.AppendAllText(report,"FAIL "+e+"\n");SettingsStore.Save(SettingsStore.Current with{ConfirmClose=false});Application.Current.Shutdown(1);}
    }
}

