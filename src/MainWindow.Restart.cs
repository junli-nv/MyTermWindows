using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace MyTerm.Windows;

public sealed partial class MainWindow
{
    private readonly HashSet<Guid> restarting=[];
    private bool CanRestart(SessionTab? info)=>info is{PaneClosed:false,Pane:{Stopped:true}}&&!restarting.Contains(info.Id)&&(info.Profile!=null||info.CodexEnvironment==null&&info.Association==null&&info.CodexAction==null);
    private bool EndedSessionShortcutAllowed()
    {
        if(!IsActive||!IsEnabled||Mouse.Captured!=null||OwnedWindows.OfType<Window>().Any(window=>window.IsVisible))return false;
        if(Keyboard.FocusedElement is not DependencyObject focused)return true;
        if(Window.GetWindow(focused)!=this)return false;
        for(DependencyObject? node=focused;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node)){
            if(node is TextBoxBase or PasswordBox or ComboBox or MenuItem or SftpPanel)return false;
            if(node is TerminalPane pane&&!ReferenceEquals(pane,Current?.Pane))return false;
        }
        return true;
    }
}
