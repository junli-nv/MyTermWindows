using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace MyTerm.Windows;

internal sealed class CodexConnectionWindow : Window
{
    private readonly TextBox executable=new(),directory=new(),host=new(),port=new(),username=new();
    private readonly RevealablePasswordBox password=new(){MinHeight=33,Padding=new Thickness(8,5,8,5)};
    private readonly ComboBox mode=new(){ItemsSource=new[]{"继承启动环境","HTTP 代理","SOCKS5 代理"}};
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap},loginStatus=new(){Name="codexLoginStatus",TextWrapping=TextWrapping.Wrap},proxyStatus=new(){Name="codexProxyStatus",TextWrapping=TextWrapping.Wrap};
    private readonly CancellationTokenSource lifetime=new();
    private readonly ListBox navigation=new(){ItemsSource=new[]{"Codex 配置","SSH 会话接入","本地工作"},Margin=new Thickness(12,20,12,12)};
    private readonly List<ScrollViewer> pages=[];
    private bool clearPassword;
    private readonly ComboBox approvalMode=new(){ItemsSource=new[]{"每条命令确认","本会话始终允许"}};
    private readonly TextBox historyLines=new(),historyBytes=new();
    private readonly TextBox grantMinutes=new(),grantCommands=new(),commandBytes=new(),commandTimeout=new(),commandOutput=new();
    public CodexConnectionWindow(Func<string,bool> launch,Func<IReadOnlyList<CodexSshTarget>>? targets=null,Func<Guid,bool,bool,Task<bool>>? launchSsh=null,Guid? initialTarget=null,Func<Window,CancellationToken,Task<bool>>? ensureLogin=null)
    {
        Title=L10n.T("Codex 接入");Width=960;Height=730;MinHeight=620;MinWidth=860;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        NameScope.SetNameScope(this,new NameScope());navigation.Name="codexCategories";RegisterName("codexCategories",navigation);
        var root=new Grid();root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(190)});root.ColumnDefinitions.Add(new ColumnDefinition());Content=root;
        var rail=new Border{Child=navigation,BorderThickness=new Thickness(0,0,1,0)};rail.SetResourceReference(Border.BackgroundProperty,"PanelBrush");rail.SetResourceReference(Border.BorderBrushProperty,"BorderBrush");root.Children.Add(rail);
        var right=new DockPanel{Margin=new Thickness(28,22,28,22)};Grid.SetColumn(right,1);root.Children.Add(right);
        var footer=new StackPanel{Margin=new Thickness(0,16,0,0)};DockPanel.SetDock(footer,Dock.Bottom);right.Children.Add(footer);
        var divider=new Border{Height=1,Margin=new Thickness(0,0,0,12)};divider.SetResourceReference(Border.BackgroundProperty,"BorderBrush");footer.Children.Add(divider);
        status.Margin=new Thickness(0,0,0,10);footer.Children.Add(status);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};footer.Children.Add(actions);
        var save=Button("保存配置",()=>{if(Save())status.Text="设置已保存。";});save.Name="saveCodexSettings";save.IsDefault=true;actions.Children.Add(save);
        var startSsh=Button("启动 Codex 标签",()=>{},true);startSsh.Name="startCodexSsh";startSsh.Margin=new Thickness(8,0,0,0);startSsh.Visibility=Visibility.Collapsed;actions.Children.Add(startSsh);
        var close=Button("关闭窗口",Close);close.Name="closeCodexSettings";close.IsCancel=true;close.Margin=new Thickness(8,0,0,0);actions.Children.Add(close);
        var pageHost=new Grid();right.Children.Add(pageHost);
        StackPanel Page(string title,string description){var body=new StackPanel{Margin=new Thickness(0,0,12,8)};body.Children.Add(new TextBlock{Text=title,FontSize=24,FontWeight=FontWeights.SemiBold});body.Children.Add(Note(description));var scroll=new ScrollViewer{Name="codexPage_"+pages.Count,Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Visibility=Visibility.Collapsed};pages.Add(scroll);pageHost.Children.Add(scroll);return body;}
        var configuration=Page("Codex 配置","管理本机 Codex CLI、账号与专用网络代理。");
        var cli=Card(configuration,"Codex CLI");var executableRow=new DockPanel();var browse=Button("选择…",()=>{var picker=new OpenFileDialog{Filter=L10n.T("Codex CLI|codex.exe|可执行文件|*.exe")};if(picker.ShowDialog(this)==true)executable.Text=picker.FileName;});browse.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(browse,Dock.Right);executableRow.Children.Add(browse);executableRow.Children.Add(executable);cli.Children.Add(executableRow);cli.Children.Add(Note("可执行文件路径；留空时自动检测本机安装。"));
        var proxy=Card(configuration,"Codex CLI 与代理");Field(proxy,"代理方式",mode);
        var proxyFields=new StackPanel();proxy.Children.Add(proxyFields);var hostRow=new Grid();hostRow.ColumnDefinitions.Add(new ColumnDefinition());hostRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(130)});var hostField=new StackPanel{Margin=new Thickness(0,0,12,0)};Field(hostField,"代理地址",host);hostRow.Children.Add(hostField);var portField=new StackPanel();Field(portField,"端口",port);Grid.SetColumn(portField,1);hostRow.Children.Add(portField);proxyFields.Children.Add(hostRow);
        var credentials=new Grid();credentials.ColumnDefinitions.Add(new ColumnDefinition());credentials.ColumnDefinitions.Add(new ColumnDefinition());var userField=new StackPanel{Margin=new Thickness(0,0,12,0)};Field(userField,"代理用户名（可选）",username);credentials.Children.Add(userField);var passwordField=new StackPanel();Field(passwordField,"密码（留空沿用）",password);Grid.SetColumn(passwordField,1);credentials.Children.Add(passwordField);proxyFields.Children.Add(credentials);
        var proxyActions=new WrapPanel{Margin=new Thickness(0,12,0,0)};proxyFields.Children.Add(proxyActions);proxy.Children.Add(proxyStatus);var test=Button("测试 HTTPS 连接",()=>{});proxyActions.Children.Add(test);test.Click+=async(_,_)=>{test.IsEnabled=false;try{proxyStatus.Text="正在测试代理 HTTPS 连接…";await CodexProxy.TestHttps(ReadDraft(),lifetime.Token);proxyStatus.Text="HTTPS 连接成功；登录和模型请求请在 Codex 标签验证。";}catch(Exception ex){proxyStatus.Text=CodexProxy.SafeDiagnostic(ex.Message);}finally{test.IsEnabled=true;}};var clear=Button("清除密码",()=>{clearPassword=true;password.Clear();status.Text="保存连接设置后清除代理密码。";});clear.Margin=new Thickness(8,0,0,0);proxyActions.Children.Add(clear);
        proxy.Children.Add(Note("专用代理仅作用于 MyTerm 启动的 Codex，与 SSH 代理独立。自定义代理不主动回退直连。SOCKS5 经本机认证转接，域名由上游解析。"));mode.SelectionChanged+=(_,_)=>proxyFields.Visibility=mode.SelectedIndex==0?Visibility.Collapsed:Visibility.Visible;
        var interfaceCard=Card(configuration,"SSH MCP 接口");
        var interfaceStatus=new TextBlock{Name="codexInterfaceStatus",TextWrapping=TextWrapping.Wrap};interfaceCard.Children.Add(interfaceStatus);
        var checkInterface=Button("检查 SSH MCP 接口",()=>_ = CheckInterface());checkInterface.Name="checkCodexMcp";interfaceCard.Children.Add(checkInterface);
        async Task CheckInterface(){try{interfaceStatus.Text=L10n.T("正在检查本机 MCP 接口…");var health=await CodexServices.CheckInterface(lifetime.Token);interfaceStatus.Text=health.Stage+" · "+L10n.T(health.Message)+" · "+health.CheckedAt.ToLocalTime().ToString("G");}catch(Exception ex){interfaceStatus.Text=ex.Message;}}
        var external=Card(configuration,"外部 Codex／IDE（可选）");var externalStatus=new TextBlock{Name="codexRegistrationStatus",TextWrapping=TextWrapping.Wrap};external.Children.Add(externalStatus);
        var registerExternal=Button("配置外部 Codex 的 MyTerm MCP",()=>_ = Registration(true));registerExternal.Name="registerExternalMcp";external.Children.Add(registerExternal);var refreshExternal=Button("刷新注册状态",()=>_ = Registration(false));refreshExternal.Name="refreshExternalMcp";external.Children.Add(refreshExternal);
        external.Children.Add(Note("内部标签自动配置 MCP；外部客户端须重新加载工具，只能读取明确接入的 SSH，不能借用内部执行授权。"));
        async Task Registration(bool register){try{if(Save())externalStatus.Text=await CodexServices.Registration(register,lifetime.Token);}catch(Exception ex){externalStatus.Text=CodexProxy.SafeDiagnostic(ex.Message);}}
        var account=Card(configuration,"Codex 账号");var accountActions=new WrapPanel();account.Children.Add(accountActions);account.Children.Add(loginStatus);accountActions.Children.Add(Button("登录 / 重新登录",()=>{if(Save()&&launch("login"))Close();}));var check=Button("检查登录状态",()=>{});check.Name="checkCodexLogin";check.Margin=new Thickness(8,0,0,0);accountActions.Children.Add(check);check.Click+=async(_,_)=>{check.IsEnabled=false;try{await CheckLogin();}catch(Exception ex){status.Text=ex.Message;}finally{check.IsEnabled=true;}};account.Children.Add(Note("登录信息由 Codex 保存在本机；登录不会向 Codex 开放任何 SSH 会话。"));
        var ssh=Page("SSH 会话接入","选择已打开的 SSH 标签交给 Codex，权限仅对本次关联有效。");
        var binding=Card(ssh,"SSH 会话分析");var target=new ComboBox{MinHeight=34,Name="codexSshTarget"};Field(binding,"关联的 SSH 会话",target);
        void RefreshTargets(){Guid? selected=(target.SelectedItem as CodexSshTarget)?.Id??initialTarget;target.ItemsSource=targets?.Invoke()??[];target.SelectedItem=target.Items.OfType<CodexSshTarget>().FirstOrDefault(t=>t.Id==selected);if(target.SelectedIndex<0&&target.Items.Count>0)target.SelectedIndex=0;}
        var refresh=Button("刷新会话列表",RefreshTargets);binding.Children.Add(refresh);
        var history=new CheckBox{Content="允许回溯当前终端已保留的历史输出",Margin=new Thickness(0,16,0,6)};binding.Children.Add(history);
        var execute=new CheckBox{Content="允许执行 SSH 命令",IsChecked=true};binding.Children.Add(execute);
        binding.Children.Add(Note("执行额度与时限在下方配置，审批方式可在下方设置。独立通道不共享终端目录、环境变量或 tmux 状态；关闭对应 SSH 或 Codex 标签会撤销该接入权限。"));
        startSsh.Click+=async(_,_)=>{if(target.SelectedItem is not CodexSshTarget selected){status.Text="请先打开并选择一个 SSH 标签。";return;}if(!Save()||launchSsh==null)return;startSsh.IsEnabled=false;try{if(ensureLogin!=null&&!await ensureLogin(this,lifetime.Token))return;if(await launchSsh(selected.Id,history.IsChecked==true,execute.IsChecked==true))Close();}catch(Exception ex){status.Text=ex.Message;}finally{startSsh.IsEnabled=true;}};
        var executionLimits=Card(ssh,"执行授权配置");executionLimits.Children.Add(Button("实时调整已接入会话…",()=>{if(Owner is MainWindow main){main.OpenCodexExecution(this);LoadExecution(SettingsStore.Current.CodexExecution);}}));
        var limitsGrid=new Grid();limitsGrid.ColumnDefinitions.Add(new ColumnDefinition());limitsGrid.ColumnDefinitions.Add(new ColumnDefinition());executionLimits.Children.Add(limitsGrid);
        int index=0;foreach(var item in new[]{("授权时长（分钟）",grantMinutes),("每次授权命令额度",grantCommands),("单条执行超时（秒）",commandTimeout),("单条输出容量（MiB）",commandOutput),("单条命令长度（UTF-8 字节）",commandBytes)}){int row=index/2,col=index%2;if(col==0)limitsGrid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});var panel=new StackPanel{Margin=new Thickness(0,0,col==0?12:0,6)};Field(panel,item.Item1,item.Item2);Grid.SetRow(panel,row);Grid.SetColumn(panel,col);limitsGrid.Children.Add(panel);index++;}
        Field(executionLimits,"命令审批",approvalMode);Field(executionLimits,"历史回看行数（1–10000）",historyLines);Field(executionLimits,"历史回看容量（字节，1024–1048576）",historyBytes);
        executionLimits.Children.Add(Note("这里的设置用于首次接入。已接入会话请打开“执行授权”，续期会应用设置并重置已用次数。"));
        var sharing=Card(ssh,"访问控制");sharing.Children.Add(Note("只开放上面选择的 SSH 标签，不提供密码或私钥访问。已有输出仅在勾选历史回溯后开放。启动 Codex 后先核对当前 SSH 目标，再开始任务。"));
        var local=Page("本地工作","复用 Codex 配置中的登录和代理，直接启动独立的本地 Codex。");var workspace=Card(local,"工作目录");Field(workspace,"项目目录（留空使用本地终端起始目录）",directory);workspace.Children.Add(Button("选择目录…",()=>{var picker=new OpenFolderDialog();if(picker.ShowDialog(this)==true)directory.Text=picker.FolderName;}));workspace.Children.Add(Note("本地文件修改使用 Codex 自身的 workspace-write 沙盒和 on-request 审批。不需要关联 SSH 标签。"));var localActions=new WrapPanel{Margin=new Thickness(0,10,0,0)};workspace.Children.Add(localActions);localActions.Children.Add(Button("启动本地 Codex",()=>_ = StartLocal("new"),true));var resume=Button("恢复已有对话",()=>_ = StartLocal("resume"));resume.Margin=new Thickness(8,0,0,0);localActions.Children.Add(resume);
        async Task StartLocal(string action){try{if(Save()&&(ensureLogin==null||await ensureLogin(this,lifetime.Token))&&launch(action))Close();}catch(Exception ex){status.Text=CodexProxy.SafeDiagnostic(ex.Message);}}
        target.SelectionChanged+=(_,_)=>startSsh.IsEnabled=target.SelectedItem is CodexSshTarget&&launchSsh!=null;
        navigation.SelectionChanged+=(_,_)=>{startSsh.Visibility=navigation.SelectedIndex==1?Visibility.Visible:Visibility.Collapsed;for(int i=0;i<pages.Count;i++)pages[i].Visibility=i==navigation.SelectedIndex?Visibility.Visible:Visibility.Collapsed;};navigation.SelectedIndex=0;
        RefreshTargets();if(initialTarget!=null&&target.Items.OfType<CodexSshTarget>().Any(t=>t.Id==initialTarget))navigation.SelectedIndex=1;
        executable.TextChanged+=(_,_)=>{loginStatus.Text="CLI 路径已更改，请重新检查登录。";interfaceStatus.Text="CLI 路径已更改，请重新检查 MCP 接口。";};
        foreach(var field in new[]{host,port,username})field.TextChanged+=(_,_)=>proxyStatus.Text="代理设置已更改，请重新测试。";
        var settings=SettingsStore.Current;executable.Text=settings.CodexExecutable;directory.Text=settings.CodexDirectory;host.Text=settings.CodexProxyHost;port.Text=settings.CodexProxyPort==0?"":settings.CodexProxyPort.ToString();username.Text=settings.CodexProxyUsername;mode.SelectedIndex=(int)settings.CodexProxyMode;
        LoadExecution(settings.CodexExecution);historyLines.Text=settings.CodexHistoryLines.ToString();historyBytes.Text=settings.CodexHistoryBytes.ToString();
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);Closed+=(_,_)=>{lifetime.Cancel();password.Clear();};
    }
    private void LoadExecution(CodexExecutionPreferences value){approvalMode.SelectedIndex=value.AlwaysAllow?1:0;grantMinutes.Text=value.Minutes.ToString();grantCommands.Text=value.Commands.ToString();commandBytes.Text=value.CommandBytes.ToString();commandTimeout.Text=value.TimeoutSeconds.ToString();commandOutput.Text=value.OutputMiB.ToString();}
    private static StackPanel Card(Panel parent,string title){var content=new StackPanel();content.Children.Add(new TextBlock{Text=title,FontSize=15,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,10)});var card=new Border{Child=content,Padding=new Thickness(18),Margin=new Thickness(0,14,0,0),CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1)};card.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");card.SetResourceReference(Border.BorderBrushProperty,"BorderBrush");parent.Children.Add(card);return content;}
    private static TextBlock Note(string text){var block=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,8,0,2)};block.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");return block;}
    private static void Field(Panel parent,string label,Control control){parent.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,8,0,5)});parent.Children.Add(control);}
    private Button Button(string text,Action action,bool primary=false){var button=new Button{Content=text,HorizontalAlignment=HorizontalAlignment.Left,MinHeight=33};if(primary)button.Style=(Style)FindResource("PrimaryButton");button.Click+=(_,_)=>{try{action();}catch(Exception ex){status.Text=ex.Message;}};return button;}
    private AppSettings ReadDraft(){int.TryParse(port.Text,out var number);int Number(TextBox field)=>int.TryParse(field.Text,out int result)?result:throw new ArgumentException("执行限制必须是整数。");var current=SettingsStore.Current;var encrypted=password.Password.Length>0?CodexProxy.Protect(password.Password):clearPassword?"":current.CodexProxyPasswordProtected;var value=current with{CodexExecutable=executable.Text.Trim(),CodexDirectory=directory.Text.Trim(),CodexProxyMode=(CodexProxyMode)mode.SelectedIndex,CodexProxyHost=host.Text.Trim(),CodexProxyPort=number,CodexProxyUsername=username.Text,CodexProxyPasswordProtected=encrypted,CodexHistoryLines=Number(historyLines),CodexHistoryBytes=Number(historyBytes),CodexExecution=new(){AlwaysAllow=approvalMode.SelectedIndex==1,Minutes=Number(grantMinutes),Commands=Number(grantCommands),CommandBytes=Number(commandBytes),TimeoutSeconds=Number(commandTimeout),OutputMiB=Number(commandOutput)}};value.Validate();return value;}
    private bool Save(){try{var draft=ReadDraft();SettingsStore.Save(draft);password.Clear();clearPassword=false;status.Text="已保存，新启动的 Codex 标签生效。";return true;}catch(Exception ex){status.Text=ex.Message;return false;}}
    private async Task CheckLogin(){if(!Save())return;loginStatus.Text=await CodexServices.LoggedIn(lifetime.Token)?"已检测到本地登录凭据。":"未找到可用登录信息，请登录 Codex。";}
}
