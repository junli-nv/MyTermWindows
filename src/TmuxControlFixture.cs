using System.Diagnostics;
using System.IO;
using System.Text;
namespace MyTerm.Windows;

// Regression-only oracle channel. Its stdout is never connected to the view.
// A single non-PTY SSH session avoids a login storm for each viewport query.
internal sealed class TmuxControlFixture : IAsyncDisposable
{
    private readonly Process process;
    private readonly Task<string> errors;
    private readonly SemaphoreSlim requests=new(1,1);
    internal TmuxControlFixture(ServerProfile route,SshAuthentication authentication)
    {
        var start=new ProcessStartInfo(SshTools.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        foreach(var pair in authentication.Environment)start.Environment[pair.Key]=pair.Value;
        foreach(var arg in authentication.OptionsFor(false).Concat(["-T","--",route.Host,"sh -s"]))start.ArgumentList.Add(arg);
        process=Process.Start(start)??throw new IOException("Cannot start isolated oracle channel");
        process.StandardInput.NewLine="\n";errors=process.StandardError.ReadToEndAsync();
    }
    internal async Task<string> Execute(string command)
    {
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await requests.WaitAsync(deadline.Token);
        try{
            string id=Guid.NewGuid().ToString("N"),begin="MYTERM_BEGIN_"+id,end="MYTERM_END_"+id;
            string script="printf '%s\\n' '"+begin+"'; "+command+"; myterm_code=$?; printf '\\n%s:%s\\n' '"+end+"' \"$myterm_code\"";
            await process.StandardInput.WriteLineAsync(script.AsMemory(),deadline.Token);await process.StandardInput.FlushAsync(deadline.Token);
            bool started=false;var result=new StringBuilder();
            while(true){
                string line=await process.StandardOutput.ReadLineAsync(deadline.Token)??throw new IOException("Isolated oracle channel closed");
                if(!started){if(line==begin)started=true;continue;}
                if(line.StartsWith(end+":",StringComparison.Ordinal)){
                    if(line!=(end+":0"))throw new IOException("Isolated tmux oracle command failed");
                    // Remove only the framing newline, retaining tmux's row breaks.
                    if(result.Length>0&&result[^1]=='\n')result.Length--;
                    return result.ToString();
                }
                result.Append(line).Append('\n');
                if(result.Length>1024*1024)throw new IOException("Isolated oracle response exceeds limit");
            }
        }finally{requests.Release();}
    }
    public async ValueTask DisposeAsync()
    {
        try{process.StandardInput.Close();await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));}
        catch(Exception e)when(e is IOException or InvalidOperationException or TimeoutException){try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}}
        process.Dispose();
    }
}
