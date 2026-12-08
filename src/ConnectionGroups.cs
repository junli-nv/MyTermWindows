using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;

internal static class ConnectionGroupStore
{
    private static string FilePath=>Path.Combine(ProfileStore.DirectoryPath,"connection-groups.json");
    internal static string[] Load(){if(!File.Exists(FilePath))return [];if(new FileInfo(FilePath).Length>65536)throw new IOException("分组配置过大。");return Validate(JsonSerializer.Deserialize<string[]>(File.ReadAllText(FilePath))??throw new IOException("分组配置无效。"));}
    internal static string[] Validate(IEnumerable<string> values){var names=values.ToArray();if(names.Length>256||names.Any(n=>string.IsNullOrWhiteSpace(n)||n.Length>100||n.Any(char.IsControl)))throw new ArgumentException("分组名称须为 1–100 字符，最多 256 个分组。");return names.Distinct(StringComparer.Ordinal).Order(StringComparer.CurrentCultureIgnoreCase).ToArray();}
    internal static void Save(IEnumerable<string> names){var data=JsonSerializer.SerializeToUtf8Bytes(Validate(names));Directory.CreateDirectory(ProfileStore.DirectoryPath);string temp=FilePath+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllBytes(temp,data);File.Move(temp,FilePath,true);}finally{if(File.Exists(temp))File.Delete(temp);}}
}

internal sealed class ConnectionGroupWindow : Window
{
    private sealed record GroupRow(string Name,int Count){public override string ToString()=>(Name.Length==0?L10n.T("未分组"):Name)+" ("+Count+")";}
    internal ConnectionGroupWindow(Func<IReadOnlyList<ServerProfile>> connections,Func<string[]> names,Action<string> create,Action<string,string> rename,Action<string> dissolve,Action<Guid,string> move,Guid? initial)
    {
        Title=L10n.T("SSH 分组管理");Width=680;Height=500;MinWidth=600;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel{Margin=new Thickness(24)};Content=root;
        var top=new StackPanel{Margin=new Thickness(0,0,0,14)};DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);top.Children.Add(new TextBlock{Text="SSH 分组管理",FontSize=23});top.Children.Add(new TextBlock{Text="创建、重命名分组，或移动连接。解散分组不会删除连接。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);var error=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)};footer.Children.Add(error);ManagementActions.AddDone(this,footer);
        var body=new DockPanel();root.Children.Add(body);var actions=new StackPanel{Width=170,Margin=new Thickness(16,0,0,0)};DockPanel.SetDock(actions,Dock.Right);body.Children.Add(actions);
        var groups=new ListBox{Name="connectionGroups"};body.Children.Add(groups);var profiles=new ComboBox{Name="groupConnection",MinHeight=34};
        void Refresh(string? selected=null){var source=connections();Guid? id=(profiles.SelectedItem as ServerProfile)?.Id??initial;profiles.ItemsSource=source.OrderBy(p=>p.DisplayName).ToArray();profiles.SelectedItem=source.FirstOrDefault(p=>p.Id==id);if(profiles.SelectedIndex<0&&source.Count>0)profiles.SelectedIndex=0;var all=names().Concat(source.Select(p=>p.Group)).Append("").Distinct().Order(StringComparer.CurrentCultureIgnoreCase).Select(n=>new GroupRow(n,source.Count(p=>p.Group==n))).ToArray();groups.ItemsSource=all;groups.SelectedItem=all.FirstOrDefault(g=>g.Name==(selected??""));}
        void Add(string label,string id,Action action){var button=new Button{Content=label,Name=id,Margin=new Thickness(0,0,0,8)};actions.Children.Add(button);button.Click+=(_,_)=>{try{error.Text="";action();}catch(Exception ex){error.Text=ex.Message;}};}
        Add("新建分组…","createConnectionGroup",()=>{var input=new RenameTabWindow("","新建分组","分组名称"){Owner=this};if(input.ShowDialog()==true){create(input.TabTitle);Refresh(input.TabTitle);}});
        Add("重命名分组…","renameConnectionGroup",()=>{if(groups.SelectedItem is not GroupRow row||row.Name.Length==0)return;var input=new RenameTabWindow(row.Name,"重命名分组","分组名称"){Owner=this};if(input.ShowDialog()==true){rename(row.Name,input.TabTitle);Refresh(input.TabTitle);}});
        Add("解散分组…","dissolveConnectionGroup",()=>{if(groups.SelectedItem is not GroupRow row||row.Name.Length==0)return;if(AppDialog.Show(this,"解散分组并将连接移到未分组？连接和密码不会删除。","解散分组",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;dissolve(row.Name);Refresh();});
        actions.Children.Add(new TextBlock{Text="移动连接",Margin=new Thickness(0,18,0,6)});actions.Children.Add(profiles);
        Add("移入选中分组","moveGroupConnection",()=>{if(groups.SelectedItem is GroupRow group&&profiles.SelectedItem is ServerProfile profile){move(profile.Id,group.Name);Refresh(group.Name);}});
        Refresh(connections().FirstOrDefault(p=>p.Id==initial)?.Group);SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
    }
}

// Group by the original key, so a named group cannot merge with translated Ungrouped.
public sealed class ConnectionGroupLabelConverter : System.Windows.Markup.MarkupExtension,System.Windows.Data.IValueConverter
{
    public override object ProvideValue(IServiceProvider serviceProvider)=>this;
    public object Convert(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>value is string name&&name.Length>0?name:L10n.T("未分组");
    public object ConvertBack(object value,Type targetType,object parameter,System.Globalization.CultureInfo culture)=>throw new NotSupportedException();
}
