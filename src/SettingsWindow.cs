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
    private readonly ComboBox rightClick=new(),scrollModifier=new();
    private readonly TextBox size=new(),scrollback=new(),directory=new();
    private readonly CheckBox blink=new(){Content="光标闪烁"},confirm=new(){Content="关闭仍在运行的会话前询问"};
    private readonly TextBlock error=new(){Foreground=Brushes.IndianRed,TextWrapping=TextWrapping.Wrap,MaxHeight=70};
    private readonly TextBlock sample=new(){Text="MyTerm > ssh production\n连接已建立 · 中文 / UTF-8\n$ echo Hello, Windows!\nHello, Windows!",LineHeight=25};
    private readonly Border preview=new(){Padding=new Thickness(18),CornerRadius=new CornerRadius(7),Margin=new Thickness(0,12,0,0)};
    public SettingsWindow()
    {
        NameScope.SetNameScope(this,new NameScope());
        Style=(Style)FindResource(typeof(Window));
        Title="MyTerm 设置";Width=900;Height=670;MinWidth=780;MinHeight=550;WindowStartupLocation=WindowStartupLocation.CenterOwner;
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
        var navigation=Named("settingsCategories",new ListBox{ItemsSource=new[]{"外观","文字","按键","鼠标","窗口","终端","关于"},Margin=new Thickness(0,0,16,0)});
        grid.Children.Add(navigation);
        var host=new Grid();Grid.SetColumn(host,1);grid.Children.Add(host);
        var pages=new List<ScrollViewer>();
        StackPanel Page(string title,string description){
            var body=new StackPanel{Margin=new Thickness(3,0,10,5)};
            body.Children.Add(new TextBlock{Text=title,FontSize=18,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,3,0,5)});
            body.Children.Add(Note(description));
            var view=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Visibility=Visibility.Collapsed};
            host.Children.Add(view);pages.Add(view);return body;
        }
        var appearance=Page("外观","应用主题与终端配色可分别设置，保存后立即生效。");
        appTheme.ItemsSource=new[]{"跟随 Windows","浅色","深色"};Named("appTheme",appTheme);
        terminalTheme.ItemsSource=new[]{"跟随应用主题","深色","浅色"};Named("terminalTheme",terminalTheme);
        Field(appearance,"应用主题",appTheme);Field(appearance,"终端配色",terminalTheme);
        appearance.Children.Add(Note("跟随 Windows 时，系统切换深浅色后 MyTerm 会同步更新。"));
        var terminal=Page("文字","字体、光标与滚动缓冲会应用到已打开的终端，无需断开连接。");
        font.ItemsSource=Fonts.SystemFontFamilies.Select(f=>f.Source).Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToArray();Named("terminalFont",font);
        Field(terminal,"字体",font);Field(terminal,"字号（8–40）",Named("terminalSize",size));
        Field(terminal,"滚动缓冲（500–100,000 行）",Named("terminalScrollback",scrollback));
        terminal.Children.Add(Note("调小缓冲行数会丢弃最早的终端输出。"));
        cursor.ItemsSource=new[]{"方块","竖线","下划线"};Named("terminalCursor",cursor);Field(terminal,"光标形状",cursor);
        Named("cursorBlink",blink);terminal.Children.Add(blink);preview.Child=sample;terminal.Children.Add(preview);
        var keys=Page("按键","沿用 mintty 的剪贴板快捷键；也可切换为 Windows 风格。");
        foreach(var item in new[]{("clipboardKeys",clipboardKeys),("ctrlShiftKeys",ctrlShiftKeys),("windowsKeys",windowsKeys),("zoomKeys",zoomKeys)}){Named(item.Item1,item.Item2);keys.Children.Add(item.Item2);}
        keys.Children.Add(Note("默认 Ctrl+C 发送中断。启用 Windows 风格后，使用 Ctrl+Shift+C 发送中断。\nAlt+Enter 全屏 · Alt+F2 本地终端 · Ctrl+Tab 切换标签。"));
        var mouse=Page("鼠标","拖动选择；Alt+拖动矩形选择；双击选择词；三击选择整行。");
        foreach(var item in new[]{("copyOnSelect",copyOnSelect),("middlePaste",middlePaste),("zoomMouse",zoomMouse)}){Named(item.Item1,item.Item2);mouse.Children.Add(item.Item2);}
        rightClick.ItemsSource=new[]{"菜单","粘贴","回车"};Named("rightClick",rightClick);Field(mouse,"右键操作",rightClick);
        mouse.Children.Add(Note("Vim / tmux 接管鼠标时，按住 Shift 使用终端自己的选择与菜单。"));
        var window=Page("窗口","设置滚动条、关闭确认与会话结束行为。");
        Named("showScrollbar",scrollbarVisible);window.Children.Add(scrollbarVisible);Named("closeOnExit",closeOnExit);window.Children.Add(closeOnExit);
        scrollModifier.ItemsSource=new[]{"Shift","Alt","Ctrl","关闭"};Named("scrollModifier",scrollModifier);Field(window,"滚动修饰键",scrollModifier);
        window.Children.Add(Note("配合方向键、PageUp / PageDown、Home / End 浏览历史输出。"));
        var general=Page("终端","本地 Shell 和起始目录用于新打开的本地终端。");
        shell.ItemsSource=new[]{"Windows PowerShell","命令提示符（cmd）","PowerShell 7（需安装）"};Named("localShell",shell);
        Field(general,"默认本地 Shell",shell);Field(general,"起始目录（留空使用用户目录）",Named("localDirectory",directory));
        var browse=new Button{Content="选择目录…",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,4,0,14)};
        general.Children.Add(browse);Named("confirmClose",confirm);window.Children.Add(confirm);Named("scrollOnInput",scrollOnInput);general.Children.Add(scrollOnInput);
        browse.Click+=(_,_)=>{var picker=new OpenFolderDialog{Title="选择本地终端起始目录"};if(picker.ShowDialog(this)==true)directory.Text=picker.FolderName;};
        var about=Page("关于","MyTerm for Windows");
        about.Children.Add(new Image{Source=new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/MyTerm.Windows;component/Assets/MyTerm.png")),Width=64,Height=64,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,18,0,12)});
        about.Children.Add(new TextBlock{Text="MyTerm Windows "+Assembly.GetExecutingAssembly().GetName().Version?.ToString(3),FontSize=17,FontWeight=FontWeights.SemiBold});
        about.Children.Add(Note("WPF · Windows OpenSSH · ConPTY\n与 macOS MyTerm 使用相同的原版图标。"));
        about.Children.Add(new TextBlock{Text="应用设置",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,20,0,6)});
        about.Children.Add(new TextBox{Text=SettingsStore.FilePath,IsReadOnly=true,TextWrapping=TextWrapping.Wrap});
        about.Children.Add(Note("设置与 SSH 连接配置分开保存。密码和私钥内容不会写入应用设置。"));
        var openFolder=new Button{Content="打开配置目录",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,10,0,0)};about.Children.Add(openFolder);
        openFolder.Click+=(_,_)=>{try{Process.Start(new ProcessStartInfo(ProfileStore.DirectoryPath){UseShellExecute=true});}catch(Exception ex){error.Text=ex.Message;}};
        navigation.SelectionChanged+=(_,_)=>{for(int i=0;i<pages.Count;i++)pages[i].Visibility=i==navigation.SelectedIndex?Visibility.Visible:Visibility.Collapsed;};navigation.SelectedIndex=0;
        foreach(var c in new[]{appTheme,terminalTheme,font})c.SelectionChanged+=(_,_)=>UpdatePreview();
        size.TextChanged+=(_,_)=>UpdatePreview();font.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler((_,_)=>UpdatePreview()));
        reset.Click+=(_,_)=>{LoadDraft(new());error.Text="默认值已填入；保存后生效。";};
        save.Click+=(_,_)=>{try{SettingsStore.Save(ReadDraft());DialogResult=true;}catch(Exception ex){error.Text=ex.Message;}};
        LoadDraft(SettingsStore.Current);error.Text=SettingsStore.LoadError??"";
    }
    private T Named<T>(string name,T control) where T:FrameworkElement{control.Name=name;RegisterName(name,control);return control;}
    private static TextBlock Note(string text){var block=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,6,0,9)};block.SetResourceReference(TextBlock.ForegroundProperty,"MutedBrush");return block;}
    private static void Field(StackPanel parent,string label,Control control){parent.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,14,0,6)});control.HorizontalAlignment=HorizontalAlignment.Stretch;control.MinHeight=31;parent.Children.Add(control);}
    private void LoadDraft(AppSettings value)
    {
        copyOnSelect.IsChecked=value.CopyOnSelect;middlePaste.IsChecked=value.MiddleClickPaste;rightClick.SelectedIndex=(int)value.RightClick;clipboardKeys.IsChecked=value.ClipboardShortcuts;ctrlShiftKeys.IsChecked=value.CtrlShiftShortcuts;windowsKeys.IsChecked=value.WindowsClipboardShortcuts;zoomKeys.IsChecked=value.ZoomShortcuts;zoomMouse.IsChecked=value.ZoomMouse;scrollbarVisible.IsChecked=value.ShowScrollbar;scrollOnInput.IsChecked=value.ScrollOnInput;scrollModifier.SelectedIndex=(int)value.ScrollModifier;closeOnExit.IsChecked=value.CloseOnExit;
        appTheme.SelectedIndex=(int)value.Theme;terminalTheme.SelectedIndex=(int)value.TerminalTheme;font.Text=value.FontFamily;size.Text=value.FontSize.ToString();scrollback.Text=value.Scrollback.ToString();
        cursor.SelectedIndex=(int)value.CursorStyle;blink.IsChecked=value.CursorBlink;shell.SelectedIndex=(int)value.LocalShell;directory.Text=value.LocalDirectory;confirm.IsChecked=value.ConfirmClose;UpdatePreview();
    }
    private AppSettings ReadDraft()
    {
        if(!int.TryParse(size.Text,out int fontSize)||!int.TryParse(scrollback.Text,out int lines))throw new ArgumentException("字号与滚动缓冲必须是整数。");
        return SettingsStore.Current with{CopyOnSelect=copyOnSelect.IsChecked==true,MiddleClickPaste=middlePaste.IsChecked==true,RightClick=(RightClickAction)rightClick.SelectedIndex,ClipboardShortcuts=clipboardKeys.IsChecked==true,CtrlShiftShortcuts=ctrlShiftKeys.IsChecked==true,WindowsClipboardShortcuts=windowsKeys.IsChecked==true,ZoomShortcuts=zoomKeys.IsChecked==true,ZoomMouse=zoomMouse.IsChecked==true,ShowScrollbar=scrollbarVisible.IsChecked==true,ScrollOnInput=scrollOnInput.IsChecked==true,ScrollModifier=(ScrollModifier)scrollModifier.SelectedIndex,CloseOnExit=closeOnExit.IsChecked==true,Theme=(AppTheme)appTheme.SelectedIndex,TerminalTheme=(TerminalTheme)terminalTheme.SelectedIndex,FontFamily=font.Text.Trim(),FontSize=fontSize,Scrollback=lines,CursorStyle=(TerminalCursor)cursor.SelectedIndex,CursorBlink=blink.IsChecked==true,LocalShell=(LocalShell)shell.SelectedIndex,LocalDirectory=directory.Text.Trim(),ConfirmClose=confirm.IsChecked==true};
    }
    private void UpdatePreview()
    {
        try{
            bool dark=(TerminalTheme)terminalTheme.SelectedIndex switch{TerminalTheme.Dark=>true,TerminalTheme.Light=>false,_=>UiTheme.IsDark((AppTheme)appTheme.SelectedIndex)};
            var colors=TerminalPalette.For(dark);preview.Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors["background"]));
            sample.Foreground=new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors["foreground"]));
            sample.FontFamily=new FontFamily(string.IsNullOrWhiteSpace(font.Text)?"Consolas":font.Text);
            if(int.TryParse(size.Text,out int n)&&n is >=8 and <=40)sample.FontSize=n;
        }catch(ArgumentException){}
    }
}
