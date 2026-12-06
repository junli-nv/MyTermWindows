using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace MyTerm.Windows;

internal sealed class CodexChatPane : DockPanel,IDisposable
{
    private readonly TextBox transcript=new(){IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderThickness=new Thickness(0),AcceptsReturn=true};
    private readonly TextBox prompt=new(){AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=74,MaxHeight=180,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Tag="询问 Codex… Ctrl+Enter 发送"};
    private readonly TextBlock status=new(){Text="就绪",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};
    private readonly Button send=new(){Content="发送"},stop=new(){Content="停止",IsEnabled=false},reset=new(){Content="新对话"};
    private CancellationTokenSource? request;
    private string? threadId,threadDirectory;
    private bool disposed;
    public bool Busy=>request!=null;
    public CodexChatPane(Action configure,Action openTerminal)
    {
        Margin=new Thickness(12);
        var top=new StackPanel();SetDock(top,Dock.Top);Children.Add(top);
        top.Children.Add(new TextBlock{Text="Codex",FontSize=19,FontWeight=FontWeights.SemiBold});
        top.Children.Add(new TextBlock{Text="只读对话 · 文件修改与授权在 Codex 终端完成",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,7,0,8)});
        var tools=new WrapPanel();top.Children.Add(tools);
        foreach(var entry in new[]{("配置与代理",configure),("打开终端",openTerminal)}){var button=new Button{Content=entry.Item1,Margin=new Thickness(0,0,6,6)};button.Click+=(_,_)=>entry.Item2();tools.Children.Add(button);}
        reset.Margin=new Thickness(0,0,0,6);reset.Click+=(_,_)=>{threadId=null;threadDirectory=null;transcript.Clear();status.Text="新对话";};tools.Children.Add(reset);
        var bottom=new StackPanel{Margin=new Thickness(0,12,0,0)};SetDock(bottom,Dock.Bottom);Children.Add(bottom);
        bottom.Children.Add(prompt);var buttons=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,0)};bottom.Children.Add(buttons);
        send.Margin=new Thickness(0,0,8,0);buttons.Children.Add(send);buttons.Children.Add(stop);bottom.Children.Add(status);
        Children.Add(transcript);
        send.Click+=async(_,_)=>await Send();stop.Click+=(_,_)=>request?.Cancel();
        prompt.PreviewKeyDown+=async(_,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;await Send();}};
    }
    private void Append(string text){transcript.AppendText(text+Environment.NewLine+Environment.NewLine);if(transcript.Text.Length>300000)transcript.Text="[较早显示内容已裁剪；Codex 会话历史仍保留]"+Environment.NewLine+transcript.Text[^240000..];transcript.ScrollToEnd();}
    private async Task Send()
    {
        var message=prompt.Text.Trim();if(disposed||Busy||message.Length==0)return;
        if(message.Length>65536){status.Text="单条消息最多 65,536 字符。";return;}
        request=new CancellationTokenSource();var token=request.Token;
        send.IsEnabled=reset.IsEnabled=false;stop.IsEnabled=true;
        bool started=false;
        Process? process=null;Task<string>? errors=null;
        try{
            var executable=CodexIntegration.ResolveExecutable();var directory=CodexIntegration.WorkingDirectory;
            if(!string.Equals(threadDirectory,directory,StringComparison.OrdinalIgnoreCase)){threadId=null;threadDirectory=directory;}
            using var environment=new CodexLaunchEnvironment(SettingsStore.Current,executable,directory);
            process=new Process{StartInfo=CodexIntegration.ChatStartInfo(executable,directory,threadId)};
            foreach(var pair in environment.Variables)process.StartInfo.Environment[pair.Key]=pair.Value;
            process.Start();started=true;Append("你："+message);prompt.Clear();status.Text="Codex 正在分析 · "+directory;
            using var cancel=token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){ }catch(System.ComponentModel.Win32Exception){ }});
            errors=ReadErrors(process.StandardError);
            await process.StandardInput.WriteAsync(message.AsMemory(),token);process.StandardInput.Close();
            bool answered=false;string? failure=null;
            while(await process.StandardOutput.ReadLineAsync(token) is string line){
                if(line.Length>1048576)throw new InvalidOperationException("Codex 返回的单条消息过大。");
                CodexEvent item;try{item=CodexIntegration.ParseEvent(line);}catch(JsonException){continue;}
                if(item.Type=="thread.started"&&Guid.TryParse(item.ThreadId,out _))threadId=item.ThreadId;
                else if(item.Type=="message"&&!string.IsNullOrEmpty(item.Text)){Append("Codex："+item.Text);answered=true;}
                else if(item.Type=="error")failure=item.Text;
            }
            await process.WaitForExitAsync(token);var detail=await errors;
            if(process.ExitCode!=0||failure!=null)throw new InvalidOperationException(failure??(detail.Length>0?detail:"Codex 退出码 "+process.ExitCode));
            if(!answered)throw new InvalidOperationException("Codex 未返回对话内容，请在终端检查登录、代理或 CLI 配置。");
            status.Text="完成 · "+directory;
        }catch(OperationCanceledException){status.Text="已停止";}
        catch(Exception ex){var detail=CodexProxy.SafeDiagnostic(ex.Message);status.Text="请求失败："+detail;if(started)Append("[请求失败，可重试] "+detail);}
        finally{
            if(process!=null){try{if(started&&!process.HasExited){process.Kill(true);await process.WaitForExitAsync();}}catch(InvalidOperationException){ }catch(System.ComponentModel.Win32Exception){ }process.Dispose();}
            if(errors!=null)try{await errors;}catch(System.IO.IOException){ }catch(ObjectDisposedException){ }
            request.Dispose();request=null;send.IsEnabled=reset.IsEnabled=true;stop.IsEnabled=false;
        }
    }
    private static async Task<string> ReadErrors(System.IO.StreamReader reader){var text=new StringBuilder();var buffer=new char[2048];int count;while((count=await reader.ReadAsync(buffer))>0){text.Append(buffer,0,count);if(text.Length>8192)text.Remove(0,text.Length-8192);}return text.ToString().Trim();}
    public void Dispose(){disposed=true;request?.Cancel();}
}
