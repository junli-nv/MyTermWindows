using System.Runtime.InteropServices;
namespace MyTerm.Windows;

internal sealed class WindowsSystemFixtureTask : IDisposable
{
    private readonly string name="MyTerm-Loopback-"+Guid.NewGuid().ToString("N");
    private readonly dynamic scheduler,folder,task;
    private bool created;
    private readonly DateTime createdAt=DateTime.Now.AddSeconds(-1);
    public string State=>"state="+task.State+" result="+task.LastTaskResult;
    public WindowsSystemFixtureTask(string executable,IEnumerable<string> arguments,string limit="PT15M"){
        scheduler=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!;scheduler.Connect();folder=scheduler.GetFolder("\\");dynamic definition=scheduler.NewTask(0);
        definition.RegistrationInfo.Description="Disposable MyTerm loopback acceptance";definition.Principal.UserId="SYSTEM";definition.Principal.LogonType=5;definition.Principal.RunLevel=1;definition.Settings.Enabled=true;definition.Settings.AllowDemandStart=true;definition.Settings.ExecutionTimeLimit=limit;definition.Settings.DisallowStartIfOnBatteries=false;definition.Settings.StopIfGoingOnBatteries=false;
        dynamic action=definition.Actions.Create(0);action.Path=executable;action.Arguments=string.Join(" ",arguments.Select(WindowsCommandLine.Quote));task=folder.RegisterTaskDefinition(name,definition,2,"SYSTEM",null,5,null);created=true;
        try{task.Run(null);}catch{Dispose();throw;}
    }
    public void Wait(int milliseconds){var watch=System.Diagnostics.Stopwatch.StartNew();while((int)task.State is 2 or 4||(DateTime)task.LastRunTime<createdAt){if(watch.ElapsedMilliseconds>milliseconds)throw new TimeoutException("Owned SYSTEM fixture task timed out");Thread.Sleep(50);}if((int)task.LastTaskResult!=0)throw new InvalidOperationException("Owned SYSTEM fixture task failed: "+State);}
    public void Dispose(){if(!created)return;try{try{task.Stop(0);}catch(COMException ex)when(ex.HResult==unchecked((int)0x8004130B)){}finally{folder.DeleteTask(name,0);created=false;}}finally{Marshal.FinalReleaseComObject(task);Marshal.FinalReleaseComObject(folder);Marshal.FinalReleaseComObject(scheduler);}}
}
