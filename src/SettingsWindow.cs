using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace MyTerm.Windows;
public sealed class SettingsWindow : Window
{
    private readonly ComboBox appTheme=new(),terminalTheme=new(),font=new(){IsEditable=true,IsTextSearchEnabled=true},cursor=new(),shell=new();
    private readonly CheckBox copyOnSelect=new(){Content="选中即复制"},middlePaste=new(){Content="中键粘贴（Shift+中键复制）"},clipboardKeys=new(){Content="Ctrl+Insert 复制 / Shift+Insert 粘贴"},ctrlShiftKeys=new(){Content="启用 Ctrl+Shift+C/V 复制粘贴"},windowsKeys=new(){Content="Windows 风格 Ctrl+C/V（Ctrl+Shift+C 中断）"},zoomKeys=new(){Content="Ctrl+加号 / 减号 / 0 缩放字号"},zoomMouse=new(){Content="Ctrl+滚轮缩放字号"},scrollbarVisible=new(){Content="显示右侧滚动条"},scrollOnInput=new(){Content="输入时滚动到底部"},closeOnExit=new(){Content="正常退出后自动关闭标签"};
    private readonly ComboBox rightClick=new(),scrollModifier=new(),language=new(){ItemsSource=new[]{"跟随系统","简体中文","English"}};
    private readonly TextBox size=new(),scrollback=new(),directory=new(),cygwinRoot=new(),wslDistribution=new();
    private readonly CheckBox blink=new(){Content="光标闪烁"},confirm=new(){Content="关闭仍在运行的会话前询问"};
    private readonly TextBlock error=new(){Foreground=Brushes.IndianRed,TextWrapping=TextWrapping.Wrap,MaxHeight=70};
    private readonly TextBlock sample=new(){Text="MyTerm > ssh production\n连接已建立 · 中文 / UTF-8\n$ echo Hello, Windows!\nHello, Windows!",LineHeight=25};
    private readonly Border preview=new(){Padding=new Thickness(18),CornerRadius=new CornerRadius(7),Margin=new Thickness(0,12,0,0)};
    private readonly ComboBox palette=new(){ItemsSource=TerminalAppearance.PresetNames},selectionMode=new(){ItemsSource=new[]{"拖动选择（原生）","单击选词","双击选词"}},alternateScroll=new(){ItemsSource=new[]{"标准滚动","快速滚动","按页翻动"}};
    private readonly CheckBox brightBold=new(){Content="粗体使用明亮 ANSI 颜色"},disableBell=new(){Content="禁用终端响铃"};
    private readonly TextBox foreground=new(),background=new(),cursorColor=new(),cursorTextColor=new(),selectionColor=new(),selectionTextColor=new(),ansiColors=new(){TextWrapping=TextWrapping.Wrap,MinHeight=70};
    private readonly HighlightEditor highlightEditor=new();
    private readonly CheckBox historyEnabled=new(){Content="全局默认：自动保存会话日志"},historyCompressed=new(){Content="使用 gzip 快速压缩（推荐）"};
    private readonly TextBox historyLines=new(),historyMemory=new(),historyFile=new(),historyTotal=new();
    private bool loadingDraft,applyingLanguage;
    public SettingsWindow()
    {
        NameScope.SetNameScope(this,new NameScope());
        Style=(Style)FindResource(typeof(Window));
        Title=L10n.T("MyTerm 设置");Width=900;Height=670;MinWidth=780;MinHeight=550;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SourceInitialized+=(_,_)=>UiTheme.ApplyTitleBar(this);
        var root=new DockPanel();Content=root;
        var heading=new StackPanel{Margin=new Thickness(25,20,25,14)};
        heading.Children.Add(new TextBlock{Text="设置",FontSize=23,FontWeight=FontWeights.SemiBold});
        heading.Children.Add(Note("让 MyTerm 按你的习惯工作。"));
        DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        var footer=new DockPanel{Margin=new Thickness(24,14,24,20)};
        var actions=new StackPanel{Orientation=Orientation.Horizontal};
        var cancel=Named("cancelSettings",new Button{Content="取消",IsCancel=true,MinWidth=78,Margin=new Thickness(0,0,9,0)});
        var save=Named("saveSettings",new Button{Content="保存设置",IsDefault=true,MinWidth=105,Style=(Style)FindResource("PrimaryButton")});
        actions.Children.Add(cancel);actions.Children.Add(save);DockPanel.SetDock(actions,Dock.Right);footer.Children.Add(actions);
        var reset=Named("restoreSettings",new Button{Content="恢复默认",HorizontalAlignment=HorizontalAlignment.Left,Style=(Style)FindResource("GhostButton")});
        footer.Children.Add(reset);DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        error.Margin=new Thickness(25,0,25,0);DockPanel.SetDock(error,Dock.Bottom);root.Children.Add(error);
        var grid=new Grid{Margin=new Thickness(16,0,24,0)};
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(145)});grid.ColumnDefinitions.Add(new ColumnDefinition());
        root.Children.Add(grid);
        var navigation=Named("settingsCategories",new ListBox{ItemsSource=new[]{"语言","主题与字体","输出着色","终端行为","光标与缓冲","按键","鼠标","窗口"},Margin=new Thickness(0,0,16,0)});
        grid.Children.Add(navigation);
        var host=new Grid();Grid.SetColumn(host,1);grid.Children.Add(host);
        var pages=new List<ScrollViewer>();
        StackPanel Page(string title,string description){
            var body=new StackPanel{Margin=new Thickness(3,0,10,5)};
            body.Children.Add(new TextBlock{Text=title,FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,3,0,5)});
            body.Children.Add(Note(description));
            var view=new ScrollViewer{Name="settingsPage_"+pages.Count,Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Visibility=Visibility.Collapsed};
            host.Children.Add(view);pages.Add(view);return body;
        }
        var appearance=Page("外观","应用主题与终端配色可分别设置，保存后立即生效。");
        appTheme.ItemsSource=new[]{"跟随 Windows 应用颜色","浅色","深色"};Named("appTheme",appTheme);
        terminalTheme.ItemsSource=new[]{"跟随应用主题","深色","浅色"};Named("terminalTheme",terminalTheme);
        Field(appearance,"应用主题",appTheme);Field(appearance,"终端配色",terminalTheme);
        Field(appearance,"配色预设",Named("terminalPalette",palette));palette.SelectionChanged+=(_,_)=>{foreach(var field in new[]{foreground,background,cursorColor,cursorTextColor,selectionColor,selectionTextColor,ansiColors})field.Clear();UpdatePreview();};
        appearance.Children.Add(Note("跟随 Windows 时以系统设置中的“应用模式”为准，系统模式与应用模式可以不同。"));
        var terminal=Page("文字","字体、光标与滚动缓冲会应用到已打开的终端，无需断开连接。");
        font.ItemsSource=Fonts.SystemFontFamilies.Select(f=>f.Source).Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToArray();Named("terminalFont",font);
        Field(appearance,"字体",font);Field(appearance,"字号（8–40）",Named("terminalSize",size));
        Field(terminal,"滚动缓冲（500–100,000 行）",Named("terminalScrollback",scrollback));
        terminal.Children.Add(Note("调小缓冲行数会丢弃最早的终端输出。"));
        scrollback.IsEnabled=NativeTerminalExtensions.Available;terminal.Children.Add(Note(NativeTerminalExtensions.Available?"原生回看最多保留 32,700 行；更大的旧配置值保留，实际行数同时受估算内存预算限制。":"原生终端目前由微软组件管理滚动缓冲，此项保留原值，暂不支持调整。"));
        cursor.ItemsSource=new[]{"方块","竖线","下划线"};Named("terminalCursor",cursor);Field(terminal,"光标形状",cursor);
        Named("cursorBlink",blink);terminal.Children.Add(blink);preview.Child=sample;appearance.Children.Add(preview);
        var customColors=new StackPanel();foreach(var field in new[]{("前景文字",foreground),("背景",background),("光标",cursorColor),("光标文字",cursorTextColor),("选择背景",selectionColor),("选择文字",selectionTextColor)}){Field(customColors,field.Item1+" · #RRGGBB",field.Item2);field.Item2.TextChanged+=(_,_)=>UpdatePreview();}Field(customColors,"ANSI 16 色（逗号分隔 #RRGGBB；留空使用预设）",ansiColors);customColors.Children.Add(brightBold);appearance.Children.Add(new Expander{Header="自定义颜色与 ANSI 色板",Content=customColors,Margin=new Thickness(0,14,0,0)});
        var keys=Page("按键","沿用 mintty 的剪贴板快捷键；也可切换为 Windows 风格。");
        foreach(var item in new[]{("clipboardKeys",clipboardKeys),("ctrlShiftKeys",ctrlShiftKeys),("windowsKeys",windowsKeys),("zoomKeys",zoomKeys)}){Named(item.Item1,item.Item2);keys.Children.Add(item.Item2);}
        keys.Children.Add(Note("默认 Ctrl+C 发送中断。启用 Windows 风格后，使用 Ctrl+Shift+C 发送中断。\nAlt+Enter 全屏 · Alt+F2 本地终端 · Ctrl+Tab 切换标签。"));
        var mouse=Page("鼠标","右键、自动复制和中键设置立即应用并保存。");
        foreach(var item in new[]{("copyOnSelect",copyOnSelect),("middlePaste",middlePaste),("zoomMouse",zoomMouse)}){Named(item.Item1,item.Item2);mouse.Children.Add(item.Item2);}

        zoomMouse.IsEnabled=false;zoomMouse.ToolTip=L10n.T("Windows 使用 Ctrl+加号、Ctrl+减号和 Ctrl+0 缩放字号。滚轮和触控板只滚动；旧鼠标缩放值保留但不生效。");
        mouse.Children.Add(Note("Windows 使用 Ctrl+加号、Ctrl+减号和 Ctrl+0 缩放字号。滚轮和触控板只滚动；旧鼠标缩放值保留但不生效。"));
        rightClick.ItemsSource=new[]{"菜单","粘贴","回车"};Named("rightClick",rightClick);Field(mouse,"右键操作",rightClick);
        mouse.Children.Add(Note("右键始终按所选动作执行一次；Shift+右键打开菜单。远端接管左键时，按住 Shift 可本地选择。"));
        var window=Page("窗口","设置滚动条、关闭确认与会话结束行为。");
        Named("showScrollbar",scrollbarVisible);window.Children.Add(scrollbarVisible);Named("closeOnExit",closeOnExit);window.Children.Add(closeOnExit);
        scrollModifier.ItemsSource=new[]{"Shift","Alt","Ctrl","关闭"};Named("scrollModifier",scrollModifier);Field(window,"滚动修饰键",scrollModifier);
        window.Children.Add(Note("配合方向键、PageUp / PageDown、Home / End 浏览历史输出。"));
        var general=Page("终端","本地 Shell 和起始目录用于新打开的本地终端。");
        Field(general,"文本选择方式",Named("terminalSelection",selectionMode));
        general.Children.Add(Note("单击选词：松开单击选中词或字符串，双击选中包含折行的完整逻辑行。双击选词：单击清除选区，首次双击选词，再次双击同一词选整行。拖动始终按字符选择；Alt+拖动为矩形。"));
        Field(general,"全屏终端滚动",Named("alternateScroll",alternateScroll));general.Children.Add(Note("快速模式为标准滚动的 4 倍，按页模式发送 Page Up / Page Down；普通 Shell 历史不变，内置 Codex 始终标准滚动。"));
        Named("disableBell",disableBell);general.Children.Add(disableBell);general.Children.Add(Note("选择、全屏滚动和响铃设置立即应用并保存。"));
        shell.ItemsSource=new[]{"Windows PowerShell","命令提示符（cmd）","PowerShell 7（需安装）","Cygwin Bash（需安装）","WSL（可选，需安装发行版）"};Named("localShell",shell);
        Field(general,"默认本地 Shell",shell);Field(general,"Cygwin 安装目录（留空自动检测）",Named("cygwinRoot",cygwinRoot));
        var cygwinActions=new WrapPanel();general.Children.Add(cygwinActions);Button findCygwin=new Button{Content="检测 Cygwin",Margin=new Thickness(0,4,8,8)},browseCygwin=new Button{Content="选择 Cygwin 目录…",Margin=new Thickness(0,4,0,8)};cygwinActions.Children.Add(findCygwin);cygwinActions.Children.Add(browseCygwin);findCygwin.Click+=(_,_)=>{cygwinRoot.Text=CygwinIntegration.ResolveRoot();error.Text=cygwinRoot.Text.Length>0?"":"未检测到 Cygwin，请选择安装目录。";};browseCygwin.Click+=(_,_)=>{var picker=new OpenFolderDialog{Title=L10n.T("选择 Cygwin 安装目录")};if(picker.ShowDialog(this)==true)cygwinRoot.Text=picker.FolderName;};general.Children.Add(Note("Cygwin 使用内嵌 Bash 登录终端；需自行安装，不会启动外部 mintty。"));
        Field(general,"起始目录（留空使用用户目录）",Named("localDirectory",directory));Field(general,"WSL 发行版（留空使用默认）",Named("wslDistribution",wslDistribution));var detectWsl=new Button{Content="检测 WSL 发行版",HorizontalAlignment=HorizontalAlignment.Left};general.Children.Add(detectWsl);detectWsl.Click+=async(_,_)=>{detectWsl.IsEnabled=false;try{var names=await WslIntegration.Distributions();error.Text=names.Length==0?L10n.T("未检测到可用 WSL 发行版，请先安装 WSL 和 Linux 发行版。"):string.Join(", ",names);}catch(Exception ex){error.Text=ex.Message;}finally{detectWsl.IsEnabled=true;}};general.Children.Add(Note("WSL 为可选功能，使用已安装的发行版；不会自动安装或修改系统默认发行版。"));
        var browse=new Button{Content="选择目录…",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,4,0,14)};
        general.Children.Add(browse);Named("confirmClose",confirm);window.Children.Add(confirm);Named("scrollOnInput",scrollOnInput);general.Children.Add(scrollOnInput);
        general.Children.Add(new TextBlock{Text="会话日志与历史",FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,22,0,10)});general.Children.Add(historyEnabled);general.Children.Add(historyCompressed);Field(general,"单会话最大行数",historyLines);Field(general,"历史内存预算（MiB；0 表示仅限制行数）",historyMemory);Field(general,"单文件上限（MiB）",historyFile);Field(general,"日志总容量（MiB）",historyTotal);general.Children.Add(Note("自动记录默认关闭。内存预算在终端间均分，是估算的回看内容限制，不是应用总内存上限。日志按未压缩数据轮转，总容量按磁盘实际大小清理旧记录。"));var openHistory=new Button{Content="管理会话日志…",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,12,0,0)};general.Children.Add(openHistory);openHistory.Click+=(_,_)=>new HistoryWindow{Owner=this}.ShowDialog();
        browse.Click+=(_,_)=>{var picker=new OpenFolderDialog{Title=L10n.T("选择本地终端起始目录")};if(picker.ShowDialog(this)==true)directory.Text=picker.FolderName;};
        window.Children.Add(new TextBlock{Text="应用设置",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,20,0,6)});
        window.Children.Add(new TextBox{Text=SettingsStore.FilePath,IsReadOnly=true,TextWrapping=TextWrapping.Wrap});
        window.Children.Add(Note("设置与 SSH 连接配置分开保存。密码和私钥内容不会写入应用设置。"));
        var openFolder=new Button{Content="打开配置目录",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,10,0,0)};window.Children.Add(openFolder);
        openFolder.Click+=(_,_)=>{try{Process.Start(new ProcessStartInfo(ProfileStore.DirectoryPath){UseShellExecute=true});}catch(Exception ex){error.Text=ex.Message;}};
        var languagePage=Page("语言 / Language","选择后立即切换并自动保存，无需点击保存设置。关闭或取消设置窗口也会保留语言选择。");Field(languagePage,"界面语言 / Interface language",Named("interfaceLanguage",language));
        var highlightingPage=Page("输出着色","配置关键词颜色，保持终端原文不变。");highlightingPage.Children.Add(Note(NativeTerminalExtensions.Available?"关键词着色由原生控件处理，不改写终端原文。":"当前原生组件未包含关键词着色扩展；已有规则保留。"));highlightEditor.IsEnabled=NativeTerminalExtensions.Available;highlightingPage.Children.Add(highlightEditor);
        foreach(var control in new Control[]{cursorTextColor,selectionTextColor}){control.IsEnabled=false;control.ToolTip=L10n.T("此高级选项尚未接入原生控件，旧值保留。原生拖动和双击选择正常可用。");}
        selectionMode.IsEnabled=alternateScroll.IsEnabled=disableBell.IsEnabled=NativeTerminalExtensions.Available;
        if(!NativeTerminalExtensions.Available)foreach(var control in new Control[]{selectionMode,alternateScroll,disableBell})control.ToolTip=L10n.T("当前原生组件不含鼠标行为扩展；已有设置保留。");
        brightBold.IsEnabled=NativeTerminalExtensions.Available;historyMemory.IsEnabled=NativeTerminalExtensions.Available;general.Children.Add(Note(NativeTerminalExtensions.Available?"回看预算按所有原生窗格均分，以每格 16 字节加每行 256 字节估算；不限制应用总内存。预算减少会丢弃最早的回看内容。":"原生终端暂不支持共享历史内存预算；日志的行数、文件和磁盘容量限制继续生效。"));
        appearance.Children.Add(Note("原生控件暂不支持调整选择文字色和光标文字色；相关旧值保留。"));
        int[] pageOrder=[6,0,7,5,1,2,3,4];navigation.SelectionChanged+=(_,_)=>{for(int i=0;i<pages.Count;i++)pages[i].Visibility=navigation.SelectedIndex>=0&&pageOrder[navigation.SelectedIndex]==i?Visibility.Visible:Visibility.Collapsed;};navigation.SelectedIndex=0;
        foreach(var c in new[]{appTheme,terminalTheme,font})c.SelectionChanged+=(_,_)=>UpdatePreview();
        size.TextChanged+=(_,_)=>UpdatePreview();font.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((_,_)=>UpdatePreview()));
        reset.Click+=(_,_)=>{LoadDraft(new(){Language=SettingsStore.Current.Language});error.Text="默认值已填入；保存后生效。语言保持当前选择。";};
        save.Click+=(_,_)=>{try{SettingsStore.Save(ReadDraft());DialogResult=true;}catch(Exception ex){error.Text=ex.Message;}};
        LoadDraft(SettingsStore.Current);error.Text=SettingsStore.LoadError??"";
        void ApplyMouse(){if(loadingDraft||applyingLanguage||rightClick.SelectedIndex<0||selectionMode.SelectedIndex<0||alternateScroll.SelectedIndex<0)return;try{SettingsStore.Save(SettingsStore.Current with{CopyOnSelect=copyOnSelect.IsChecked==true,MiddleClickPaste=middlePaste.IsChecked==true,ZoomMouse=zoomMouse.IsChecked==true,RightClick=(RightClickAction)rightClick.SelectedIndex,Selection=(TerminalSelection)selectionMode.SelectedIndex,AlternateScroll=(AlternateScroll)alternateScroll.SelectedIndex,DisableBell=disableBell.IsChecked==true});error.Text="";}catch(Exception ex){error.Text=ex.Message;}}
        foreach(var box in new[]{copyOnSelect,middlePaste,zoomMouse,disableBell}){box.Checked+=(_,_)=>ApplyMouse();box.Unchecked+=(_,_)=>ApplyMouse();}foreach(var box in new[]{rightClick,selectionMode,alternateScroll})box.SelectionChanged+=(_,_)=>ApplyMouse();
        language.SelectionChanged+=(_,_)=>{
            if(loadingDraft||applyingLanguage||language.SelectedIndex<0)return;
            var selected=(InterfaceLanguage)language.SelectedIndex;if(selected==SettingsStore.Current.Language)return;
            applyingLanguage=true;
            try{SettingsStore.Save(SettingsStore.Current with{Language=selected});error.Text="";}
            catch(Exception ex){language.SelectedIndex=(int)SettingsStore.Current.Language;error.Text=ex.Message;}
            finally{applyingLanguage=false;}
        };
    }
    private T Named<T>(string name,T control) where T:FrameworkElement{control.Name=name;RegisterName(name,control);return control;}
    private static TextBlock Note(string text){var block=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,6,0,9)};block.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");return block;}
    private static void Field(StackPanel parent,string label,Control control){parent.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,14,0,6)});control.HorizontalAlignment=HorizontalAlignment.Stretch;control.MinHeight=31;parent.Children.Add(control);}
    private void LoadDraft(AppSettings value)
    {
        loadingDraft=true;try{
        copyOnSelect.IsChecked=value.CopyOnSelect;middlePaste.IsChecked=value.MiddleClickPaste;rightClick.SelectedIndex=(int)value.RightClick;clipboardKeys.IsChecked=value.ClipboardShortcuts;ctrlShiftKeys.IsChecked=value.CtrlShiftShortcuts;windowsKeys.IsChecked=value.WindowsClipboardShortcuts;zoomKeys.IsChecked=value.ZoomShortcuts;zoomMouse.IsChecked=value.ZoomMouse;scrollbarVisible.IsChecked=value.ShowScrollbar;scrollOnInput.IsChecked=value.ScrollOnInput;scrollModifier.SelectedIndex=(int)value.ScrollModifier;closeOnExit.IsChecked=value.CloseOnExit;
        appTheme.SelectedIndex=(int)value.Theme;terminalTheme.SelectedIndex=(int)value.TerminalTheme;font.Text=value.FontFamily;size.Text=value.FontSize.ToString();scrollback.Text=value.Scrollback.ToString();
        language.SelectedIndex=(int)value.Language;
        palette.SelectedIndex=Array.IndexOf(TerminalAppearance.PresetIds,value.Appearance.Preset);foreground.Text=value.Appearance.Foreground;background.Text=value.Appearance.Background;cursorColor.Text=value.Appearance.Cursor;cursorTextColor.Text=value.Appearance.CursorText;selectionColor.Text=value.Appearance.Selection;selectionTextColor.Text=value.Appearance.SelectionText;ansiColors.Text=value.Appearance.AnsiColors;brightBold.IsChecked=value.Appearance.BrightBold;selectionMode.SelectedIndex=(int)value.Selection;alternateScroll.SelectedIndex=(int)value.AlternateScroll;disableBell.IsChecked=value.DisableBell;highlightEditor.Load(value.Highlighting);
        historyEnabled.IsChecked=value.History.Enabled;historyCompressed.IsChecked=value.History.Compressed;historyLines.Text=value.History.MaximumLines.ToString();historyMemory.Text=value.History.MemoryMiB.ToString();historyFile.Text=value.History.FileMiB.ToString();historyTotal.Text=value.History.TotalMiB.ToString();
        cursor.SelectedIndex=(int)value.CursorStyle;blink.IsChecked=value.CursorBlink;shell.SelectedIndex=(int)value.LocalShell;cygwinRoot.Text=value.CygwinRoot;wslDistribution.Text=value.WslDistribution;directory.Text=value.LocalDirectory;confirm.IsChecked=value.ConfirmClose;UpdatePreview();
        }finally{loadingDraft=false;}
    }
    private AppSettings ReadDraft()
    {
        if(!int.TryParse(size.Text,out int fontSize)||!int.TryParse(scrollback.Text,out int lines))throw new ArgumentException("字号与滚动缓冲必须是整数。");
        return SettingsStore.Current with{History=ReadHistory(),Appearance=ReadAppearance(),Highlighting=highlightEditor.Read(),Selection=(TerminalSelection)selectionMode.SelectedIndex,AlternateScroll=(AlternateScroll)alternateScroll.SelectedIndex,DisableBell=disableBell.IsChecked==true,Language=(InterfaceLanguage)language.SelectedIndex,CopyOnSelect=copyOnSelect.IsChecked==true,MiddleClickPaste=middlePaste.IsChecked==true,RightClick=(RightClickAction)rightClick.SelectedIndex,ClipboardShortcuts=clipboardKeys.IsChecked==true,CtrlShiftShortcuts=ctrlShiftKeys.IsChecked==true,WindowsClipboardShortcuts=windowsKeys.IsChecked==true,ZoomShortcuts=zoomKeys.IsChecked==true,ZoomMouse=zoomMouse.IsChecked==true,ShowScrollbar=scrollbarVisible.IsChecked==true,ScrollOnInput=scrollOnInput.IsChecked==true,ScrollModifier=(ScrollModifier)scrollModifier.SelectedIndex,CloseOnExit=closeOnExit.IsChecked==true,Theme=(AppTheme)appTheme.SelectedIndex,TerminalTheme=(TerminalTheme)terminalTheme.SelectedIndex,FontFamily=font.Text.Trim(),FontSize=fontSize,Scrollback=lines,CursorStyle=(TerminalCursor)cursor.SelectedIndex,CursorBlink=blink.IsChecked==true,LocalShell=(LocalShell)shell.SelectedIndex,LocalDirectory=directory.Text.Trim(),CygwinRoot=cygwinRoot.Text.Trim(),WslDistribution=wslDistribution.Text.Trim(),ConfirmClose=confirm.IsChecked==true};
    }
    private TerminalAppearance ReadAppearance(){var value=new TerminalAppearance{Preset=TerminalAppearance.PresetIds[Math.Max(0,palette.SelectedIndex)],Foreground=foreground.Text.Trim(),Background=background.Text.Trim(),Cursor=cursorColor.Text.Trim(),CursorText=cursorTextColor.Text.Trim(),Selection=selectionColor.Text.Trim(),SelectionText=selectionTextColor.Text.Trim(),AnsiColors=ansiColors.Text.Trim(),BrightBold=brightBold.IsChecked==true};value.Validate();return value;}
    private HistoryPreferences ReadHistory(){int Number(TextBox field)=>int.TryParse(field.Text,out int number)?number:throw new ArgumentException("历史限制必须是整数。");var value=new HistoryPreferences{Enabled=historyEnabled.IsChecked==true,Compressed=historyCompressed.IsChecked==true,MaximumLines=Number(historyLines),MemoryMiB=Number(historyMemory),FileMiB=Number(historyFile),TotalMiB=Number(historyTotal)};value.Validate();return value;}
    private void UpdatePreview()
    {
        try{
            bool dark=(TerminalTheme)terminalTheme.SelectedIndex switch{TerminalTheme.Dark=>true,TerminalTheme.Light=>false,_=>UiTheme.IsDark((AppTheme)appTheme.SelectedIndex)};
            var colors=ReadAppearance().Palette(dark);preview.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors["background"]));
            sample.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors["foreground"]));
            sample.FontFamily=new FontFamily(string.IsNullOrWhiteSpace(font.Text)?"Consolas":font.Text);
            if(int.TryParse(size.Text,out int n)&&n is >=8 and <=40)sample.FontSize=n;
        }catch(ArgumentException){}
    }
}
