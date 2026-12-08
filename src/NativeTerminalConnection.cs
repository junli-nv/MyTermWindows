using Microsoft.Terminal.Wpf;
namespace MyTerm.Windows;

// A small adapter: process ownership, authentication and policies stay in MyTerm.
internal sealed class NativeTerminalConnection(Action start,Action<string> input,Action<uint,uint> resize,Action close) : ITerminalConnection
{
    public event EventHandler<TerminalOutputEventArgs>? TerminalOutput;
    public void Start()=>start();
    public void WriteInput(string data)=>input(data);
    public void Resize(uint rows,uint columns)=>resize(rows,columns);
    public void Close()=>close();
    internal void Output(string text)=>TerminalOutput?.Invoke(this,new TerminalOutputEventArgs(text));
    internal void Detach()=>TerminalOutput=null;
}
