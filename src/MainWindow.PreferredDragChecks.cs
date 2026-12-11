using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
namespace MyTerm.Windows;
public sealed partial class MainWindow
{
    private async Task CheckPreferredDragReceiver(TerminalPane pane,string marker,Func<byte[]> read,Action<bool,string> verify,string state)
    {
        string BytesSince(int offset)=>Encoding.UTF8.GetString(read()[offset..]);
        static string WithoutHover(string text)=>Regex.Replace(text,@"\x1b\[<35;\d+;\d+M","");
        int before=read().Length;await DesktopInput.SelectNativeText(pane,marker);await Task.Delay(150);
        verify(WithoutHover(BytesSince(before)).Length==0,"preferred drag sends no press, drag or release to application "+state);
        verify(await ClipboardAccess.GetText()==marker&&await pane.SelectedTextForCheck()==marker,"preferred drag copies exact characters without Shift "+state);
        before=read().Length;await DesktopInput.SelectNativeText(pane,marker,reverse:true);await Task.Delay(150);
        verify(WithoutHover(BytesSince(before)).Length==0&&await ClipboardAccess.GetText()==marker&&await pane.SelectedTextForCheck()==marker,"reverse preferred drag keeps exact native selection and no application input "+state);
        if(state.Contains("1002")||state.StartsWith("Codex")){
            string unicode=marker.Replace("MOUSE_SELECT_","MOUSE_UNICODE_")+" 中文😀 e\u0301";before=read().Length;await DesktopInput.SelectNativeText(pane,unicode);
            verify(WithoutHover(BytesSince(before)).Length==0&&await ClipboardAccess.GetText()==unicode&&await pane.SelectedTextForCheck()==unicode,"preferred drag preserves exact CJK emoji and combining characters "+state);
        }
        await ClipboardAccess.SetText("STALE_RANGE_MUST_NOT_COPY");before=read().Length;await DesktopInput.JitterClickNativeText(pane,marker);await Task.Delay(150);
        verify(Regex.IsMatch(WithoutHover(BytesSince(before)),@"\A\x1b\[<0;\d+;\d+M\x1b\[<0;\d+;\d+m\z"),"small real pointer jitter emits exactly one paired application click "+state);
        verify(await ClipboardAccess.GetText()=="STALE_RANGE_MUST_NOT_COPY","application click never copies the old local range "+state);
        before=read().Length;await DesktopInput.Wheel(pane,120);await Task.Delay(150);
        verify(Regex.IsMatch(WithoutHover(BytesSince(before)),@"\A\x1b\[<64;\d+;\d+M\z"),"preferred drag preserves the application's exact wheel report "+state);
        before=read().Length;await DesktopInput.Modifiers(()=>DesktopInput.SelectNativeText(pane,marker),0x10);await Task.Delay(150);
        verify(WithoutHover(BytesSince(before)).Length==0&&await ClipboardAccess.GetText()==marker,"Shift drag remains local with preferred drag enabled "+state);
    }
    private async Task CheckPreferredDragCancellation(TerminalPane pane,string marker,Func<byte[]> read,Func<string,Task<string>> mode,Action<bool,string> verify,string state)
    {
        static string WithoutHover(byte[] bytes)=>Regex.Replace(Encoding.UTF8.GetString(bytes),@"\x1b\[<35;\d+;\d+M","");
        await ClipboardAccess.SetText("CANCEL_SENTINEL");int before=read().Length;
        await DesktopInput.JitterClickNativeText(pane,marker,async()=>{await mode("alt-mouse1002");});
        verify(WithoutHover(read()[before..]).Length==0&&await ClipboardAccess.GetText()=="CANCEL_SENTINEL","screen switch cancels pending click without a partial report or stale copy "+state);
        marker=await mode("mouse1002");before=read().Length;
        await DesktopInput.SelectNativeText(pane,marker,whileHeld:async()=>{await mode("alt-mouse1002");});
        verify(WithoutHover(read()[before..]).Length==0&&await ClipboardAccess.GetText()=="CANCEL_SENTINEL","screen switch cancels an active preferred selection "+state);
        marker=await mode("mouse1002");var editor=new TextBox{Text="FOCUS_OWNER"};var other=new Window{Owner=this,Content=editor,Width=280,Height=130,Title="Isolated pointer focus fixture"};before=read().Length;
        try{await DesktopInput.SelectNativeText(pane,marker,whileHeld:async()=>{other.Show();await DesktopInput.Activate(other);await DesktopInput.Focus(editor);});}
        finally{other.Close();await DesktopInput.Activate(this);}
        verify(WithoutHover(read()[before..]).Length==0&&await ClipboardAccess.GetText()=="CANCEL_SENTINEL","focus/capture loss cancels an active preferred drag without copying "+state);
    }
    private async Task CheckPreferredDragCodex(string host,string root,Action<bool,string> verify,string state)
    {
        string record=System.IO.Path.Combine(root,"codex-pointer-"+Guid.NewGuid().ToString("N")+".bin");
        var window=new Window{Owner=this,Title="Isolated Codex native mouse route",Width=900,Height=600};
        using var pane=new TerminalPane(host,["--mouse-fixture",record],_=>{},root,codex:true,logging:SessionLogging.Never);window.Content=pane;
        byte[] Read(){if(!System.IO.File.Exists(record))return [];using var input=new System.IO.FileStream(record,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.ReadWrite);byte[] data=new byte[input.Length];input.ReadExactly(data);return data;}
        try{
            window.Show();await DesktopInput.Activate(window);
            for(int n=0;n<250&&!(await pane.ReadScreen()).Contains("MOUSE_PROBE_READY");n++)await Task.Delay(50);
            verify((await pane.ReadScreen()).Contains("MOUSE_PROBE_READY"),"Codex native pane starts the independent mouse receiver "+state);
            System.IO.File.WriteAllText(record+".control","1|alt-mouse1002");
            for(int n=0;n<250&&!(await pane.ReadScreen()).Contains("MOUSE_MODE_READY_1");n++)await Task.Delay(50);
            verify((await pane.ReadScreen()).Contains("MOUSE_MODE_READY_1"),"Codex native route receives actual alternate-screen mouse mode "+state);
            await CheckPreferredDragReceiver(pane,"MOUSE_SELECT_1",Read,verify,"Codex native route "+state);
        }finally{window.Close();await DesktopInput.Activate(this);}
    }
}
