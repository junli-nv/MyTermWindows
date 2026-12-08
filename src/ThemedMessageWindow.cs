using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace MyTerm.Windows;

internal sealed class ThemedMessageWindow : Window
{
    public MessageBoxResult Result{get;private set;}
    public ThemedMessageWindow(string text,string caption,MessageBoxButton buttons,MessageBoxImage image)
    {
        Title=L10n.T(caption);Width=560;MinWidth=420;MaxWidth=Math.Max(420,SystemParameters.WorkArea.Width-60);MaxHeight=Math.Max(240,SystemParameters.WorkArea.Height-60);SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Result=buttons switch{MessageBoxButton.YesNo=>MessageBoxResult.No,MessageBoxButton.OK=>MessageBoxResult.OK,_=>MessageBoxResult.Cancel};
        var root=new DockPanel{Margin=new Thickness(24)};Content=root;var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,22,0,0)};DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
        var body=new Grid();body.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});body.ColumnDefinitions.Add(new ColumnDefinition());
        if(image!=MessageBoxImage.None){var glyph=new TextBlock{Text=image==MessageBoxImage.Error?"!":image==MessageBoxImage.Warning?"!":image==MessageBoxImage.Question?"?":"i",FontSize=26,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,18,0)};glyph.SetResourceReference(TextBlock.ForegroundProperty,image is MessageBoxImage.Error or MessageBoxImage.Warning?"WarningBrush":"AccentBrush");body.Children.Add(glyph);}
        var message=new TextBlock{Text=L10n.T(text),TextWrapping=TextWrapping.Wrap,IsHitTestVisible=true};Grid.SetColumn(message,1);body.Children.Add(message);root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Max(160,SystemParameters.WorkArea.Height-200)});
        var choices=buttons switch{MessageBoxButton.OK=>new[]{MessageBoxResult.OK},MessageBoxButton.OKCancel=>new[]{MessageBoxResult.OK,MessageBoxResult.Cancel},MessageBoxButton.YesNo=>new[]{MessageBoxResult.Yes,MessageBoxResult.No},_=>new[]{MessageBoxResult.Yes,MessageBoxResult.No,MessageBoxResult.Cancel}};
        foreach(var choice in choices){var button=new Button{Name="result"+choice,Tag=choice,MinWidth=86,Margin=new Thickness(8,0,0,0),Content=choice switch{MessageBoxResult.OK=>"确定",MessageBoxResult.Cancel=>"取消",MessageBoxResult.Yes=>"是",_=>"否"},IsDefault=choice==Result,IsCancel=choice==Result};button.Click+=(_,_)=>{Result=choice;Close();};actions.Children.Add(button);}
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
    public static MessageBoxResult ShowMessage(Window? owner,string text,string caption,MessageBoxButton buttons,MessageBoxImage image){var window=new ThemedMessageWindow(text,caption,buttons,image);if(owner!=null&&owner.IsLoaded)window.Owner=owner;else window.WindowStartupLocation=WindowStartupLocation.CenterScreen;window.ShowDialog();return window.Result;}
}
