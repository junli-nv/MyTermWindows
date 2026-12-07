using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    // Component check only. DesktopInput drives separate interactive acceptance.
    private async Task CheckTabTheme()
    {
        var original=SettingsStore.Current;var previous=tabs.SelectedItem;var lines=new List<string>();
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"tab-theme-result.txt"),"RUNNING component template checks\n");
        void Record(string value){lines.Add(value);File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"tab-theme-result.txt"),lines);}
        void Validate(ContextMenu menu,string label)
        {
            menu.UpdateLayout();
            if(!menu.IsOpen||!menu.IsVisible||PresentationSource.FromVisual(menu)==null)throw new Exception("Popup is not attached to a live window: "+label);
            if(menu.Template.FindName("contextSurface",menu) is not Border border||border.Background is not SolidColorBrush actual||actual.Color!=((SolidColorBrush)FindResource("SurfaceBrush")).Color)throw new Exception("Popup uses a default or stale surface: "+label);
            Record("PASS component live popup template: "+label);
        }
        try{
            foreach(var mode in new[]{AppTheme.Dark,AppTheme.Light})foreach(var language in new[]{InterfaceLanguage.Chinese,InterfaceLanguage.English}){
                SettingsStore.Save(original with{Theme=mode,Language=language});tabs.SelectedIndex=tabs.Items.Count-1;
                var tab=(TabItem)tabs.SelectedItem;var header=(FrameworkElement)tab.Header;var menu=header.ContextMenu!;
                await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);tab.Focus();await Task.Delay(70);
                string label=mode+"-"+language;
                try{
                    menu.PlacementTarget=header;menu.IsOpen=true;await Task.Delay(80);Validate(menu,"tab "+label);
                    if(!menu.Items.OfType<MenuItem>().Any(item=>!item.IsEnabled)||!menu.Items.OfType<Separator>().Any())throw new Exception("Tab fixture lacks disabled items/separators");
                    if(((SolidColorBrush)tab.Foreground).Color!=((SolidColorBrush)FindResource("TextBrush")).Color)throw new Exception("Selected tab foreground differs from current theme");
                    foreach(var live in new[]{AppTheme.Light,AppTheme.Dark}){SettingsStore.Save(original with{Theme=live,Language=language});await Task.Delay(40);Validate(menu,"live "+live);}
                }finally{menu.IsOpen=false;SettingsStore.Save(original with{Theme=mode,Language=language});}
                try{servers.ContextMenu.PlacementTarget=servers;servers.ContextMenu.IsOpen=true;await Task.Delay(50);Validate(servers.ContextMenu,"server "+label);}finally{servers.ContextMenu.IsOpen=false;}
                var pane=sessions[tab].Pane;
                try{pane.ShowContextForCheck();await Task.Delay(50);Validate(pane.ContextMenuForCheck!,"native terminal "+label);}finally{pane.CloseContextForCheck();}
            }
            Record("SCOPE template components only; not a substitute for --smoke-test --interactive-ui; no screenshots used");
        }finally{SettingsStore.Save(original);await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);tabs.SelectedItem=previous;Current?.Pane.FocusTerminal();}
    }
}
