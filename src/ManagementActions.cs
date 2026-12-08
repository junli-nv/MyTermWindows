using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;

internal static class ManagementActions
{
    public static void AddDone(Window window,Panel parent){var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};var done=new Button{Content="完成",IsDefault=true,IsCancel=true,MinWidth=90};done.Click+=(_,_)=>window.Close();row.Children.Add(done);parent.Children.Add(row);}
    public static Window Text(Window owner,string title,string text,int width=760,int height=480){var window=new Window{Owner=owner,Title=title,Width=width,Height=height,MinWidth=500,MinHeight=300,WindowStartupLocation=WindowStartupLocation.CenterOwner};var root=new DockPanel{Margin=new Thickness(18)};window.Content=root;var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);AddDone(window,footer);root.Children.Add(new TextBox{Text=text,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});return window;}
}
