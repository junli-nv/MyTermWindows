using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace MyTerm.Windows;
public sealed class ProfileDialog : Window
{
    public ServerProfile? Result{get;private set;}
    public bool ConnectRequested{get;private set;}
    public ProfileDialog(ServerProfile? original)
    {
        Style=(Style)FindResource(typeof(Window));
        Title="SSH 服务器";Width=780;Height=720;MinWidth=640;MinHeight=480;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
        var root=new DockPanel();Content=root;
        var top=new StackPanel{Margin=new Thickness(24,20,24,14)};
        top.Children.Add(new TextBlock{Text=original==null?"新建 SSH 连接":"编辑 SSH 连接",FontSize=21,FontWeight=FontWeights.SemiBold});
        top.Children.Add(new TextBlock{Text="支持主机直连、多级跳板与 OpenSSH 配置别名",Margin=new Thickness(0,7,0,0),Foreground=(Brush)FindResource("MutedBrush")});
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var bottom=new DockPanel{Margin=new Thickness(24,14,24,18)};
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=Button("取消");cancel.IsCancel=true;var check=Button("检查配置");var save=Button("保存");var connect=Button("保存并连接");connect.Style=(Style)FindResource("PrimaryButton");connect.IsDefault=true;
        foreach(var b in new[]{cancel,check,save,connect})actions.Children.Add(b);
        DockPanel.SetDock(actions,Dock.Right);bottom.Children.Add(actions);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        root.Children.Add(scroll);var body=new StackPanel{Margin=new Thickness(24,0,24,8)};scroll.Content=body;
        StackPanel Section(string title,string? description=null){
            var panel=new StackPanel();panel.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.SemiBold,FontSize=14,Margin=new Thickness(0,0,0,10)});
            if(description!=null)panel.Children.Add(new TextBlock{Text=description,TextWrapping=TextWrapping.Wrap,Foreground=(Brush)FindResource("MutedBrush"),FontSize=12,Margin=new Thickness(0,0,0,8)});
            var border=new Border{Child=panel,CornerRadius=new CornerRadius(7),BorderThickness=new Thickness(1),BorderBrush=(Brush)FindResource("BorderBrush"),Background=(Brush)FindResource("SurfaceBrush"),Padding=new Thickness(17),Margin=new Thickness(0,0,0,14)};body.Children.Add(border);return panel;
        }
        TextBox Field(StackPanel parent,string label,string value,string hint=""){
            parent.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,5,0,5),FontSize=12});
            var box=new TextBox{Text=value,Tag=hint,Margin=new Thickness(0,0,0,8)};parent.Children.Add(box);return box;
        }
        var basic=Section("基本信息");
        var name=Field(basic,"名称",original?.Name??"","留空使用主机名");
        var group=Field(basic,"分组",original?.Group??"","未分组");
        var host=Field(basic,"主机地址 / SSH 配置别名",original?.Host??"","例如 192.168.1.10 或 production");
        var user=Field(basic,"用户名（可选）",original?.User??"","留空沿用 SSH 配置");
        var port=Field(basic,"端口（可选）",original?.Port>0?original.Port.ToString():"","留空沿用 SSH 配置，默认 22");
        var authentication=Section("认证","认证请求、主机指纹和验证码会显示在终端中。");
        var mode=new ComboBox{ItemsSource=new[]{"自动（沿用 SSH 配置）","密码 / 交互认证","密钥 / SSH Agent"},SelectedIndex=(int)(original?.Authentication??AuthenticationMode.Automatic),Margin=new Thickness(0,0,0,8)};authentication.Children.Add(mode);
        var keyPanel=new StackPanel();authentication.Children.Add(keyPanel);
        var key=Field(keyPanel,"私钥路径（可选）",original?.KeyFile??"","留空使用配置文件或 SSH Agent");
        var keyBrowse=Button("选择私钥…");keyBrowse.HorizontalAlignment=HorizontalAlignment.Left;keyPanel.Children.Add(keyBrowse);
        var passwordNote=new TextBlock{Text="连接时输入密码；当前版本不保存密码。",Foreground=(Brush)FindResource("MutedBrush"),FontSize=12,TextWrapping=TextWrapping.Wrap};authentication.Children.Add(passwordNote);
        void AuthVisibility(){keyPanel.Visibility=mode.SelectedIndex==1?Visibility.Collapsed:Visibility.Visible;passwordNote.Visibility=mode.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;}
        mode.SelectionChanged+=(_,_)=>AuthVisibility();AuthVisibility();
        keyBrowse.Click+=(_,_)=>{var p=new OpenFileDialog{Title="选择 SSH 私钥"};if(p.ShowDialog(this)==true)key.Text=p.FileName;};
        var jumps=Section("跳板机 / ProxyJump","按实际连接顺序填写。支持 SSH 别名或 user@host:port，多级用逗号或换行分隔；各跳板的密钥与用户名可在 SSH 配置中设置。");
        var jump=Field(jumps,"跳板路径（可选）",original?.JumpHost??"","例如 bastion-a,bastion-b");jump.AcceptsReturn=true;jump.MinHeight=60;jump.TextWrapping=TextWrapping.Wrap;
        var advanced=Section("SSH 配置与高级选项","未显式填写的连接参数由 Windows OpenSSH 解析，包括 Host、Include 和通配规则。");
        var config=Field(advanced,"配置文件（可选）",original?.ConfigFile??"","留空使用 "+SshTools.DefaultConfig);
        var configBrowse=Button("选择配置文件…");configBrowse.HorizontalAlignment=HorizontalAlignment.Left;advanced.Children.Add(configBrowse);
        configBrowse.Click+=(_,_)=>{var p=new OpenFileDialog{Title="选择 OpenSSH 配置",Filter="SSH 配置|*.*"};if(p.ShowDialog(this)==true)config.Text=p.FileName;};
        var keep=new CheckBox{Content="保持连接（每 30 秒探测，连续 6 次失败后断开）",IsChecked=original?.KeepAlive??true};advanced.Children.Add(keep);
        var compression=new CheckBox{Content="SSH 压缩（未选定状态表示沿用配置）",IsThreeState=true,IsChecked=original?.Compression};advanced.Children.Add(compression);
        var debug=new CheckBox{Content="在终端显示 SSH 调试日志",IsChecked=original?.DebugLogging??false};advanced.Children.Add(debug);
        var timeout=Field(advanced,"连接超时（秒，可选）",original?.ConnectTimeout>0?original.ConnectTimeout.ToString():"","留空沿用 SSH 配置");
        var error=new TextBlock{Foreground=Brushes.IndianRed,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)};body.Children.Add(error);
        ServerProfile Read(){
            int Number(TextBox b){if(string.IsNullOrWhiteSpace(b.Text))return 0;if(!int.TryParse(b.Text,out int n))throw new ArgumentException("端口和超时必须是整数。");return n;}
            var jumpValue=string.Join(",",jump.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)).Replace(", ",",");
            var p=new ServerProfile{Id=original?.Id??Guid.NewGuid(),Name=name.Text.Trim(),Group=group.Text.Trim(),Host=host.Text.Trim(),User=user.Text.Trim(),Port=Number(port),KeyFile=key.Text.Trim(),JumpHost=jumpValue,ConfigFile=config.Text.Trim(),Authentication=(AuthenticationMode)mode.SelectedIndex,KeepAlive=keep.IsChecked==true,Compression=compression.IsChecked,DebugLogging=debug.IsChecked==true,ConnectTimeout=Number(timeout)};
            p.Validate();return p;
        }
        void Finish(bool open){try{Result=Read();ConnectRequested=open;DialogResult=true;}catch(Exception ex){error.Text=ex.Message;scroll.ScrollToBottom();}}
        save.Click+=(_,_)=>Finish(false);connect.Click+=(_,_)=>Finish(true);
        check.Click+=async(_,_)=>{
            check.IsEnabled=false;
            try{var output=await SshTools.Evaluate(Read());var window=new Window{Owner=this,Title="SSH 有效配置（未建立连接）",Width=650,Height=460,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=new TextBox{Text=output,IsReadOnly=true,FontFamily=new FontFamily("Consolas"),Margin=new Thickness(18),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap}};window.ShowDialog();}
            catch(Exception ex){error.Text=ex.Message;scroll.ScrollToBottom();}finally{check.IsEnabled=true;}
        };
    }
    private static Button Button(string text)=>new(){Content=text,Margin=new Thickness(5,0,0,0),Padding=new Thickness(12,6,12,6)};
}
public sealed class AliasPicker : Window
{
    private readonly ListBox list=new(){SelectionMode=SelectionMode.Extended,Margin=new Thickness(16)};
    public IEnumerable<string> Selected=>list.SelectedItems.Cast<string>();
    public AliasPicker(IReadOnlyList<string> aliases)
    {
        Style=(Style)FindResource(typeof(Window));
        Title="导入 SSH 配置";Width=440;Height=500;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel();Content=root;
        var label=new TextBlock{Text="选择要导入的 Host 别名；连接参数继续由 OpenSSH 读取。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(18)};DockPanel.SetDock(label,Dock.Top);root.Children.Add(label);
        var button=new Button{Content="导入所选别名",Margin=new Thickness(18),Style=(Style)FindResource("PrimaryButton")};DockPanel.SetDock(button,Dock.Bottom);root.Children.Add(button);
        list.ItemsSource=aliases;list.SelectAll();root.Children.Add(list);button.Click+=(_,_)=>{if(list.SelectedItems.Count>0)DialogResult=true;};
    }
}
