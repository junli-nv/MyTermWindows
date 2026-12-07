using System.Text;
using Microsoft.Terminal.Wpf;
using MyTerm.Windows;
namespace MyTerm.NativePrototype;

// Deliberately owns no credentials, SSH policy, screen parser or rendering code.
// Our existing ConPTY session remains responsible for environments and child cleanup.
internal sealed class NativeSession : ITerminalConnection,IDisposable
{
    private readonly ConPtySession process=new();
    private readonly Decoder decoder=Encoding.UTF8.GetDecoder();
    private readonly string executable;
    private readonly string[] arguments;
    private readonly IReadOnlyDictionary<string,string>? environment;
    private readonly StringBuilder raw=new();
    private readonly System.Threading.Channels.Channel<string> input=System.Threading.Channels.Channel.CreateBounded<string>(64);
    private bool started,disposed;
    private uint columns=120,rows=32;
    public event EventHandler<TerminalOutputEventArgs>? TerminalOutput;
    public event Action? Ready;
    public event Action<string>? Output;
    public event Action<int>? Exited;
    public event Action<string>? InputRejected;
    public bool Running=>process.IsRunning;
    public NativeSession(string executable,string[] arguments,IReadOnlyDictionary<string,string>? environment=null)
    {
        this.executable=executable;this.arguments=arguments;this.environment=environment;
        process.Output+=bytes=>{
            var chars=new char[Encoding.UTF8.GetMaxCharCount(bytes.Length)];
            int count=decoder.GetChars(bytes,chars,false);if(count==0)return;string text=new(chars,0,count);
            lock(raw){raw.Append(text);if(raw.Length>8*1024*1024)raw.Remove(0,raw.Length-4*1024*1024);}
            TerminalOutput?.Invoke(this,new TerminalOutputEventArgs(text));Output?.Invoke(text);
        };
        process.Exited+=code=>{input.Writer.TryComplete();Exited?.Invoke(code);};
        _=Task.Run(async()=>{
            try{await foreach(var text in input.Reader.ReadAllAsync()){if(!process.IsRunning)break;await process.WriteAsync(text);}}
            catch(Exception e)when(e is ObjectDisposedException or System.Threading.Channels.ChannelClosedException){ }
            catch(Exception e){if(!disposed&&process.IsRunning)InputRejected?.Invoke(e.Message);}
        });
    }
    public string RawOutput {get{lock(raw)return raw.ToString();}}
    internal void RenderFixture(string text)=>TerminalOutput?.Invoke(this,new TerminalOutputEventArgs(text));
    public void Start(){if(started||disposed)return;started=true;process.Start(executable,arguments,environment:environment);process.Resize((int)columns,(int)rows);Ready?.Invoke();}
    public void WriteInput(string data){if(disposed||!process.IsRunning)return;if(data.Length>8*1024*1024||!input.Writer.TryWrite(data))InputRejected?.Invoke("Input queue is full / 输入队列繁忙");}
    public void Resize(uint rows,uint columns){this.rows=rows;this.columns=columns;if(started&&!disposed&&rows>0&&columns>0)process.Resize((int)columns,(int)rows);}
    public void Close()=>Dispose();
    public void Dispose(){if(disposed)return;disposed=true;input.Writer.TryComplete();TerminalOutput=null;process.Dispose();}
}
