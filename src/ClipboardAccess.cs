using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
namespace MyTerm.Windows;
public static class ClipboardAccess
{
    public static async Task<string> GetText()
    {
        for(int i=0;;i++)try{return Clipboard.GetText(TextDataFormat.UnicodeText);}
        catch(ExternalException) when(i<4){await Task.Delay(30*(i+1));}
    }
    public static async Task SetText(string text)
    {
        for(int i=0;;i++)try{Clipboard.SetText(text,TextDataFormat.UnicodeText);return;}
        catch(ExternalException) when(i<4){await Task.Delay(30*(i+1));}
    }
}
