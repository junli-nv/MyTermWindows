using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Terminal.Wpf;
namespace MyTerm.NativePrototype;

internal sealed class PrototypeWindow : Window
{
    internal readonly List<(TerminalControl View,NativeSession Session)> Terminals=[];
    private readonly TabControl tabs=new(){Background=new SolidColorBrush(Color.FromRgb(41,47,58))};
    private readonly Grid terminalHost=new();
    private readonly TextBlock status=new(){Foreground=Brushes.LightGray,Margin=new Thickness(10,4,10,4),Text="Native prototype — isolated from your saved sessions / 原生原型，不读取已保存连接"};
    private readonly Stopwatch startup=Stopwatch.StartNew();
    internal long FirstReadyMilliseconds;
    internal int SelectedIndex {get=>tabs.SelectedIndex;set=>tabs.SelectedIndex=value;}
    internal static readonly Color Nord=Color.FromRgb(41,47,58);
    [DllImport("dwmapi.dll")]private static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int value,int size);
    internal PrototypeWindow()
    {
        Title="MyTerm Native Prototype / 原生终端验证版";Width=1080;Height=700;MinWidth=650;MinHeight=380;
        Background=new SolidColorBrush(Nord);Foreground=Brushes.White;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Parse("""
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style TargetType="TabControl"><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TabControl"><TabPanel IsItemsHost="True" Background="#292F3A"/></ControlTemplate></Setter.Value></Setter></Style>
              <Style TargetType="TabItem"><Setter Property="Foreground" Value="#DFE6EF"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TabItem"><Border x:Name="tab" Background="#292F3A" BorderBrush="#455569" BorderThickness="0,0,0,2" Padding="12,5"><ContentPresenter ContentSource="Header"/></Border><ControlTemplate.Triggers><Trigger Property="IsSelected" Value="True"><Setter TargetName="tab" Property="Background" Value="#455569"/><Setter TargetName="tab" Property="BorderBrush" Value="#99C9D4"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
              <Style TargetType="ScrollBar"><Setter Property="Width" Value="12"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar"><Grid Background="#292F3A"><Track x:Name="PART_Track" IsDirectionReversed="True"><Track.DecreaseRepeatButton><RepeatButton Command="ScrollBar.PageUpCommand" Opacity="0"/></Track.DecreaseRepeatButton><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Background="#627085" CornerRadius="4" Margin="2"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb><Track.IncreaseRepeatButton><RepeatButton Command="ScrollBar.PageDownCommand" Opacity="0"/></Track.IncreaseRepeatButton></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>
            </ResourceDictionary>
            """));
        var root=new DockPanel();var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(6)};
        void Button(string text,Action action){var b=new Button{Content=text,Margin=new Thickness(3),Padding=new Thickness(10,5,10,5),Background=new SolidColorBrush(Color.FromRgb(59,68,83)),Foreground=Brushes.White};b.Click+=(_,_)=>action();actions.Children.Add(b);}
        Button("New / 新建",()=>AddCmd());Button("Copy / 复制",()=>{if(tabs.SelectedIndex>=0){string text=Terminals[tabs.SelectedIndex].View.GetSelectedText();if(text.Length>0)Clipboard.SetText(text);}});
        Button("Paste / 粘贴",()=>{if(tabs.SelectedIndex>=0&&Clipboard.ContainsText())Terminals[tabs.SelectedIndex].Session.WriteInput(Clipboard.GetText());});
        Button("Close tab / 关闭标签",CloseSelected);
        DockPanel.SetDock(actions,Dock.Top);root.Children.Add(actions);DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);tabs.Height=34;DockPanel.SetDock(tabs,Dock.Top);root.Children.Add(tabs);root.Children.Add(terminalHost);Content=root;
        SourceInitialized+=(_,_)=>{int dark=1;DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref dark,4);};
        Closing+=(_,_)=>{foreach(var terminal in Terminals.ToArray())terminal.Session.Dispose();};
        tabs.SelectionChanged+=(_,e)=>{if(e.Source!=tabs)return;for(int i=0;i<Terminals.Count;i++)Terminals[i].View.Visibility=i==tabs.SelectedIndex?Visibility.Visible:Visibility.Hidden;if(tabs.SelectedIndex>=0)Dispatcher.BeginInvoke(()=>{if(tabs.SelectedIndex>=0&&tabs.SelectedIndex<Terminals.Count)Terminals[tabs.SelectedIndex].View.Focus();});};
    }
    internal NativeSession AddCmd()=>Add(Path.Combine(Environment.SystemDirectory,"cmd.exe"),["/d","/q","/k"],"Local / 本地");
    internal NativeSession Add(string executable,string[] arguments,string title,IReadOnlyDictionary<string,string>? environment=null)
    {
        var session=new NativeSession(executable,arguments,environment);
        var view=new TerminalControl{Background=new SolidColorBrush(Nord)};
        var tab=new TabItem{Header=title,Background=new SolidColorBrush(Nord),Foreground=Brushes.White};
        Terminals.Add((view,session));
        bool connected=false;
        view.Loaded+=(_,_)=>{
            if(connected)return;connected=true;ApplyTheme(view);view.Connection=session;
        };
        session.Ready+=()=>Dispatcher.BeginInvoke(()=>{if(FirstReadyMilliseconds==0)FirstReadyMilliseconds=startup.ElapsedMilliseconds;status.Text="Native terminal ready / 原生终端已就绪";});
        session.Exited+=code=>Dispatcher.BeginInvoke(()=>status.Text="Session ended / 会话结束: "+code);
        session.InputRejected+=message=>Dispatcher.BeginInvoke(()=>status.Text=message);
        terminalHost.Children.Add(view);tabs.Items.Add(tab);tabs.SelectedItem=tab;return session;
    }
    internal static void ApplyTheme(TerminalControl view)
    {
        static uint C(uint rgb)=>((rgb&255)<<16)|(rgb&0x00ff00)|((rgb>>16)&255);
        view.SetTheme(new TerminalTheme{DefaultBackground=C(0x292F3A),DefaultForeground=C(0xDFE6EF),DefaultSelectionBackground=C(0x455569),CursorStyle=CursorStyle.BlinkingBar,
            ColorTable=new uint[]{0x3B4453,0xD5878F,0xAAC79A,0xE5C48D,0x91ACD4,0xC6A3C4,0x8DC4CB,0xD8E0EC,0x8490A5,0xEBA4AC,0xC0DDB1,0xF5DAA8,0xAEC6EA,0xDEC0DC,0xACDEE2,0xF2F5FA}.Select(C).ToArray()},"Consolas",14,Nord);
    }
    private void CloseSelected(){int index=tabs.SelectedIndex;if(index<0)return;var item=Terminals[index];item.Session.Dispose();terminalHost.Children.Remove(item.View);Terminals.RemoveAt(index);tabs.Items.RemoveAt(index);}
}
