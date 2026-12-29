using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace MyTerm.Windows;
public enum AppTheme { System, Light, Dark }
public enum TerminalTheme { FollowApplication, Dark, Light }
public enum LocalShell { WindowsPowerShell, CommandPrompt, PowerShell7, Cygwin, Wsl }
public enum TerminalCursor { Block, Bar, Underline }
public enum RightClickAction { Menu, Paste, Enter }
public enum ScrollModifier { Shift, Alt, Control, Off }
public enum CodexBarPresentation { Compact, Expanded, Hidden }
public enum CodexProxyMode { Inherited, Http, Socks5 }
public sealed record AppSettings
{
    public InterfaceLanguage Language {get;init;}=InterfaceLanguage.System;
    public AppTheme Theme {get;init;}=AppTheme.Dark;
    public TerminalTheme TerminalTheme {get;init;}=TerminalTheme.Dark;
    public string FontFamily {get;init;}="Lucida Console";
    public int FontSize {get;init;}=12;
    public int Scrollback {get;init;}=10000;
    public bool CursorBlink {get;init;}=true;
    public TerminalCursor CursorStyle {get;init;}=TerminalCursor.Block;
    public TerminalAppearance Appearance{get;init;}=new(){Preset="nord"};
    public HighlightPreferences Highlighting{get;init;}=new();
    public TerminalSelection Selection{get;init;}=TerminalSelection.SingleClickWord;
    public AlternateScroll AlternateScroll{get;init;}=AlternateScroll.Fast;
    public bool DisableBell{get;init;}=true;
    public HistoryPreferences History{get;init;}=new();
    public LocalShell LocalShell {get;init;}=LocalShell.WindowsPowerShell;
    public string LocalDirectory {get;init;}="";
    public string CygwinRoot {get;init;}="";
    public string WslDistribution {get;init;}="";
    public LocalTerminalProfiles? LocalTerminals {get;init;}
    public string CodexExecutable {get;init;}="";
    public string CodexDirectory {get;init;}="";
    public CodexProxyMode CodexProxyMode {get;init;}
    public string CodexProxyHost {get;init;}="127.0.0.1";
    public int CodexProxyPort {get;init;}
    public string CodexProxyUsername {get;init;}="";
    public string CodexProxyPasswordProtected {get;init;}="";
    public CodexBarPresentation CodexBarPresentation{get;init;}=CodexBarPresentation.Compact;
    public CodexExecutionPreferences CodexExecution{get;init;}=new();
    public CodexAgentSettings CodexAgents{get;init;}=new();
    public int CodexHistoryLines{get;init;}=2000;
    public int CodexHistoryBytes{get;init;}=262144;
    public string CodexConversationRoot{get;init;}="";
    public int CodexExecutionDefaultsVersion{get;init;}=1;
    public bool ConfirmClose {get;init;}=true;
    public bool CloseOnExit {get;init;}=false;
    public bool CopyOnSelect {get;init;}=true;
    public bool PreferLocalDragSelection {get;init;}
    public bool MiddleClickPaste {get;init;}=true;
    public RightClickAction RightClick {get;init;}=RightClickAction.Paste;
    public bool ClipboardShortcuts {get;init;}=true;
    public bool CtrlShiftShortcuts {get;init;}=false;
    public bool WindowsClipboardShortcuts {get;init;}=false;
    public bool ZoomShortcuts {get;init;}=true;
    public bool ZoomMouse {get;init;}=false;
    public bool ShowScrollbar {get;init;}=true;
    public bool ShowToolbar {get;init;}=false;
    public bool ScrollOnInput {get;init;}=true;
    public ScrollModifier ScrollModifier {get;init;}=ScrollModifier.Shift;
    public bool TerminalIsDark(bool appDark)=>TerminalTheme switch{TerminalTheme.Dark=>true,TerminalTheme.Light=>false,_=>appDark};
    public void Validate()
    {
        if(!Enum.IsDefined(CodexBarPresentation)||!Enum.IsDefined(Language)||!Enum.IsDefined(Theme)||!Enum.IsDefined(TerminalTheme)||!Enum.IsDefined(LocalShell)||!Enum.IsDefined(CursorStyle)||!Enum.IsDefined(RightClick)||!Enum.IsDefined(ScrollModifier))
            throw new ArgumentException("设置包含不支持的选项。");
        if(string.IsNullOrWhiteSpace(FontFamily)||FontFamily.Length>100||FontFamily.Any(char.IsControl))
            throw new ArgumentException("请选择有效的终端字体。");
        if(FontSize is <8 or >40)throw new ArgumentException("字号须为 8–40 的整数。");
        if(Scrollback is <500 or >100000)throw new ArgumentException("滚动缓冲须为 500–100,000 行。");
        if(LocalDirectory==null||LocalDirectory.Any(char.IsControl))throw new ArgumentException("起始目录无效。");
        if(CygwinRoot==null||CygwinRoot.Any(char.IsControl))throw new ArgumentException("Cygwin 安装路径无效。");
        if(WslDistribution==null||WslDistribution.Length>100||WslDistribution.Any(char.IsControl))throw new ArgumentException("WSL 发行版名称无效。");
        LocalTerminals?.Validate();
        if(CodexExecutable==null||CodexDirectory==null||CodexExecutable.Any(char.IsControl)||CodexDirectory.Any(char.IsControl))throw new ArgumentException("Codex 路径无效。");
        if(CodexConversationRoot==null||CodexConversationRoot.Any(char.IsControl)||CodexConversationRoot.Length>0&&!Path.IsPathFullyQualified(CodexConversationRoot))throw new ArgumentException("Codex 对话存储位置必须是有效的绝对路径。");
        if(CodexHistoryLines is <1 or >10000||CodexHistoryBytes is <1024 or >1048576)throw new ArgumentException("Codex 历史读取范围无效。");
        CodexProxy.Validate(this);if(CodexAgents==null)throw new ArgumentException("Agent 模板设置无效。");CodexAgents.Validate();
        if(CodexExecution==null)throw new ArgumentException("Codex 执行设置无效。");CodexExecution.Validate();
        if(Appearance==null||Highlighting==null||History==null||!Enum.IsDefined(Selection)||!Enum.IsDefined(AlternateScroll))throw new ArgumentException("终端设置无效。");Appearance.Validate();Highlighting.Validate();History.Validate();
        if(TerminalOptions.WindowsDirectory.Length>0&&!Directory.Exists(ServerProfile.ExpandPath(TerminalOptions.WindowsDirectory)))
            throw new ArgumentException("本地终端起始目录不存在。");
        if(!File.Exists(ShellPath))throw new ArgumentException(LocalShell==LocalShell.Cygwin?"未找到 Cygwin；请在设置中指定安装目录（包含 bin/bash.exe 和 bin/cygwin1.dll）。":"未找到所选 Shell；请先安装 PowerShell 7，或选择系统自带的 Shell。");
    }
    public LocalTerminalOptions OptionsFor(LocalShell shell)=>LocalTerminals?.For(shell)??new(){WindowsDirectory=LocalDirectory,LinuxDirectory=shell==LocalShell.Wsl&&LocalDirectory.Length>0?ServerProfile.ExpandPath(LocalDirectory):""};
    [JsonIgnore] public LocalTerminalOptions TerminalOptions=>OptionsFor(LocalShell);
    [JsonIgnore] public string WorkingDirectory=>TerminalOptions.WindowsDirectory.Length==0?Environment.GetFolderPath(Environment.SpecialFolder.UserProfile):ServerProfile.ExpandPath(TerminalOptions.WindowsDirectory);
    [JsonIgnore] public string ShellPath=>TerminalOptions.Executable.Length>0?ServerProfile.ExpandPath(TerminalOptions.Executable):LocalShell switch {
        LocalShell.CommandPrompt=>Path.Combine(Environment.SystemDirectory,"cmd.exe"),
        LocalShell.PowerShell7=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PowerShell","7","pwsh.exe"),
        LocalShell.Cygwin=>CygwinIntegration.Executable(CygwinRoot),
        LocalShell.Wsl=>WslIntegration.Executable,
        _=>Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe")
    };
    [JsonIgnore] public string[] ShellArguments=>TerminalOptions.UseCustomArguments?[]:LocalShell switch{LocalShell.CommandPrompt=>["/d"],LocalShell.Cygwin=>["--login","-i"],LocalShell.Wsl=>WslIntegration.Arguments(this),_=>["-NoLogo"]};
    [JsonIgnore] public string? RawShellArguments=>TerminalOptions.UseCustomArguments?TerminalOptions.Arguments:LocalShell==LocalShell.Wsl?WslIntegration.ArgumentText(ShellArguments):null;
    [JsonIgnore] public string ShellCommandPreview=>WindowsCommandLine.Quote(ShellPath)+(RawShellArguments is{} raw?(raw.Length>0?" "+raw:""):ShellArguments.Length>0?" "+string.Join(" ",ShellArguments.Select(WindowsCommandLine.Quote)):"");
}
public static class SettingsStore
{
    private static readonly JsonSerializerOptions json=new(){WriteIndented=true,Converters={new JsonStringEnumConverter(allowIntegerValues:false)}};
    public static AppSettings Current {get;private set;}=new();
    public static string FilePath {get;private set;}=Path.Combine(ProfileStore.DirectoryPath,"settings.json");
    public static string? LoadError {get;private set;}
    public static event Action? Changed;
    public static void Initialize(bool isolated=false)
    {
        LoadError=null;Current=new();
        FilePath=isolated?Path.Combine(AppContext.BaseDirectory,"smoke-settings","settings.json"):Path.Combine(ProfileStore.DirectoryPath,"settings.json");
        if(isolated)return;
        try{Current=LoadFrom(FilePath);}catch(Exception ex){LoadError="设置读取失败，已暂用默认设置；原文件保留。"+Environment.NewLine+ex.Message;}
    }
    public static AppSettings LoadFrom(string path)
    {
        if(!File.Exists(path))return new();
        if(new FileInfo(path).Length>65536)throw new InvalidDataException("设置文件过大。");
        var text=File.ReadAllText(path,Encoding.UTF8);
        var value=JsonSerializer.Deserialize<AppSettings>(text,json)??throw new InvalidDataException("设置文件为空。");
        using var document=JsonDocument.Parse(text);
        if(!document.RootElement.TryGetProperty(nameof(AppSettings.CodexExecutionDefaultsVersion),out _)&&value.CodexExecution==new CodexExecutionPreferences{Minutes=15,Commands=20,CommandBytes=4096,TimeoutSeconds=60,OutputMiB=1})
            value=value with{CodexExecution=new()};
        value.Validate();return value;
    }
    public static void SaveTo(AppSettings value,string path)
    {
        value.Validate();var data=JsonSerializer.SerializeToUtf8Bytes(value,json);if(data.Length>65536)throw new InvalidDataException("设置文件过大。");var full=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var temp=full+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(temp,data);AtomicFileCommit.Replace(temp,full);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static void Save(AppSettings value)
    {
        SaveTo(value,FilePath);Current=value;LoadError=null;Changed?.Invoke();
    }
}
public static class TerminalPalette
{
    public static Dictionary<string,string> For(bool dark)=>dark?new(){
        ["background"]="#000000",["foreground"]="#BFBFBF",["cursor"]="#BFBFBF",["selectionBackground"]="#334D70",
        ["black"]="#000000",["red"]="#BF0000",["green"]="#00BF00",["yellow"]="#BFBF00",
        ["blue"]="#0000BF",["magenta"]="#BF00BF",["cyan"]="#00BFBF",["white"]="#BFBFBF"
    }:new(){
        ["background"]="#FAFAFC",["foreground"]="#252529",["cursor"]="#007AFF",["selectionBackground"]="#C7DDFA",
        ["black"]="#252529",["red"]="#B42318",["green"]="#187340",["yellow"]="#946200",
        ["blue"]="#155CC4",["magenta"]="#8540A6",["cyan"]="#087D8B",["white"]="#D8DBE2"
    };
}
