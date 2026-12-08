using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private void InitializeConnectionNavigation()
    {
        connectionFilter.ItemsSource=new[]{"全部连接","收藏连接","最近使用"};connectionFilter.SelectedIndex=0;
        connectionFilter.SelectionChanged+=(_,_)=>RefreshConnectionView();RefreshConnectionView();
        SettingsStore.Changed+=RefreshConnectionView;Closed+=(_,_)=>SettingsStore.Changed-=RefreshConnectionView;
        var favorite=AddMenu(servers.ContextMenu!,"收藏 / 取消收藏",ToggleFavorite);favorite.Name="toggleFavoriteConnection";favorite.IsCheckable=true;
        InitializeGroups();
        servers.ContextMenu!.Opened+=(_,_)=>{favorite.IsEnabled=servers.SelectedItem is ServerProfile;favorite.IsChecked=servers.SelectedItem is ServerProfile{Favorite:true};};
    }
    private void RefreshConnectionView()
    {
        var view=CollectionViewSource.GetDefaultView(profiles);int filter=connectionFilter.SelectedIndex;
        using(view.DeferRefresh()){
            view.GroupDescriptions.Clear();view.SortDescriptions.Clear();
            var grouping=new PropertyGroupDescription(nameof(ServerProfile.Group));if(filter==0&&search.Text.Length==0)foreach(var name in connectionGroups)grouping.GroupNames.Add(name);view.GroupDescriptions.Add(grouping);view.SortDescriptions.Add(new(nameof(ServerProfile.GroupName),ListSortDirection.Ascending));
            if(filter==2)view.SortDescriptions.Add(new(nameof(ServerProfile.LastUsed),ListSortDirection.Descending));
            view.SortDescriptions.Add(new(nameof(ServerProfile.DisplayName),ListSortDirection.Ascending));
            view.Filter=item=>item is ServerProfile p&&(filter!=1||p.Favorite)&&(filter!=2||p.LastUsed!=null)&&(p.DisplayName+" "+p.Endpoint+" "+p.Group).Contains(search.Text,StringComparison.OrdinalIgnoreCase);
        }
    }
    private void ToggleFavorite()
    {
        if(servers.SelectedItem is not ServerProfile profile)return;
        var updated=profile with{Favorite=!profile.Favorite};
        if(Commit(profiles.Select(p=>p.Id==profile.Id?updated:p).ToList()))servers.SelectedItem=updated;
    }
    private void RememberConnection(ServerProfile profile)
    {
        if(profileLoadError!=null||!profiles.Any(p=>p.Id==profile.Id))return;
        var updated=profiles.Select(p=>p.Id==profile.Id?p with{LastUsed=DateTimeOffset.UtcNow}:p).ToList();
        try{ProfileStore.Save(updated);profiles.Clear();foreach(var item in updated)profiles.Add(item);servers.SelectedItem=profiles.FirstOrDefault(p=>p.Id==profile.Id);}catch(Exception ex){SetStatus(L10n.T("无法保存最近连接：")+ex.Message);}
    }
}
