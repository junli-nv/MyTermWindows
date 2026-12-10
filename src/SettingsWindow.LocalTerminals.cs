using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MyTerm.Windows;

public sealed partial class SettingsWindow
{
    private sealed class TerminalEditor
    {
        internal readonly TextBox Executable=new(),Arguments=new(){TextWrapping=TextWrapping.Wrap,MinHeight=44},WindowsDirectory=new(),LinuxDirectory=new(),Preview=new(){IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MinHeight=56};
        internal readonly CheckBox Custom=new(){Content="使用自定义启动参数"};
        internal LocalTerminalOptions Read()=>new(){Executable=Executable.Text.Trim(),UseCustomArguments=Custom.IsChecked==true,Arguments=Arguments.Text,WindowsDirectory=WindowsDirectory.Text.Trim(),LinuxDirectory=LinuxDirectory.Text.Trim()};
        internal void Load(LocalTerminalOptions value){Executable.Text=value.Executable;Arguments.Text=value.Arguments;WindowsDirectory.Text=value.WindowsDirectory;LinuxDirectory.Text=value.LinuxDirectory;Custom.IsChecked=value.UseCustomArguments;}
    }
    private readonly Dictionary<LocalShell,TerminalEditor> terminalEditors=[];
    private readonly TabControl terminalProfiles=new();
    private readonly TextBox cygwinRoot=new(),wslDistribution=new();
    private static readonly string[] terminalNames=["Windows PowerShell","CMD","PowerShell 7","Cygwin","WSL"];
    private static readonly string[] terminalIds=["windowsPowerShell","commandPrompt","powerShell7","cygwin","wsl"];
    private void BuildLocalTerminalSettings(StackPanel general)
    {
        general.Children.Add(new TextBlock{Text="本地终端配置",FontSize=16,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,20,0,4)});
        shell.ItemsSource=terminalNames;Named("localShell",shell);Field(general,"默认本地终端",shell);
        general.Children.Add(Note("上方选择默认打开的终端；下方各页分别保存配置，切换配置页不会更改默认终端。"));
        Named("localTerminalProfiles",terminalProfiles);general.Children.Add(terminalProfiles);
        foreach(var kind in Enum.GetValues<LocalShell>()){
            var editor=new TerminalEditor();terminalEditors.Add(kind,editor);string prefix=terminalIds[(int)kind];
            var panel=new StackPanel{Margin=new Thickness(12)};
            terminalProfiles.Items.Add(Named(prefix+"Profile",new TabItem{Header=terminalNames[(int)kind],Content=panel}));
            panel.Children.Add(Note(kind==LocalShell.Wsl?"WSL 的 Windows 工作目录与 Linux 内部起始目录是两个独立选项。":kind==LocalShell.Cygwin?"Cygwin 起始目录使用 Windows 路径；留空时由 Bash 登录配置进入 Cygwin 主目录。":"本页配置仅影响这一类终端，新开会话时生效。"));
            Field(panel,"程序路径（留空自动检测）",Named(prefix+"Executable",editor.Executable));
            var browseProgram=Named(prefix+"BrowseExecutable",new Button{Content="选择程序…",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,5,0,0)});panel.Children.Add(browseProgram);
            browseProgram.Click+=(_,_)=>{var picker=new OpenFileDialog{Title=L10n.T("选择终端程序"),Filter="Executable (*.exe)|*.exe|All files (*.*)|*.*"};if(picker.ShowDialog(this)==true)editor.Executable.Text=picker.FileName;};
            if(kind==LocalShell.Cygwin){
                Field(panel,"Cygwin 安装目录（留空自动检测）",Named("cygwinRoot",cygwinRoot));
                var actions=new WrapPanel();panel.Children.Add(actions);
                var detect=Named("detectCygwin",new Button{Content="检测 Cygwin",Margin=new Thickness(0,5,8,0)});var browse=Named("browseCygwin",new Button{Content="选择 Cygwin 目录…",Margin=new Thickness(0,5,0,0)});actions.Children.Add(detect);actions.Children.Add(browse);
                detect.Click+=(_,_)=>{cygwinRoot.Text=CygwinIntegration.ResolveRoot();error.Text=cygwinRoot.Text.Length==0?L10n.T("未检测到 Cygwin，请选择安装目录。"):"";};
                browse.Click+=(_,_)=>{var picker=new OpenFolderDialog{Title=L10n.T("选择 Cygwin 安装目录")};if(picker.ShowDialog(this)==true)cygwinRoot.Text=picker.FolderName;};
                panel.Children.Add(Note("安装目录用于自动定位 bin/bash.exe；自定义程序路径优先。不会启动外部 mintty。"));
            }
            if(kind==LocalShell.Wsl){
                Field(panel,"WSL 发行版（留空使用默认）",Named("wslDistribution",wslDistribution));
                var detect=Named("detectWsl",new Button{Content="检测 WSL 发行版",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,5,0,0)});panel.Children.Add(detect);
                detect.Click+=async(_,_)=>{detect.IsEnabled=false;try{var names=await WslIntegration.Distributions(LocalDraft(kind));error.Text=names.Length==0?L10n.T("未检测到可用 WSL 发行版，请先安装 WSL 和 Linux 发行版。"):string.Join(", ",names);}catch(Exception ex){error.Text=ex.Message;}finally{detect.IsEnabled=true;}};
                Field(panel,"Linux 内部起始目录（留空使用 Linux 主目录）",Named("wslLinuxDirectory",editor.LinuxDirectory));
                panel.Children.Add(Note("例如 /home/user、/tmp 或 WSL 支持的 Windows 目录；此项作为 --cd 参数，不是 Windows 进程工作目录。"));
            }
            Field(panel,kind==LocalShell.Cygwin?"Cygwin 起始目录（Windows 路径；留空进入 Cygwin 主目录）":"Windows 进程工作目录（留空使用 Windows 用户目录）",Named(kind==LocalShell.WindowsPowerShell?"localDirectory":prefix+"WindowsDirectory",editor.WindowsDirectory));
            var browseDirectory=Named(prefix+"BrowseDirectory",new Button{Content="选择目录…",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,5,0,0)});panel.Children.Add(browseDirectory);
            browseDirectory.Click+=(_,_)=>{var picker=new OpenFolderDialog{Title=L10n.T("选择本地终端起始目录")};if(picker.ShowDialog(this)==true)editor.WindowsDirectory.Text=picker.FolderName;};
            Named(prefix+"CustomArguments",editor.Custom);editor.Custom.Margin=new Thickness(0,14,0,0);panel.Children.Add(editor.Custom);
            Field(panel,"启动参数（单行）",Named(prefix+"Arguments",editor.Arguments));
            panel.Children.Add(Note("关闭自定义时使用自动参数；启用后按原文使用本页参数，完整替代自动参数，Windows 进程工作目录仍然生效。"));
            if(kind==LocalShell.Wsl)panel.Children.Add(Note("自定义 WSL 参数时不再追加发行版和 --cd；请在参数中自行指定。"));
            Field(panel,"实际启动命令预览",Named(prefix+"CommandPreview",editor.Preview));L10n.Exclude(editor.Preview);
            var test=Named(prefix+"TestTerminal",new Button{Content="测试启动",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,10,0,0)});panel.Children.Add(test);
            test.Click+=async(_,_)=>{test.IsEnabled=false;try{var draft=LocalDraft(kind);draft.Validate();if(kind==LocalShell.Wsl)await WslIntegration.EnsureAvailable(draft);new LocalTerminalTestWindow(draft){Owner=this}.ShowDialog();}catch(Exception ex){error.Text=ex.Message;}finally{test.IsEnabled=true;}};
            foreach(var field in new[]{editor.Executable,editor.Arguments,editor.WindowsDirectory,editor.LinuxDirectory})field.TextChanged+=(_,_)=>UpdateLocalTerminalPreviews();
            editor.Custom.Checked+=(_,_)=>UpdateLocalTerminalPreviews();editor.Custom.Unchecked+=(_,_)=>UpdateLocalTerminalPreviews();
        }
        shell.SelectionChanged+=(_,_)=>{if(shell.SelectedIndex>=0)terminalProfiles.SelectedIndex=shell.SelectedIndex;};
        cygwinRoot.TextChanged+=(_,_)=>UpdateLocalTerminalPreviews();wslDistribution.TextChanged+=(_,_)=>UpdateLocalTerminalPreviews();
    }
    private LocalTerminalProfiles ReadLocalTerminals()=>new(){WindowsPowerShell=terminalEditors[LocalShell.WindowsPowerShell].Read(),CommandPrompt=terminalEditors[LocalShell.CommandPrompt].Read(),PowerShell7=terminalEditors[LocalShell.PowerShell7].Read(),Cygwin=terminalEditors[LocalShell.Cygwin].Read(),Wsl=terminalEditors[LocalShell.Wsl].Read()};
    private AppSettings LocalDraft(LocalShell kind)=>SettingsStore.Current with{LocalShell=kind,LocalTerminals=ReadLocalTerminals(),CygwinRoot=cygwinRoot.Text.Trim(),WslDistribution=wslDistribution.Text.Trim()};
    private void LoadLocalTerminalDraft(AppSettings value){cygwinRoot.Text=value.CygwinRoot;wslDistribution.Text=value.WslDistribution;foreach(var pair in terminalEditors)pair.Value.Load(value.OptionsFor(pair.Key));shell.SelectedIndex=(int)value.LocalShell;terminalProfiles.SelectedIndex=(int)value.LocalShell;}
    private void UpdateLocalTerminalPreviews()
    {
        if(loadingDraft||terminalEditors.Count!=5)return;
        foreach(var pair in terminalEditors){var editor=pair.Value;editor.Arguments.IsEnabled=editor.Custom.IsChecked==true;if(pair.Key==LocalShell.Wsl){wslDistribution.IsEnabled=editor.LinuxDirectory.IsEnabled=editor.Custom.IsChecked!=true;}try{editor.Preview.Text=LocalDraft(pair.Key).ShellCommandPreview;}catch(Exception ex)when(ex is ArgumentException or IOException or NotSupportedException){editor.Preview.Text=ex.Message;}}
    }
}
