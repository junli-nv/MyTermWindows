using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace MyTerm.Windows;
public sealed class ProfileDialog : Window
{
    private readonly Dictionary<Guid,(ServerProfile Profile,string Password,bool Clear,string Supplied)> pendingHopCredentials=[];
    public async Task SaveHopCredentials(){foreach(var edit in pendingHopCredentials.Values.Where(e=>(e.Password.Length>0||e.Clear)&&Result?.DetailedJumps.Any(h=>h.Id==e.Profile.Id)==true)){var identity=await SshIdentity.Resolve(edit.Profile);var account=identity.Scope(edit.Profile)+":password";if(edit.Clear)SshCredentialStore.Default.Delete(account);if(edit.Password.Length>0)SshCredentialStore.Default.Save(account,edit.Profile.Id,edit.Profile.DisplayName,edit.Profile.Endpoint,edit.Password);}}
    public ServerProfile? Result{get;private set;}
    public bool ConnectRequested{get;private set;}
    public string PasswordToSave{get;private set;}="";
    public bool ClearSavedPassword{get;private set;}
    public string SuppliedPassword{get;private set;}="";
    public ProfileDialog(ServerProfile? original,bool allowConnect=true,bool sessionEdit=false,bool hopOnly=false,string initialPassword="")
    {
        Style=(Style)FindResource(typeof(Window));
        Title=L10n.T(hopOnly?"编辑跳板级别":"SSH 服务器");Width=780;Height=720;MinWidth=640;MinHeight=480;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
        var root=new DockPanel();Content=root;
        var top=new StackPanel{Margin=new Thickness(24,20,24,14)};
        top.Children.Add(new TextBlock{Text=hopOnly?"配置此级跳板":original==null?"新建 SSH 连接":"编辑 SSH 连接",FontSize=21,FontWeight=FontWeights.SemiBold});
        var subtitle=new TextBlock{Text="支持主机直连、多级跳板与 OpenSSH 配置别名",Margin=new Thickness(0,7,0,0)};subtitle.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");top.Children.Add(subtitle);
        if(sessionEdit)top.Children.Add(new TextBlock{Text="连接参数保存后用于新建连接或重连；当前 SSH 保持运行。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,7,0,0)});
        DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var bottom=new DockPanel{Margin=new Thickness(24,14,24,18)};
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=Button("取消");cancel.IsCancel=true;var check=Button("检查连接");var save=Button("保存");var connect=Button("保存并连接");connect.Style=(Style)FindResource("PrimaryButton");connect.IsDefault=true;
        foreach(var b in new[]{cancel,check,save,connect})actions.Children.Add(b);
        if(!allowConnect){connect.Visibility=Visibility.Collapsed;save.IsDefault=true;}
        DockPanel.SetDock(actions,Dock.Right);bottom.Children.Add(actions);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var scroll=new ScrollViewer{Name="profileScroll",VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        root.Children.Add(scroll);var body=new StackPanel{Margin=new Thickness(24,0,24,8)};scroll.Content=body;
        StackPanel Section(string title,string? description=null,bool collapsible=false){
            var panel=new StackPanel();if(!collapsible)panel.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.SemiBold,FontSize=14,Margin=new Thickness(0,0,0,10)});
            if(description!=null){var note=new TextBlock{Text=description,TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,0,0,8)};note.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");panel.Children.Add(note);}
            var border=new Border{Tag="ProfileSection",Child=collapsible?new Expander{Header=title,Content=panel,IsExpanded=false}:panel,CornerRadius=new CornerRadius(3),BorderThickness=new Thickness(1),Padding=new Thickness(14),Margin=new Thickness(0,0,0,14)};border.SetResourceReference(Border.BorderBrushProperty,"BorderBrush");border.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");if(hopOnly&&title is not ("基本信息" or "认证"))border.Visibility=Visibility.Collapsed;body.Children.Add(border);return panel;
        }
        TextBox Field(StackPanel parent,string label,string value,string hint=""){
            parent.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,5,0,5),FontSize=12});
            var box=new TextBox{Text=value,Tag=hint,Margin=new Thickness(0,0,0,8)};parent.Children.Add(box);return box;
        }
        var basic=Section("基本信息");
        (StackPanel Left,StackPanel Right) Row(Panel parent,double right=0){var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition{Width=right>0?new GridLength(right):new GridLength(1,GridUnitType.Star)});var left=new StackPanel{Margin=new Thickness(0,0,12,0)};var rightPanel=new StackPanel();Grid.SetColumn(rightPanel,1);grid.Children.Add(left);grid.Children.Add(rightPanel);parent.Children.Add(grid);return(left,rightPanel);}
        var names=Row(basic);var name=Field(names.Left,"名称",original?.Name??"","留空使用主机名");
        if(hopOnly)names.Right.Visibility=Visibility.Collapsed;var group=Field(names.Right,"分组",original?.Group??"","未分组");
        var endpoint=Row(basic,130);var host=Field(endpoint.Left,"主机地址 / SSH 配置别名",original?.Host??"","例如 192.168.1.10 或 production");
        var user=Field(basic,"用户名（可选）",original?.User??"","留空沿用 SSH 配置");
        var port=Field(endpoint.Right,"端口（可选）",original?.Port>0?original.Port.ToString():"","默认 22");
        var authentication=Section("认证","主机指纹、密码、验证码和密钥口令将通过独立认证窗口确认。");
        var mode=new ComboBox{ItemsSource=new[]{"自动（沿用 SSH 配置）","密码 / 交互认证","密钥 / SSH Agent"},SelectedIndex=(int)(original?.Authentication??AuthenticationMode.Automatic),Margin=new Thickness(0,0,0,8)};authentication.Children.Add(mode);
        var keyPanel=new StackPanel();authentication.Children.Add(keyPanel);
        var key=Field(keyPanel,"私钥路径（可选）",original?.KeyFile??"","留空使用配置文件或 SSH Agent");
        var keyBrowse=Button("选择私钥…");keyBrowse.HorizontalAlignment=HorizontalAlignment.Left;keyPanel.Children.Add(keyBrowse);
        var passwordPanel=new StackPanel();authentication.Children.Add(passwordPanel);
        passwordPanel.Children.Add(new TextBlock{Text="SSH 密码（留空沿用已保存密码）",Margin=new Thickness(0,8,0,5)});
        var password=new RevealablePasswordBox{MinHeight=34,Password=initialPassword};passwordPanel.Children.Add(password);
        var rememberPassword=new CheckBox{Content="在 MyTerm 中保存密码",IsChecked=true};passwordPanel.Children.Add(rememberPassword);
        var passwordNote=new TextBlock{Text="密码单独加密保存在本机，不写入连接导出。密钥口令和验证码不会自动保存。",FontSize=12,TextWrapping=TextWrapping.Wrap};passwordNote.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");passwordPanel.Children.Add(passwordNote);
        var clearPassword=new CheckBox{Content="保存时清除此连接已保存的密码"};passwordPanel.Children.Add(clearPassword);
        void AuthVisibility(){keyPanel.Visibility=mode.SelectedIndex==1?Visibility.Collapsed:Visibility.Visible;passwordPanel.Visibility=mode.SelectedIndex==2?Visibility.Collapsed:Visibility.Visible;}
        mode.SelectionChanged+=(_,_)=>AuthVisibility();AuthVisibility();
        keyBrowse.Click+=(_,_)=>{var managed=Path.Combine(ProfileStore.DirectoryPath,"Keys");var p=new OpenFileDialog{Title=L10n.T("选择 SSH 私钥"),InitialDirectory=Directory.Exists(managed)?managed:Path.GetDirectoryName(SshTools.DefaultConfig)!};if(p.ShowDialog(this)==true)key.Text=p.FileName;};
        var keyManager=Button("SSH 密钥管理…");keyManager.HorizontalAlignment=HorizontalAlignment.Left;keyManager.Margin=new Thickness(5,8,0,0);keyPanel.Children.Add(keyManager);keyManager.Click+=(_,_)=>new SshKeyWindow{Owner=this}.ShowDialog();
        var permissions=Button("检查 / 修复私钥权限…");keyPanel.Children.Add(permissions);permissions.Click+=(_,_)=>new SshKeyPermissionWindow(string.IsNullOrWhiteSpace(key.Text)?null:key.Text){Owner=this}.ShowDialog();
        var hopConfig=hopOnly?Field(authentication,"配置文件（可选）",original?.ConfigFile??""):null;
        var jumps=Section("跳板链 / ProxyJump（支持多级）","直接逐级添加并配置主机、账号、端口与认证，按列表顺序连接；也可选用已保存跳板。高级别名路径与逐级配置二选一。",true);
        var jump=Field(jumps,"跳板路径（可选）",original?.JumpHost??"","例如 bastion-a,bastion-b");jump.AcceptsReturn=true;jump.MinHeight=60;jump.TextWrapping=TextWrapping.Wrap;var aliasLabel=jumps.Children[jumps.Children.Count-2];jumps.Children.Remove(aliasLabel);jumps.Children.Remove(jump);var aliasBody=new StackPanel();aliasBody.Children.Add(aliasLabel);aliasBody.Children.Add(jump);var aliasEditor=new Expander{Header="高级：ProxyJump 别名路径",Content=aliasBody,IsExpanded=!string.IsNullOrWhiteSpace(original?.JumpHost),Margin=new Thickness(0,10,0,0)};
        var detailed=new System.Collections.ObjectModel.ObservableCollection<JumpServer>(original?.DetailedJumps??[]);var route=new ListBox{Name="jumpRoute",ItemsSource=detailed,MinHeight=70,MaxHeight=140,Margin=new Thickness(0,8,0,8)};route.SetResourceReference(StyleProperty,"JumpRouteList");jumps.Children.Add(route);
        var library=new ComboBox{Name="jumpLibrary",Margin=new Thickness(0,4,0,8),DisplayMemberPath=nameof(ServerProfile.DisplayName)};try{library.ItemsSource=hopOnly?Array.Empty<ServerProfile>():JumpLibrary.Load().ToArray();}catch{library.ItemsSource=Array.Empty<ServerProfile>();}jumps.Children.Add(library);if(library.Items.Count>0)library.SelectedIndex=0;var routeNote=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};jumps.Children.Add(routeNote);void UpdateRouteNote()=>L10n.SetUserText(routeNote,"已配置 {0} 级跳板，按列表顺序连接。",detailed.Count);detailed.CollectionChanged+=(_,_)=>UpdateRouteNote();UpdateRouteNote();if(jumps.Parent is Expander expander){expander.Name="profileJumps";expander.IsExpanded=detailed.Count>0||!string.IsNullOrWhiteSpace(original?.JumpHost);}
        var hopActions=new WrapPanel();jumps.Children.Add(hopActions);
        void EditHop(JumpServer? selected){
            if(selected==null&&detailed.Count>=10)return;var initial=selected==null?"":pendingHopCredentials.GetValueOrDefault(selected.Id).Supplied??"";
            var dialog=new ProfileDialog(selected?.ToProfile(),false,hopOnly:true,initialPassword:initial){Owner=this};if(dialog.ShowDialog()!=true)return;
            if(jump.Text.Trim().Length>0&&AppDialog.Show(this,"逐级配置将替换高级别名路径。继续？","跳板链",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;var hop=JumpServer.From(dialog.Result!);if(selected==null)detailed.Add(hop);else detailed[detailed.IndexOf(selected)]=hop;
            pendingHopCredentials[hop.Id]=(dialog.Result!,dialog.PasswordToSave,dialog.ClearSavedPassword,dialog.SuppliedPassword);jump.Clear();route.SelectedItem=hop;
        }
        var createHop=Button("添加一级…");createHop.Name="addInlineHop";createHop.Style=(Style)FindResource("PrimaryButton");createHop.Click+=(_,_)=>EditHop(null);hopActions.Children.Add(createHop);
        var editHop=Button("编辑此级…");editHop.Name="editInlineHop";editHop.Click+=(_,_)=>{if(route.SelectedItem is JumpServer selected)EditHop(selected);};hopActions.Children.Add(editHop);route.MouseDoubleClick+=(_,_)=>{if(route.SelectedItem is JumpServer selected)EditHop(selected);};
        var addHop=Button("从跳板机库添加");addHop.Name="addSavedHop";addHop.Click+=(_,_)=>{if(library.SelectedItem is ServerProfile selected&&detailed.Count<10&&detailed.All(hop=>hop.Id!=selected.Id)){if(jump.Text.Trim().Length>0&&AppDialog.Show(this,"逐级配置将替换高级别名路径。继续？","跳板链",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;detailed.Add(JumpServer.From(selected));jump.Clear();}};hopActions.Children.Add(addHop);
        var upHop=Button("上移");upHop.Name="moveHopUp";upHop.Click+=(_,_)=>{if(route.SelectedItem is JumpServer selected&&detailed.IndexOf(selected)>0)detailed.Move(detailed.IndexOf(selected),detailed.IndexOf(selected)-1);};hopActions.Children.Add(upHop);
        var downHop=Button("下移");downHop.Name="moveHopDown";downHop.Click+=(_,_)=>{if(route.SelectedItem is JumpServer selected&&detailed.IndexOf(selected)<detailed.Count-1)detailed.Move(detailed.IndexOf(selected),detailed.IndexOf(selected)+1);};hopActions.Children.Add(downHop);
        var removeHop=Button("移除");removeHop.Name="removeHop";removeHop.Click+=(_,_)=>{if(route.SelectedItem is JumpServer selected){detailed.Remove(selected);pendingHopCredentials.Remove(selected.Id);}};hopActions.Children.Add(removeHop);
        var manageHops=Button("跳板机管理…");manageHops.Click+=(_,_)=>{new JumpManagerWindow{Owner=this}.ShowDialog();library.ItemsSource=JumpLibrary.Load();};hopActions.Children.Add(manageHops);jumps.Children.Add(aliasEditor);
        var advanced=Section("SSH 配置与高级选项","未显式填写的连接参数由 Windows OpenSSH 解析，包括 Host、Include 和通配规则。",true);
        var network=Section("网络代理","SSH 代理与 Codex 代理独立。支持无认证 HTTP / SOCKS5；多级跳板时代理用于第一台跳板机。",true);var proxyMode=new ComboBox{ItemsSource=new[]{"不使用 SSH 代理","HTTP","SOCKS5"},SelectedIndex=(int)(original?.Proxy??SshNetworkProxy.None)};network.Children.Add(proxyMode);var proxyHost=Field(network,"代理地址",original?.ProxyHost??"127.0.0.1");var proxyPort=Field(network,"代理端口",original?.ProxyPort>0?original.ProxyPort.ToString():"");
        var forwardingSection=Section("端口转发","配置本地、远端或动态 SOCKS 监听；仅在新建连接时生效。",true);var forwards=new ForwardEditor(original?.Forwards??[]);forwardingSection.Children.Add(forwards);
        advanced.Children.Add(new TextBlock{Text="X11 转发",Margin=new Thickness(0,8,0,5)});var x11=new ComboBox{ItemsSource=new[]{"禁用","不受信任（-X）","受信任（-Y）"},SelectedIndex=(int)(original?.X11??X11Mode.Disabled)};advanced.Children.Add(x11);var display=Field(advanced,"X11 DISPLAY",original?.XDisplay??"localhost:0");advanced.Children.Add(new TextBlock{Text="需要另行安装 Windows X 服务器与兼容的 xauth；可用性取决于本机 OpenSSH 构建。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,10)});
        var config=Field(advanced,"配置文件（可选）",original?.ConfigFile??"","留空使用 "+SshTools.DefaultConfig);
        var configBrowse=Button("选择配置文件…");configBrowse.HorizontalAlignment=HorizontalAlignment.Left;advanced.Children.Add(configBrowse);
        configBrowse.Click+=(_,_)=>{var p=new OpenFileDialog{Title=L10n.T("选择 OpenSSH 配置"),Filter=L10n.T("SSH 配置|*.*")};if(p.ShowDialog(this)==true)config.Text=p.FileName;};
        var keep=new CheckBox{Content="保持连接（每 30 秒探测，连续 6 次失败后断开）",IsChecked=original?.KeepAlive??true};advanced.Children.Add(keep);
        var compression=new CheckBox{Content="SSH 压缩（未选定状态表示沿用配置）",IsThreeState=true,IsChecked=original?.Compression};advanced.Children.Add(compression);
        var debug=new CheckBox{Content="在终端显示 SSH 调试日志",IsChecked=original?.DebugLogging??false};advanced.Children.Add(debug);
        var timeout=Field(advanced,"连接超时（秒，可选）",original?.ConnectTimeout>0?original.ConnectTimeout.ToString():"","留空沿用 SSH 配置");
        advanced.Children.Add(new TextBlock{Text="会话日志",Margin=new Thickness(0,10,0,5)});var logPolicy=new ComboBox{ItemsSource=new[]{"跟随全局设置","始终保存","不保存"},SelectedIndex=(int)(original?.HistoryLogging??SessionLogging.FollowGlobal)};advanced.Children.Add(logPolicy);
        var look=Section("此连接的外观","配色与字体可覆盖全局设置；已打开的同一连接会同步更新外观。",true);var overrideColors=new CheckBox{Content="覆盖全局配色",IsChecked=original?.TabAppearance!=null};look.Children.Add(overrideColors);var tabPreset=new ComboBox{ItemsSource=TerminalAppearance.PresetNames,SelectedIndex=Array.IndexOf(TerminalAppearance.PresetIds,original?.TabAppearance?.Preset??"default")};look.Children.Add(tabPreset);var tabFg=Field(look,"前景文字 · #RRGGBB",original?.TabAppearance?.Foreground??"");var tabBg=Field(look,"背景 · #RRGGBB",original?.TabAppearance?.Background??"");var tabFont=Field(look,"字体（留空沿用全局）",original?.TabFontFamily??"");var tabSize=Field(look,"字号（留空沿用全局）",original?.TabFontSize>0?original.TabFontSize.ToString():"");
        name.Name="profileName";host.Name="profileHost";user.Name="profileUser";port.Name="profilePort";mode.Name="profileAuthentication";key.Name="profileKey";(hopConfig??config).Name="profileConfig";save.Name="saveProfile";cancel.Name="cancelProfile";check.Name="checkProfile";
        var error=new TextBlock{Foreground=Brushes.IndianRed,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)};error.SetResourceReference(TextBlock.ForegroundProperty,"WarningBrush");body.Children.Add(error);
        ServerProfile Read(){
            int Number(TextBox b){if(string.IsNullOrWhiteSpace(b.Text))return 0;if(!int.TryParse(b.Text,out int n))throw new ArgumentException("端口和超时必须是整数。");return n;}
            var jumpValue=string.Join(",",jump.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)).Replace(", ",",");
            var p=new ServerProfile{Id=original?.Id??Guid.NewGuid(),Favorite=original?.Favorite??false,LastUsed=original?.LastUsed,Name=name.Text.Trim(),Group=group.Text.Trim(),Host=host.Text.Trim(),User=user.Text.Trim(),Port=Number(port),KeyFile=key.Text.Trim(),JumpHost=jumpValue,ConfigFile=hopConfig?.Text.Trim()??config.Text.Trim(),Authentication=(AuthenticationMode)mode.SelectedIndex,KeepAlive=keep.IsChecked==true,Compression=compression.IsChecked,DebugLogging=debug.IsChecked==true,ConnectTimeout=Number(timeout)};
            p.DetailedJumps=new ValueList<JumpServer>(detailed);p.HistoryLogging=(SessionLogging)logPolicy.SelectedIndex;p.Proxy=(SshNetworkProxy)proxyMode.SelectedIndex;p.ProxyHost=proxyHost.Text.Trim();p.ProxyPort=Number(proxyPort);p.X11=(X11Mode)x11.SelectedIndex;p.XDisplay=display.Text.Trim();p.Forwards=forwards.Read();p.TabFontFamily=tabFont.Text.Trim();p.TabFontSize=Number(tabSize);p.TabAppearance=overrideColors.IsChecked==true?new TerminalAppearance{Preset=TerminalAppearance.PresetIds[Math.Max(0,tabPreset.SelectedIndex)],Foreground=tabFg.Text.Trim(),Background=tabBg.Text.Trim()}:null;p.Validate();return p;
        }
        void Finish(bool open){try{Result=Read();SuppliedPassword=mode.SelectedIndex!=2?password.Password:"";PasswordToSave=rememberPassword.IsChecked==true?SuppliedPassword:"";ClearSavedPassword=clearPassword.IsChecked==true;ConnectRequested=open;DialogResult=true;}catch(Exception ex){error.Text=ex.Message;scroll.ScrollToBottom();}}
        Closed+=(_,_)=>{password.Clear();if(Result==null)pendingHopCredentials.Clear();};
        save.Click+=(_,_)=>Finish(false);connect.Click+=(_,_)=>Finish(true);
        check.Click+=(_,_)=>{
            check.IsEnabled=false;
            try{new SshConnectionTestWindow(Read(),password.Password,startOnOpen:true,hopPasswords:pendingHopCredentials.Where(p=>p.Value.Supplied.Length>0).ToDictionary(p=>p.Key,p=>p.Value.Supplied)){Owner=this}.ShowDialog();}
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
        Title=L10n.T("导入 SSH 配置");Width=440;Height=500;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        var root=new DockPanel();Content=root;
        var label=new TextBlock{Text="选择要导入的 Host 别名；连接参数继续由 OpenSSH 读取。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(18)};DockPanel.SetDock(label,Dock.Top);root.Children.Add(label);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(18)};DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
        var cancel=new Button{Content="取消",IsCancel=true,Margin=new Thickness(0,0,8,0)};cancel.Click+=(_,_)=>Close();actions.Children.Add(cancel);
        var button=new Button{Content="导入所选别名",IsDefault=true,Style=(Style)FindResource("PrimaryButton")};actions.Children.Add(button);
        list.ItemsSource=aliases;list.SelectAll();root.Children.Add(list);button.Click+=(_,_)=>{if(list.SelectedItems.Count>0)DialogResult=true;};
    }
}
