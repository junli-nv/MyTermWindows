using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
namespace MyTerm.Windows;

internal sealed class AboutWindow : Window
{
    public const string Author="Junli Zhang";
    public const string ProjectUrl="https://github.com/junli-nv/MyTermWindows";
    public AboutWindow(){Title=L10n.T("关于 MyTerm");Width=500;SizeToContent=SizeToContent.Height;ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;var body=new StackPanel{Margin=new Thickness(28)};Content=body;body.Children.Add(new Image{Source=new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/MyTerm.Windows;component/Assets/MyTerm.png")),Width=76,Height=76,Margin=new Thickness(0,0,0,16)});body.Children.Add(new TextBlock{Text="MyTerm Windows",FontSize=25,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center});body.Children.Add(new TextBlock{Text=typeof(AboutWindow).Assembly.GetName().Version!.ToString(3),HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,16)});AddCredits(body);ManagementActions.AddDone(this,body);SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);}
    public static void AddCredits(Panel parent){var author=new TextBlock{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,8)};L10n.SetUserText(author,"作者：{0}",Author);parent.Children.Add(author);var text=new TextBlock{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,4,0,8)};var link=new Hyperlink(new Run(ProjectUrl)){NavigateUri=new Uri(ProjectUrl)};link.SetResourceReference(Hyperlink.ForegroundProperty,"AccentBrush");link.RequestNavigate+=(_,e)=>{Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri){UseShellExecute=true});e.Handled=true;};text.Inlines.Add(link);parent.Children.Add(text);}
}
