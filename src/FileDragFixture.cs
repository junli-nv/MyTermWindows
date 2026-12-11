using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace MyTerm.Windows;
internal static class FileDragFixture
{
    // Publish readiness/results only after the complete file is closed. A file's
    // existence while WriteAllText still owns its handle is not a ready signal.
    private static void Publish(string path,string value)
    {
        string temporary=path+".publish-"+Guid.NewGuid().ToString("N");
        try{File.WriteAllText(temporary,value);File.Move(temporary,path,true);}
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    internal static int Run(string manifest)
    {
        if(!Environment.GetCommandLineArgs().Contains("--ssh-integration"))return 2;
        var root=Path.GetDirectoryName(Path.GetFullPath(manifest))!;
        var paths=JsonSerializer.Deserialize<string[]>(File.ReadAllText(manifest))??[];
        if(paths.Length==0||paths.Any(p=>!Path.GetFullPath(p).StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))return 2;
        var app=new Application();app.DispatcherUnhandledException+=(_,e)=>{Publish(manifest+".error",e.Exception.GetType().Name+"/"+e.Exception.HResult);Environment.Exit(1);};var window=new Window{Title="Synthetic file drag source",Width=210,Height=145,Left=SystemParameters.WorkArea.Right-220,Top=SystemParameters.WorkArea.Top+10,WindowStartupLocation=WindowStartupLocation.Manual,Topmost=true,ShowInTaskbar=false};
        var position=JsonSerializer.Deserialize<double[]>(File.ReadAllText(manifest+".position"))!;window.Left=position[0];window.Top=position[1];
        var source=new ListBox{Name="fileDragSource",Margin=new Thickness(10)};source.Items.Add("Synthetic files / folders");window.Content=source;System.Windows.Automation.AutomationProperties.SetAutomationId(source,"fileDragSource");window.Loaded+=(_,_)=>Publish(manifest+".hwnd",new System.Windows.Interop.WindowInteropHelper(window).Handle.ToInt64().ToString());
        Point start=default;bool armed=false;
        source.PreviewMouseLeftButtonDown+=(_,e)=>{start=e.GetPosition(source);armed=true;File.AppendAllText(manifest+".trace","down\n");};
        source.PreviewMouseLeftButtonUp+=(_,_)=>armed=false;
        source.PreviewMouseMove+=(_,e)=>{if(!armed||e.LeftButton!=MouseButtonState.Pressed||(e.GetPosition(source)-start).Length<8)return;armed=false;File.AppendAllText(manifest+".trace","begin\n");var data=new DataObject();var files=new System.Collections.Specialized.StringCollection();files.AddRange(paths);data.SetFileDropList(files);var result=DragDrop.DoDragDrop(source,data,DragDropEffects.Copy);Publish(manifest+".effect",result.ToString());File.AppendAllText(manifest+".trace","end "+result+"\n");};
        return app.Run(window);
    }
}
