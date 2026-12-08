using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;

internal enum TransferConflict { Cancel,Overwrite,Skip,OverwriteAll,SkipAll }
internal sealed class TransferConflictWindow : Window
{
    public TransferConflict Choice{get;private set;}
    public TransferConflictWindow(string path)
    {
        Title=L10n.T("同名文件");Width=620;SizeToContent=SizeToContent.Height;MinWidth=520;WindowStartupLocation=WindowStartupLocation.CenterOwner;ResizeMode=ResizeMode.NoResize;
        var root=new StackPanel{Margin=new Thickness(22)};Content=root;root.Children.Add(new TextBlock{Text="目标文件已存在。覆盖会在传输完成后替换目标；匹配的临时文件会继续传输。",TextWrapping=TextWrapping.Wrap});root.Children.Add(new TextBox{Text=path,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,16)});
        var buttons=new WrapPanel();root.Children.Add(buttons);foreach(var entry in new[]{("覆盖",TransferConflict.Overwrite),("跳过",TransferConflict.Skip),("全部覆盖",TransferConflict.OverwriteAll),("全部跳过",TransferConflict.SkipAll),("取消",TransferConflict.Cancel)}){var button=new Button{Content=entry.Item1,Margin=new Thickness(0,0,8,8),IsCancel=entry.Item2==TransferConflict.Cancel};button.Click+=(_,_)=>{Choice=entry.Item2;DialogResult=Choice!=TransferConflict.Cancel;};buttons.Children.Add(button);}SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
}
