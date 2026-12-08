using System.Windows;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    private string[] connectionGroups=[];
    private string? groupLoadError;
    private void InitializeGroups(){if(!smoke)try{connectionGroups=ConnectionGroupStore.Load();}catch(Exception ex){groupLoadError=ex.Message;}groupsMenu.Click+=(_,_)=>OpenConnectionGroups();groupsButton.Click+=(_,_)=>OpenConnectionGroups();AddMenu(servers.ContextMenu!,"管理 SSH 分组…",OpenConnectionGroups);RefreshConnectionView();}
    private void OpenConnectionGroups(){
        if(profileLoadError!=null||groupLoadError!=null){AppDialog.Show(this,profileLoadError??groupLoadError!,"连接配置需要修复");return;}
        void Save(List<ServerProfile> values,IEnumerable<string> names){var next=ConnectionGroupStore.Validate(names);var old=connectionGroups;ConnectionGroupStore.Save(next);try{ProfileStore.Save(values);}catch{ConnectionGroupStore.Save(old);throw;}connectionGroups=next;var selected=(servers.SelectedItem as ServerProfile)?.Id;profiles.Clear();foreach(var profile in values)profiles.Add(profile);RefreshConnectionView();servers.SelectedItem=profiles.FirstOrDefault(p=>p.Id==selected);}
        void ValidateNew(string name,string? old=null){ConnectionGroupStore.Validate([name]);if(name!=old&&(connectionGroups.Contains(name)||profiles.Any(p=>p.Group==name)))throw new ArgumentException("分组名称已存在。");}
        new ConnectionGroupWindow(()=>profiles.ToArray(),()=>connectionGroups,
            name=>{ValidateNew(name);Save(profiles.ToList(),connectionGroups.Append(name));},
            (old,name)=>{ValidateNew(name,old);Save(profiles.Select(p=>p.Group==old?p with{Group=name}:p).ToList(),connectionGroups.Where(n=>n!=old).Append(name));},
            name=>Save(profiles.Select(p=>p.Group==name?p with{Group=""}:p).ToList(),connectionGroups.Where(n=>n!=name)),
            (id,name)=>Save(profiles.Select(p=>p.Id==id?p with{Group=name}:p).ToList(),connectionGroups),
            (servers.SelectedItem as ServerProfile)?.Id){Owner=this}.ShowDialog();
    }
}
