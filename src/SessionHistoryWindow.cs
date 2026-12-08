using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace MyTerm.Windows;
internal sealed class SessionHistoryWindow : Window
{
    private readonly TextBox text=new(){Name="sessionHistoryText",IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.NoWrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
    internal SessionHistoryWindow(string title,Func<Task<string>> read,IReadOnlySet<string> logIds){
        Title=L10n.T("会话历史")+" · "+title;Width=900;Height=650;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(18)};Content=root;
        var note=new TextBlock{Text="显示此窗格当前保留的回看内容，受缓冲区和读取长度限制。历史记录关闭时不会补写日志；已保存日志仅显示此会话的文件。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(note,Dock.Top);root.Children.Add(note);
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);var buttons=new WrapPanel();footer.Children.Add(buttons);
        var refresh=new Button{Content="刷新",Margin=new Thickness(0,8,8,0)};var export=new Button{Content="导出…",Margin=new Thickness(0,8,8,0)};var logs=new Button{Name="sessionSavedLogs",Content="此会话的已保存日志…",Margin=new Thickness(0,8,8,0)};
        buttons.Children.Add(refresh);buttons.Children.Add(export);buttons.Children.Add(logs);ManagementActions.AddDone(this,footer);root.Children.Add(text);L10n.Exclude(text);
        async Task Refresh(){refresh.IsEnabled=false;try{text.Text=await read();}catch(Exception e){AppDialog.Show(this,e.Message,"会话历史");}finally{refresh.IsEnabled=true;}}
        refresh.Click+=async(_,_)=>await Refresh();Loaded+=async(_,_)=>await Refresh();
        export.Click+=(_,_)=>{var picker=new SaveFileDialog{Title=L10n.T("导出会话日志"),FileName="session-history.txt",Filter="Text (*.txt)|*.txt"};if(picker.ShowDialog(this)==true)try{File.WriteAllText(picker.FileName,text.Text,new System.Text.UTF8Encoding(false));}catch(Exception e){AppDialog.Show(this,e.Message,"会话历史");}};
        logs.Click+=(_,_)=>new HistoryWindow(logIds){Owner=this}.ShowDialog();SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
}
