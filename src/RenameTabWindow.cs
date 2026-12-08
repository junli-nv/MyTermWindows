using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;

internal sealed class RenameTabWindow : Window
{
    private readonly TextBox title;
    public string TabTitle=>title.Text.Trim();
    public RenameTabWindow(string currentTitle,string caption="重命名标签页",string fieldLabel="标签页名称")
    {
        Title=caption;Width=380;SizeToContent=SizeToContent.Height;
        ResizeMode=ResizeMode.NoResize;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        ShowInTaskbar=false;
        var content=new StackPanel{Margin=new Thickness(20)};
        content.Children.Add(new TextBlock{Text=fieldLabel,Margin=new Thickness(0,0,0,8)});
        title=new TextBox{Text=currentTitle,MaxLength=100,Name="tabTitle"};content.Children.Add(title);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};
        var cancel=new Button{Content="取消",IsCancel=true,MinWidth=72,Margin=new Thickness(0,0,8,0)};
        var save=new Button{Content="保存",IsDefault=true,MinWidth=72,IsEnabled=!string.IsNullOrWhiteSpace(currentTitle)};
        title.TextChanged+=(_,_)=>save.IsEnabled=!string.IsNullOrWhiteSpace(title.Text)&&!title.Text.Any(char.IsControl);
        save.Click+=(_,_)=>DialogResult=true;
        buttons.Children.Add(cancel);buttons.Children.Add(save);content.Children.Add(buttons);Content=content;
        Loaded+=(_,_)=>{title.Focus();title.SelectAll();};
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
}
