using System.Windows;
using System.Windows.Controls;

namespace MyTerm.Windows;

internal sealed class LocalTerminalTestWindow : Window
{
    internal TerminalPane Pane {get;private set;}=null!;
    internal LocalTerminalTestWindow(AppSettings draft)
    {
        Style=(Style)FindResource(typeof(Window));
        Title=L10n.T("终端测试");Width=850;Height=540;MinWidth=600;MinHeight=360;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
        var root=new DockPanel();Content=root;
        var command=new TextBox{Text=draft.ShellCommandPreview,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(10)};L10n.Exclude(command);DockPanel.SetDock(command,Dock.Top);root.Children.Add(command);
        var status=new TextBlock{Margin=new Thickness(10,6,10,6),TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
        void StartPane(){if(Pane!=null){root.Children.Remove(Pane);Pane.Dispose();}Pane=new TerminalPane(draft.ShellPath,draft.ShellArguments,text=>L10n.SetUserText(status,text),draft.WorkingDirectory,draft.LocalShell==LocalShell.Cygwin?CygwinIntegration.EnvironmentFor(draft):null,logging:SessionLogging.Never,rawArguments:draft.RawShellArguments);Pane.IsActivePane=()=>IsActive&&IsVisible;Pane.WindowActionRequested+=action=>{if(action=="closeEndedPane")Close();};Pane.ReconnectRequested+=StartPane;root.Children.Add(Pane);Pane.FocusTerminal();}
        StartPane();
        Loaded+=(_,_)=>Pane.FocusTerminal();Closed+=(_,_)=>Pane.Dispose();
    }
}
