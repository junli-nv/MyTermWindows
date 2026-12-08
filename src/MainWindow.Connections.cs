using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private void InitializeConnectionNavigation()
    {
        RefreshConnectionView();
        SettingsStore.Changed+=RefreshConnectionView;Closed+=(_,_)=>SettingsStore.Changed-=RefreshConnectionView;
        InitializeGroups();
        InitializeGroupDragging();
    }
    private void RefreshConnectionView()
    {
        var view=CollectionViewSource.GetDefaultView(profiles);
        using(view.DeferRefresh()){
            view.GroupDescriptions.Clear();view.SortDescriptions.Clear();
            var grouping=new PropertyGroupDescription(nameof(ServerProfile.Group));foreach(var name in connectionGroups)grouping.GroupNames.Add(name);view.GroupDescriptions.Add(grouping);view.SortDescriptions.Add(new(nameof(ServerProfile.GroupName),ListSortDirection.Ascending));
            view.SortDescriptions.Add(new(nameof(ServerProfile.DisplayName),ListSortDirection.Ascending));
            view.Filter=null;
        }
    }
}
