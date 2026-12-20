using System.IO;
namespace MyTerm.Windows;

// A demand-only, bounded SYSTEM task supplies the token privileges Windows sshd
// needs when authenticating a different disposable Windows account.
internal sealed class WindowsSystemSshFixture : IDisposable
{
    public string Log{get;}
    public string State=>task.State;
    private readonly WindowsSystemFixtureTask task;
    public WindowsSystemSshFixture(string executable,string config){
        Log=config+".private.log";task=new(executable,["-D","-E",Log,"-f",config]);
    }
    public void Dispose()=>task.Dispose();
}
