using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MyTerm.Windows;

internal static class ThemeDesktopChecks
{
    public static async Task Run(Window owner,Action<bool,string> check)
    {
        var original=SettingsStore.Current;
        var window=new Window{Owner=owner,Title="Theme control regression",Width=560,Height=350};
        var root=new StackPanel{Margin=new Thickness(24)};window.Content=root;
        var menu=new Menu();var top=new MenuItem{Header="Synthetic menu"};top.Items.Add(new MenuItem{Header="Enabled command"});top.Items.Add(new MenuItem{Header="Disabled command",IsEnabled=false});top.Items.Add(new MenuItem{Header="Checked command",IsCheckable=true,IsChecked=true});menu.Items.Add(top);root.Children.Add(menu);
        var choice=new ComboBox{ItemsSource=new[]{"First choice","Second choice"},SelectedIndex=0,Margin=new Thickness(0,14,0,0)};root.Children.Add(choice);
        var editable=new ComboBox{IsEditable=true,ItemsSource=new[]{"Editable choice"},Text="Editable choice",Margin=new Thickness(0,14,0,0)};root.Children.Add(editable);
        root.Children.Add(new TextBox{Text="Readable input",Margin=new Thickness(0,14,0,0)});
        Color ColorOf(Brush brush)=>((SolidColorBrush)brush).Color;
        void Capture(FrameworkElement element,string name){element.UpdateLayout();var bitmap=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(element.ActualWidth)),Math.Max(1,(int)Math.Ceiling(element.ActualHeight)),96,96,PixelFormats.Pbgra32);bitmap.Render(element);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.Combine(AppContext.BaseDirectory,name+"-smoke.png"));png.Save(file);}
        try{
            window.Show();await Task.Delay(100);
            foreach(var mode in new[]{AppTheme.Dark,AppTheme.Light,AppTheme.System}){
                SettingsStore.Save(original with{Theme=mode});await Task.Delay(80);window.UpdateLayout();
                var surface=(Brush)window.FindResource("SurfaceBrush");var text=(Brush)window.FindResource("TextBrush");
                check(UiTheme.Dark==UiTheme.IsDark(mode),"theme mode follows explicit choice or Windows application color: "+mode);
                check(ColorOf(choice.Foreground)==ColorOf(text)&&ColorOf(editable.Foreground)==ColorOf(text),"both combo modes use themed foreground: "+mode);
                choice.IsDropDownOpen=true;await Task.Delay(60);var popup=(Popup)choice.Template.FindName("PART_Popup",choice);var border=(Border)popup.Child;
                check(ColorOf(border.Background)==ColorOf(surface),"combo dropdown uses themed popup surface: "+mode);Capture(border,"theme-dropdown-"+mode);choice.IsDropDownOpen=false;
                top.IsSubmenuOpen=true;await Task.Delay(60);var menuPopup=(Popup)top.Template.FindName("PART_Popup",top);var menuBorder=(Border)menuPopup.Child;
                check(ColorOf(menuBorder.Background)==ColorOf(surface),"menu popup uses themed surface: "+mode);Capture(menuBorder,"theme-menu-"+mode);top.IsSubmenuOpen=false;
                Capture(window,"theme-controls-"+mode);
            }
        }finally{window.Close();SettingsStore.Save(original);}
    }
}
