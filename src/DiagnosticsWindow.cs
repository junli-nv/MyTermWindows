using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
namespace MyTerm.Windows;
internal sealed class DiagnosticsWindow : Window
{
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly Button record=new(){Name="startDiagnosticRecording"},marker=new(){Name="markDiagnosticIssue",Content="标记刚刚发生问题"};
    private readonly TextBlock state=new(){Margin=new Thickness(0,12,0,12)},message=new(){TextWrapping=TextWrapping.Wrap};
    private readonly Func<DiagnosticReport> capture;
    internal DiagnosticsWindow(Func<DiagnosticReport> capture){
        this.capture=capture;Title="终端诊断";Width=720;Height=460;MinWidth=580;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new StackPanel{Margin=new Thickness(20)};Content=new ScrollViewer{Content=root,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        root.Children.Add(new TextBlock{Text="终端诊断",FontSize=22,FontWeight=FontWeights.SemiBold});
        root.Children.Add(new TextBlock{Text="复现前开始记录，出现问题后标记、停止并导出。默认关闭，仅在内存保留最近 5000 条事件，最多记录 15 分钟。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,8)});
        root.Children.Add(new TextBlock{Text="只收集版本、终端尺寸、焦点、滚动状态和输入输出字节数；不收集文字正文、密码、令牌、主机名或配置文件，不自动上传。",TextWrapping=TextWrapping.Wrap});
        root.Children.Add(state);var actions=new WrapPanel();root.Children.Add(actions);
        foreach(var button in new[]{record,marker}){button.Margin=new Thickness(0,0,8,8);actions.Children.Add(button);}
        var clear=new Button{Name="clearDiagnosticRecording",Content="清除记录",Margin=new Thickness(0,0,8,8)};actions.Children.Add(clear);
        var export=new Button{Name="exportDiagnostics",Content="导出诊断包…",Margin=new Thickness(0,8,0,8),HorizontalAlignment=HorizontalAlignment.Left};root.Children.Add(export);
        root.Children.Add(new TextBlock{Text="关闭诊断窗口不会停止记录；退出 MyTerm 会清空。诊断包包含 JSON 和中英文摘要，反馈时请附发生时间和复现步骤。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)});root.Children.Add(message);
        record.Click+=(_,_)=>{if(DiagnosticLog.Current.Recording)DiagnosticLog.Current.Stop();else DiagnosticLog.Current.Start();message.Text="";Refresh();};
        marker.Click+=(_,_)=>{DiagnosticLog.Current.Record(DiagnosticEvent.Marker);message.Text="已标记问题时间。";Refresh();};
        clear.Click+=(_,_)=>{DiagnosticLog.Current.Clear();message.Text="";Refresh();};
        export.Click+=(_,_)=>{var picker=new SaveFileDialog{Title=L10n.T("导出诊断包"),Filter="ZIP (*.zip)|*.zip",FileName="MyTermWindows-Diagnostics.zip"};if(picker.ShowDialog(this)!=true)return;try{capture().Archive(picker.FileName);message.Text="诊断包已导出。请附上问题发生时间和复现步骤。";}catch{message.Text="诊断包导出失败。";}};
        Closing+=(_,_)=>{var owner=Owner;if(IsActive&&owner!=null)Dispatcher.BeginInvoke(()=>{if(owner.IsVisible)owner.Activate();});};
        timer.Tick+=(_,_)=>Refresh();Loaded+=(_,_)=>{Refresh();timer.Start();};Closed+=(_,_)=>timer.Stop();SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
        ManagementActions.AddDone(this,root);
    }
    private void Refresh(){var log=DiagnosticLog.Current.Snapshot();record.Content=log.Recording?"停止记录":"开始新记录";marker.IsEnabled=log.Recording;L10n.SetUserText(state,log.Recording?"正在记录诊断 · {0} / 5000":"诊断记录已停止 · {0} / 5000",log.Entries.Length);}
}
