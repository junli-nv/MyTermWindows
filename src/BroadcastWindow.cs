using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;

internal sealed class BroadcastWindow : Window
{
    private readonly List<(Guid Id,CheckBox Box)> choices=[];
    public Guid[] Selected=>choices.Where(c=>c.Box.IsChecked==true).Select(c=>c.Id).ToArray();
    public BroadcastWindow((Guid Id,string Title,string Endpoint)[] sessions,IReadOnlySet<Guid> selected)
    {
        Title=L10n.T("广播输入");Width=620;Height=450;MinWidth=480;MinHeight=330;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(22)};Content=root;
        var explanation=new TextBlock{Text="仅向明确勾选的会话广播键盘和粘贴。命令会在所有目标上执行，请核对范围。Codex 会话不参与。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,16)};DockPanel.SetDock(explanation,Dock.Top);root.Children.Add(explanation);
        var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,16,0,0)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        var cancel=new Button{Content="取消",IsCancel=true,Margin=new Thickness(0,0,8,0)};var apply=new Button{Name="applyBroadcast",Content="应用广播范围",IsDefault=true};footer.Children.Add(cancel);footer.Children.Add(apply);apply.Click+=(_,_)=>{if(Selected.Length==1){AppDialog.Show(this,"请至少选择两个会话，或取消所有选择以停止广播。","广播输入");return;}DialogResult=true;};
        var list=new StackPanel();root.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        for(int i=0;i<sessions.Length;i++){var session=sessions[i];var check=new CheckBox{Name="broadcastTarget"+i,IsChecked=selected.Contains(session.Id),Margin=new Thickness(0,6,0,6),Content=session.Title+" · "+session.Endpoint};L10n.Exclude(check);list.Children.Add(check);choices.Add((session.Id,check));}
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
}
