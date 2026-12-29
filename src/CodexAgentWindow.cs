using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace MyTerm.Windows;

internal sealed class CodexAgentWindow : Window
{
    private readonly ListBox profiles=new(){Name="agentProfiles",MinWidth=170};
    private readonly TextBox name=new(){Name="agentName"},note=new(){Name="agentNote",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=180,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    private readonly CheckBox readOnly=new(){Name="agentReadOnly",Content="只读分析"},failure=new(){Content="命令失败后先询问"},timeout=new(){Content="执行超时后先询问"};
    private readonly ComboBox reporting=new(){ItemsSource=new[]{"完整说明命令","简明说明目标","仅汇报进展与结果"}};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};private List<CodexAgent> drafts;private CodexAgent? current;private bool loading;
    public CodexAgentWindow()
    {
        Title=L10n.T("Agent 模板");Width=820;Height=660;MinWidth=700;MinHeight=560;WindowStartupLocation=WindowStartupLocation.CenterOwner;drafts=SettingsStore.Current.CodexAgents.Profiles.ToList();L10n.Exclude(name);L10n.Exclude(note);
        var root=new DockPanel{Margin=new Thickness(20)};Content=root;var footer=new StackPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);footer.Children.Add(status);var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};footer.Children.Add(buttons);
        Button Add(Panel panel,string text,string id,Action action){var button=new Button{Content=text,Name=id,Margin=new Thickness(4),MinHeight=32};button.Click+=(_,_)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};panel.Children.Add(button);return button;}
        Add(buttons,"导入 Markdown…","agentImport",()=>{var picker=new OpenFileDialog{Filter="Markdown|*.md|Text|*.txt"};if(picker.ShowDialog(this)!=true)return;var file=new FileInfo(picker.FileName);if(file.Length>32768)throw new IOException("模板文件过大。");string text=File.ReadAllText(file.FullName,Encoding.UTF8);if(text.Length>8192)throw new IOException("模板文件过大。");note.Text=text;});
        Add(buttons,"导出 Markdown…","agentExport",()=>{Capture();var picker=new SaveFileDialog{Filter="Markdown|*.md",FileName="agent.md"};if(picker.ShowDialog(this)==true)File.WriteAllText(picker.FileName,note.Text,new UTF8Encoding(false));});
        Add(buttons,"保存配置","agentSave",()=>{Capture();var settings=SettingsStore.Current;SettingsStore.Save(settings with{CodexAgents=Draft(drafts.ToArray())});DialogResult=true;});Add(buttons,"取消","agentCancel",Close).IsCancel=true;
        var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=new GridLength(185)});grid.ColumnDefinitions.Add(new());root.Children.Add(grid);var rail=new DockPanel{Margin=new Thickness(0,0,16,0)};grid.Children.Add(rail);var tools=new WrapPanel();DockPanel.SetDock(tools,Dock.Bottom);rail.Children.Add(tools);
        Add(tools,"新建","agentNew",()=>{Capture();if(drafts.Count>=16)throw new IOException("最多保留 16 个模板。");var created=new CodexAgent{Id=Guid.NewGuid().ToString("N"),Name="新建模板"};drafts.Add(created);Reload(created.Id);});Add(tools,"移除","agentRemove",()=>{if(current==null||drafts.Count<=1)return;drafts.RemoveAll(a=>a.Id==current.Id);current=null;Reload(drafts[0].Id);});rail.Children.Add(profiles);
        var body=new StackPanel();var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetColumn(scroll,1);grid.Children.Add(scroll);
        void Field(string title,UIElement element){body.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,10,0,5)});body.Children.Add(element);}
        Field("模板名称",name);Field("额外偏好（不会授予执行权限）",note);Field("汇报方式",reporting);foreach(var box in new[]{readOnly,failure,timeout}){box.Margin=new Thickness(0,10,0,0);body.Children.Add(box);}body.Children.Add(new TextBlock{Text="模板仅提供工作偏好；只读会强制禁止执行和传输，不会改写 AGENTS.md。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,0)});
        profiles.SelectionChanged+=(_,_)=>{if(loading)return;try{Capture();if(profiles.SelectedItem is CodexAgent agent)Load(agent);}catch(Exception ex){status.Text=ex.Message;loading=true;profiles.SelectedItem=current;loading=false;}};Reload(drafts[0].Id);
    }
    private static CodexAgentSettings Draft(CodexAgent[] all){var original=SettingsStore.Current.CodexAgents;return original with{Profiles=all,Preferred=all.Any(a=>a.Id==original.Preferred)?original.Preferred:all[0].Id,Bindings=original.Bindings.Where(pair=>all.Any(a=>a.Id==pair.Value)).ToDictionary(pair=>pair.Key,pair=>pair.Value)};}
    private void Capture(){if(current==null)return;var updated=current with{Name=name.Text.Trim(),Note=note.Text,ReadOnly=readOnly.IsChecked==true,AskOnFailure=failure.IsChecked==true,AskOnTimeout=timeout.IsChecked==true,Reporting=reporting.SelectedIndex};var all=drafts.Select(a=>a.Id==updated.Id?updated:a).ToArray();Draft(all).Validate();drafts=all.ToList();current=updated;}
    private void Load(CodexAgent agent){current=drafts.First(a=>a.Id==agent.Id);name.Text=current.Name;note.Text=current.Note;readOnly.IsChecked=current.ReadOnly;failure.IsChecked=current.AskOnFailure;timeout.IsChecked=current.AskOnTimeout;reporting.SelectedIndex=current.Reporting;}
    private void Reload(string id){loading=true;profiles.ItemsSource=drafts.ToArray();profiles.SelectedItem=drafts.First(a=>a.Id==id);loading=false;Load((CodexAgent)profiles.SelectedItem);}
}
