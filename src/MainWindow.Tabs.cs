using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private TabItem? draggedTab;
    private Point dragOrigin;
    private bool tabDragging;
    private bool movingTabs;
    private void InitializeTabNavigation()
    {
        tabListButton.Click+=(_,_)=>{
            var menu=new ContextMenu{PlacementTarget=tabListButton};
            foreach(var tab in tabs.Items.Cast<TabItem>()){
                var item=new MenuItem{Header=sessions[tab].Title,IsCheckable=true,IsChecked=tabs.SelectedItem==tab};
                L10n.Exclude(item);item.Click+=(_,_)=>SelectTab(tab);menu.Items.Add(item);
            }
            tabListButton.ContextMenu=menu;menu.IsOpen=true;
        };
        tabs.PreviewMouseWheel+=(_,e)=>{var scroll=TabScroller();if(scroll!=null){scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-e.Delta);e.Handled=true;}};
        tabs.PreviewMouseLeftButtonDown+=(_,e)=>{
            var hit=e.OriginalSource as DependencyObject;
            while(hit!=null&&hit is not TabItem){if(hit is ButtonBase)return;hit=hit is Visual?VisualTreeHelper.GetParent(hit):LogicalTreeHelper.GetParent(hit);}
            draggedTab=hit as TabItem;dragOrigin=e.GetPosition(tabs);tabDragging=false;
        };
        tabs.PreviewMouseMove+=(_,e)=>{
            if(draggedTab==null||e.LeftButton!=MouseButtonState.Pressed)return;
            var point=e.GetPosition(tabs);
            if(!tabDragging&&(point-dragOrigin).Length<SystemParameters.MinimumHorizontalDragDistance)return;
            if(!tabDragging){tabDragging=true;Mouse.Capture(tabs,CaptureMode.SubTree);}
            foreach(var candidate in tabs.Items.Cast<TabItem>().ToArray()){
                if(candidate==draggedTab)continue;
                var bounds=new Rect(candidate.TranslatePoint(new Point(),tabs),candidate.RenderSize);
                if(bounds.Contains(point)){MoveTab(draggedTab,tabs.Items.IndexOf(candidate));break;}
            }
        };
        tabs.PreviewMouseLeftButtonUp+=(_,_)=>EndTabDrag();
        tabs.LostMouseCapture+=(_,_)=>{draggedTab=null;tabDragging=false;};
        tabs.SelectionChanged+=(_,e)=>{if(e.Source==tabs&&tabs.SelectedItem is TabItem selected)Dispatcher.BeginInvoke(()=>selected.BringIntoView());};
    }
    private ScrollViewer? TabScroller()=>FindTabChild<ScrollViewer>(tabs);
    private static T? FindTabChild<T>(DependencyObject value)where T:DependencyObject{
        if(value is T result)return result;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(value);i++){var child=FindTabChild<T>(VisualTreeHelper.GetChild(value,i));if(child!=null)return child;}return null;
    }
    private void EndTabDrag(){bool restore=tabDragging;draggedTab=null;tabDragging=false;if(Mouse.Captured==tabs)Mouse.Capture(null);if(restore)Current?.Pane.FocusTerminal();}
    private void SelectTab(TabItem tab){if(!sessions.ContainsKey(tab))return;tabs.SelectedItem=tab;tab.BringIntoView();Current?.Pane.FocusTerminal();}
    private void MoveTab(TabItem tab,int destination)
    {
        int source=tabs.Items.IndexOf(tab);destination=Math.Clamp(destination,0,tabs.Items.Count-1);if(source<0||source==destination)return;
        var selected=tabs.SelectedItem;movingTabs=true;
        try{tabs.Items.RemoveAt(source);tabs.Items.Insert(destination,tab);tabs.SelectedItem=selected;}finally{movingTabs=false;}
        tab.BringIntoView();
    }
    private void MoveCurrentTab(int direction){if(tabs.SelectedItem is TabItem tab)MoveTab(tab,tabs.Items.IndexOf(tab)+direction);}
}
