using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace MyTerm.Windows;

internal sealed class HighlightEditor : StackPanel
{
    private readonly CheckBox enabled=new(){Content="启用输出关键词着色"},local=new(){Content="同时应用于本地终端"},alternate=new(){Content="同时应用于 tmux / vim 等全屏程序"},preserve=new(){Content="保留服务器已有的文字颜色"};
    private readonly ObservableCollection<HighlightRule> rules=[];
    private readonly DataGrid grid=new(){AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,MinHeight=230,HeadersVisibility=DataGridHeadersVisibility.Column,RowHeaderWidth=0,Margin=new Thickness(0,14,0,12)};
    public HighlightEditor()
    {
        enabled.Name="enableHighlighting";local.Name="highlightLocal";alternate.Name="highlightAlternate";preserve.Name="highlightPreserveAnsi";grid.Name="highlightRules";
        foreach(var item in new[]{enabled,local,alternate,preserve})Children.Add(item);
        Children.Add(new TextBlock{Text="用逗号分隔关键词；按列表顺序优先匹配。仅匹配文字，不使用正则表达式。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)});
        grid.Columns.Add(new DataGridCheckBoxColumn{Header="启用",Binding=new Binding(nameof(HighlightRule.Enabled))});grid.Columns.Add(new DataGridTextColumn{Header="关键词",Binding=new Binding(nameof(HighlightRule.Keywords)),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});grid.Columns.Add(new DataGridTextColumn{Header="颜色",Binding=new Binding(nameof(HighlightRule.Color)),Width=90});grid.Columns.Add(new DataGridCheckBoxColumn{Header="完整词",Binding=new Binding(nameof(HighlightRule.WholeWords))});grid.Columns.Add(new DataGridCheckBoxColumn{Header="区分大小写",Binding=new Binding(nameof(HighlightRule.CaseSensitive))});grid.ItemsSource=rules;Children.Add(grid);
        var actions=new WrapPanel();Children.Add(actions);
        void Add(string title,Action action){var button=new Button{Content=title,Margin=new Thickness(0,0,8,6)};button.Click+=(_,_)=>action();actions.Children.Add(button);}
        Add("添加规则",()=>{if(rules.Count<32)rules.Add(new());});Add("上移",()=>{if(grid.SelectedItem is HighlightRule rule&&rules.IndexOf(rule)>0)rules.Move(rules.IndexOf(rule),rules.IndexOf(rule)-1);});Add("删除规则",()=>{if(grid.SelectedItem is HighlightRule rule)rules.Remove(rule);});Add("恢复默认着色规则",()=>Load(new()));
        Children.Add(new TextBlock{Text="仅改变显示颜色，复制、历史导出和文件传输保留原文。保存后应用到已打开的终端。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
    }
    public void Load(HighlightPreferences value){enabled.IsChecked=value.Enabled;local.IsChecked=value.IncludeLocal;alternate.IsChecked=value.IncludeAlternate;preserve.IsChecked=value.PreserveAnsi;rules.Clear();foreach(var rule in value.Rules)rules.Add(rule with{});}
    public HighlightPreferences Read(){grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit(DataGridEditingUnit.Row,true);var result=new HighlightPreferences{Enabled=enabled.IsChecked==true,IncludeLocal=local.IsChecked==true,IncludeAlternate=alternate.IsChecked==true,PreserveAnsi=preserve.IsChecked==true,Rules=rules.Select(rule=>rule with{}).ToList()};result.Validate();return result;}
}
