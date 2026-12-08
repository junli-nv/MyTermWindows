using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
namespace MyTerm.Windows;
internal static class InputFixture
{
    [DllImport("kernel32.dll")] private static extern IntPtr GetStdHandle(int n);
    [DllImport("kernel32.dll")] private static extern bool GetConsoleMode(IntPtr h,out uint mode);
    [DllImport("kernel32.dll")] private static extern bool SetConsoleMode(IntPtr h,uint mode);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] private static extern bool ReadConsoleW(IntPtr h,[Out]char[] buffer,uint count,out uint read,IntPtr reserved);
    public static int Run(int length)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        var handle=GetStdHandle(-10);if(!GetConsoleMode(handle,out uint mode)||!SetConsoleMode(handle,mode&~7u))return 3;
        Console.WriteLine("INPUT_READY");var text=new StringBuilder();var buffer=new char[8192];
        while(true){
            if(!ReadConsoleW(handle,buffer,(uint)buffer.Length,out uint read,IntPtr.Zero)||read==0)return 4;
            text.Append(buffer,0,(int)read);
            if(text.Length>=4&&text.ToString(text.Length-4,4)=="TAIL")break;
        }
        Console.WriteLine("INPUT_CHARS "+text.Length+" EXPECTED "+length);
        Console.WriteLine("INPUT_SHA256 "+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))));return 0;
    }
    internal static string ConsoleHost()
    {
        string path=System.IO.Path.Combine(AppContext.BaseDirectory,"MyTerm.InputFixture.exe");
        var image=System.IO.File.ReadAllBytes(Environment.ProcessPath!);int pe=BitConverter.ToInt32(image,0x3c);
        if(pe<0||pe+94>image.Length||image[pe]!=80||image[pe+1]!=69)throw new System.IO.InvalidDataException("Invalid test apphost PE header");
        image[pe+92]=3;image[pe+93]=0;System.IO.File.WriteAllBytes(path,image);return path;
    }
    internal static int RunKeyboard(string record)
    {
        var input=GetStdHandle(-10);if(!GetConsoleMode(input,out uint original)||!SetConsoleMode(input,(original&~7u)|0x200))return 3;
        using var output=new System.IO.FileStream(record,System.IO.FileMode.Create,System.IO.FileAccess.Write,System.IO.FileShare.ReadWrite);
        System.IO.File.WriteAllText(record+".pid",Environment.ProcessId.ToString());
        try{
            Console.OutputEncoding=new UTF8Encoding(false);Console.Write("\x1b[?1l\x1b[?2004l\r\nKEY_PROBE_READY\r\n");
            var text=new StringBuilder();var buffer=new char[256];var encoder=new UTF8Encoding(false,true).GetEncoder();var encoded=new byte[2048];
            while(true){if(!ReadConsoleW(input,buffer,(uint)buffer.Length,out uint read,IntPtr.Zero)||read==0)return 4;var value=new string(buffer,0,(int)read);text.Append(value);int count=encoder.GetBytes(value.AsSpan(),encoded,false);output.Write(encoded,0,count);output.Flush();if(text.ToString().EndsWith("MYTERM_KEY_DONE",StringComparison.Ordinal))break;}
            Console.WriteLine("\r\nKEY_PROBE_DONE");return 0;
        }finally{SetConsoleMode(input,original);}
    }

}
