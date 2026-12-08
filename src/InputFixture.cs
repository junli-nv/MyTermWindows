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
}
