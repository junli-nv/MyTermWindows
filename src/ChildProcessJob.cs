using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace MyTerm.Windows;

// Own helper processes even if the GUI crashes or is terminated externally.
internal sealed class ChildProcessJob : IDisposable
{
    private IntPtr handle;
    public ChildProcessJob(Process child)
    {
        handle=ConPtySession.Native.CreateJobObject(IntPtr.Zero,null);
        try{if(handle==IntPtr.Zero)throw new Win32Exception();var limits=new ConPtySession.JobLimits{Basic=new ConPtySession.BasicLimits{Flags=0x2000}};if(!ConPtySession.Native.SetInformationJobObject(handle,9,ref limits,(uint)Marshal.SizeOf<ConPtySession.JobLimits>())||!ConPtySession.Native.AssignProcessToJobObject(handle,child.Handle))throw new Win32Exception();}
        catch{Dispose();try{child.Kill(true);}catch(InvalidOperationException){}throw;}
    }
    public void Dispose(){var owned=Interlocked.Exchange(ref handle,IntPtr.Zero);if(owned!=IntPtr.Zero)ConPtySession.Native.CloseHandle(owned);}
}
