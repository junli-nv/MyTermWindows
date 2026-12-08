using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    private readonly string serverDragFormat="MyTerm.Connection."+Guid.NewGuid().ToString("N");
    private Point serverDragStart;
    private Guid? serverDragId;
    private void InitializeGroupDragging()
    {
        servers.AllowDrop=true;
        servers.PreviewMouseLeftButtonDown+=(_,e)=>{
            serverDragId=(ItemsControl.ContainerFromElement(servers,e.OriginalSource as DependencyObject) as ListBoxItem)?.Content is ServerProfile p?p.Id:null;
            serverDragStart=e.GetPosition(servers);DesktopInput.Trace?.Invoke("GROUP drag candidate="+serverDragId.HasValue);
        };
        servers.PreviewMouseLeftButtonUp+=(_,_)=>serverDragId=null;
        servers.PreviewMouseMove+=(_,e)=>{
            if(e.LeftButton!=MouseButtonState.Pressed||serverDragId is not{} id)return;
            var delta=e.GetPosition(servers)-serverDragStart;
            if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            serverDragId=null;DesktopInput.Trace?.Invoke("GROUP drag begins");
            var result=DragDrop.DoDragDrop(servers,new DataObject(serverDragFormat,id.ToString("D")),DragDropEffects.Move);DesktopInput.Trace?.Invoke("GROUP drag result="+result);
        };
        foreach(var target in new UIElement[]{servers,ungroupDropTarget}){
            target.DragOver+=(_,e)=>{e.Effects=CanMove(e)?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
            target.Drop+=(_,e)=>{
                DesktopInput.Trace?.Invoke("GROUP dropped ungroup="+ReferenceEquals(target,ungroupDropTarget)+" valid="+CanMove(e));e.Effects=DragDropEffects.None;e.Handled=true;if(!CanMove(e))return;
                var id=Guid.Parse((string)e.Data.GetData(serverDragFormat));
                var group=ReferenceEquals(target,ungroupDropTarget)?"":DropGroup(e.OriginalSource as DependencyObject);
                if(group==null)return;
                var profile=profiles.First(p=>p.Id==id);if(profile.Group==group)return;
                if(Commit(profiles.Select(p=>p.Id==id?p with{Group=group}:p).ToList())){
                    servers.SelectedItem=profiles.First(p=>p.Id==id);e.Effects=DragDropEffects.Move;
                }
            };
        }
        bool CanMove(DragEventArgs e)=>profileLoadError==null&&groupLoadError==null&&e.Data.GetDataPresent(serverDragFormat)&&e.Data.GetData(serverDragFormat) is string value&&Guid.TryParse(value,out var id)&&profiles.Any(p=>p.Id==id)&&(ReferenceEquals(e.RoutedEvent,DragDrop.DropEvent)||e.AllowedEffects.HasFlag(DragDropEffects.Move));
    }
    private static string? DropGroup(DependencyObject? element)
    {
        for(var current=element;current!=null;current=current is Visual?VisualTreeHelper.GetParent(current):LogicalTreeHelper.GetParent(current)){
            if(current is ListBoxItem{Content:ServerProfile profile})return profile.Group;
            if(current is GroupItem{DataContext:CollectionViewGroup group})return group.Name as string;
        }
        return null;
    }
}
