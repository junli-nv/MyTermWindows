using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
namespace MyTerm.Windows;

[StructLayout(LayoutKind.Sequential)] public struct FileDropPoint {public int X,Y;}
[ComVisible(true),Guid("00000122-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface INativeFileDropTarget
{
    [PreserveSig] int DragEnter([In,MarshalAs(UnmanagedType.Interface)] IDataObject data,uint keys,FileDropPoint point,ref uint effect);
    [PreserveSig] int DragOver(uint keys,FileDropPoint point,ref uint effect);
    [PreserveSig] int DragLeave();
    [PreserveSig] int Drop([In,MarshalAs(UnmanagedType.Interface)] IDataObject data,uint keys,FileDropPoint point,ref uint effect);
}
// OLE must target the actual native HWND: WPF routed Drop events cannot cross HwndHost airspace.
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
internal sealed class NativeFileDrop : INativeFileDropTarget,IDisposable
{
    private readonly IntPtr hwnd;
    private readonly Func<bool> enabled;
    private readonly Action<string[]> upload;
    private bool hasFiles,disposed;
    [DllImport("ole32.dll")]private static extern int OleInitialize(IntPtr reserved);
    [DllImport("ole32.dll")]private static extern void OleUninitialize();
    [DllImport("ole32.dll")]private static extern int RegisterDragDrop(IntPtr hwnd,[MarshalAs(UnmanagedType.Interface)] INativeFileDropTarget target);
    [DllImport("ole32.dll")]private static extern int RevokeDragDrop(IntPtr hwnd);
    [DllImport("ole32.dll")]private static extern void ReleaseStgMedium(ref STGMEDIUM medium);
    [DllImport("shell32.dll",EntryPoint="DragQueryFileW",CharSet=CharSet.Unicode)]private static extern uint DragQueryFile(IntPtr drop,uint index,StringBuilder? path,uint length);
    internal NativeFileDrop(IntPtr hwnd,Func<bool> enabled,Action<string[]> upload){
        this.hwnd=hwnd;this.enabled=enabled;this.upload=upload;Marshal.ThrowExceptionForHR(OleInitialize(IntPtr.Zero));
        try{Marshal.ThrowExceptionForHR(RegisterDragDrop(hwnd,this));}catch{OleUninitialize();throw;}
    }
    private static FORMATETC Format()=>new(){cfFormat=15,dwAspect=DVASPECT.DVASPECT_CONTENT,lindex=-1,tymed=TYMED.TYMED_HGLOBAL};
    public int DragEnter(IDataObject data,uint keys,FileDropPoint point,ref uint effect){
        try{var format=Format();hasFiles=data.QueryGetData(ref format)==0;effect=hasFiles&&!disposed&&enabled()?effect&1u:0;}catch{effect=0;hasFiles=false;}return 0;
    }
    public int DragOver(uint keys,FileDropPoint point,ref uint effect){try{effect=hasFiles&&!disposed&&enabled()?effect&1u:0;}catch{effect=0;}return 0;}
    public int DragLeave(){hasFiles=false;return 0;}
    public int Drop(IDataObject data,uint keys,FileDropPoint point,ref uint effect){
        bool allowed=(effect&1)!=0;effect=0;hasFiles=false;
        try{
            if(!allowed||disposed||!enabled())return 0;var format=Format();data.GetData(ref format,out var medium);
            try{
                uint count=DragQueryFile(medium.unionmember,uint.MaxValue,null,0);if(count is 0 or >1000)return 0;
                var paths=new string[count];
                for(uint i=0;i<count;i++){uint length=DragQueryFile(medium.unionmember,i,null,0);if(length is 0 or >32767)return 0;var value=new StringBuilder((int)length+1);if(DragQueryFile(medium.unionmember,i,value,(uint)value.Capacity)!=length)return 0;paths[i]=value.ToString();}
                upload(paths);effect=1; // Copy/upload only. Never ask Explorer to delete local sources.
            }finally{ReleaseStgMedium(ref medium);}
        }catch{effect=0;}
        return 0;
    }
    public void Dispose(){if(disposed)return;disposed=true;RevokeDragDrop(hwnd);OleUninitialize();}
}
