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
        image[pe+92]=3;image[pe+93]=0;if(!System.IO.File.Exists(path)||!System.IO.File.ReadAllBytes(path).AsSpan().SequenceEqual(image))System.IO.File.WriteAllBytes(path,image);return path;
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
    internal static int RunMouse(string record)
    {
        var input=GetStdHandle(-10);if(!GetConsoleMode(input,out uint original)||!SetConsoleMode(input,(original&~7u)|0x200))return 3;
        using var stop=new CancellationTokenSource();using var output=new System.IO.FileStream(record,System.IO.FileMode.Create,System.IO.FileAccess.Write,System.IO.FileShare.ReadWrite);
        System.IO.File.WriteAllText(record+".pid",Environment.ProcessId.ToString());Console.OutputEncoding=new UTF8Encoding(false);
        for(int i=0;i<120;i++)Console.WriteLine("MOUSE_HISTORY_"+i);Console.Write("\x1b[?1l\x1b[?2004l\r\nMOUSE_PROBE_READY\r\n");
        var control=Task.Run(async()=>{string previous="";while(!stop.IsCancellationRequested){try{if(System.IO.File.Exists(record+".control")){string value=System.IO.File.ReadAllText(record+".control");if(value!=previous){var parts=value.Split('|');if(parts.Length==2&&int.TryParse(parts[0],out int generation)){previous=value;Console.Write("\x1b[?1000l\x1b[?1002l\x1b[?1003l\x1b[?1006l\x1b[?2004l"+(parts[1].StartsWith("alt")?"\x1b[?1049h":"\x1b[?1049l")+(parts[1].Contains("mouse")?"\x1b[?"+(parts[1].Contains("1003")?"1003":parts[1].Contains("1002")?"1002":"1000")+"h\x1b[?1006h":parts[1]=="bracketed"?"\x1b[?2004h":"")+"\r\n\x1b[2KMOUSE_ROW_"+generation+" "+new string('x',220)+" 中文😀 tail_"+generation+"\r\n\x1b[2KMOUSE_UNICODE_"+generation+" 中文😀 e\u0301"+"\r\n\x1b[2KMOUSE_SELECT_"+generation+"\r\n\x1b[2KMOUSE_MODE_READY_"+generation+"\r\n");}}}}catch(System.IO.IOException){}try{await Task.Delay(25,stop.Token);}catch(OperationCanceledException){break;}}});
        try{var text=new StringBuilder();var buffer=new char[256];var encoder=new UTF8Encoding(false,true).GetEncoder();var encoded=new byte[2048];while(true){if(!ReadConsoleW(input,buffer,(uint)buffer.Length,out uint read,IntPtr.Zero)||read==0)return 4;var value=new string(buffer,0,(int)read);text.Append(value);int count=encoder.GetBytes(value.AsSpan(),encoded,false);output.Write(encoded,0,count);output.Flush();if(text.ToString().EndsWith("MYTERM_KEY_DONE",StringComparison.Ordinal))break;}return 0;}
        finally{stop.Cancel();control.GetAwaiter().GetResult();Console.Write("\x1b[?1000l\x1b[?1002l\x1b[?1003l\x1b[?1006l\x1b[?2004l\x1b[?1049l");SetConsoleMode(input,original);}
    }

    // Test-only byte bridge: a real Cygwin PTY, without Cygwin's Win32 console
    // translation. This models the byte stream received from a remote SSH PTY.
    internal sealed record PtySpec(string Executable,string Command,Dictionary<string,string> Environment,int Columns=120,int Rows=32);
    internal static int RunPty(string specification)
    {
        Console.OutputEncoding=new UTF8Encoding(false);
        var spec=System.Text.Json.JsonSerializer.Deserialize<PtySpec>(System.IO.File.ReadAllText(specification))!;
        var input=GetStdHandle(-10);var output=GetStdHandle(-11);
        bool console=GetConsoleMode(input,out uint inputMode)&GetConsoleMode(output,out uint outputMode);
        if(console&&(!SetConsoleMode(input,(inputMode&~7u)|0x200)||!SetConsoleMode(output,outputMode|12u)))return 3;
        if(!console){for(int n=0;n<500&&!System.IO.File.Exists(specification+".ready");n++)Thread.Sleep(20);spec=System.Text.Json.JsonSerializer.Deserialize<PtySpec>(System.IO.File.ReadAllText(specification))!;}
        System.IO.File.WriteAllText(specification+".mode",console.ToString());int width=console?Console.WindowWidth:spec.Columns,height=console?Console.WindowHeight:spec.Rows;
        static string Q(string value)=>"'"+value.Replace("'","'\"'\"'")+"'";
        System.IO.File.WriteAllText(specification+".size",width+"x"+height);
        var start=new System.Diagnostics.ProcessStartInfo(spec.Executable){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(var pair in spec.Environment)start.Environment[pair.Key]=pair.Value;
        foreach(var argument in new[]{"--noprofile","--norc","-c","/usr/bin/script -q -c "+Q("stty cols "+width+" rows "+height+"; "+spec.Command)+" /dev/null"})start.ArgumentList.Add(argument);
        using var child=System.Diagnostics.Process.Start(start)!;
        using var stdout=Console.OpenStandardOutput();using var stderr=Console.OpenStandardError();
        var reader=child.StandardOutput.BaseStream.CopyToAsync(stdout);var errors=child.StandardError.BaseStream.CopyToAsync(stderr);
        if(!console)_=Task.Run(async()=>{using var capture=new System.IO.FileStream(specification+".input",System.IO.FileMode.Create,System.IO.FileAccess.Write,System.IO.FileShare.ReadWrite);var source=Console.OpenStandardInput();var bytes=new byte[4096];int n;while((n=await source.ReadAsync(bytes))>0){await capture.WriteAsync(bytes.AsMemory(0,n));await capture.FlushAsync();await child.StandardInput.BaseStream.WriteAsync(bytes.AsMemory(0,n));await child.StandardInput.BaseStream.FlushAsync();}});
        else _=Task.Factory.StartNew(()=>{try{var buffer=new char[256];var encoder=new UTF8Encoding(false,true).GetEncoder();var bytes=new byte[2048];while(ReadConsoleW(input,buffer,(uint)buffer.Length,out uint read,IntPtr.Zero)&&read>0){int count=encoder.GetBytes(buffer.AsSpan(0,(int)read),bytes,false);using(var capture=new System.IO.FileStream(specification+".input",System.IO.FileMode.Append,System.IO.FileAccess.Write,System.IO.FileShare.ReadWrite))capture.Write(bytes,0,count);child.StandardInput.BaseStream.Write(bytes,0,count);child.StandardInput.BaseStream.Flush();}}catch(System.IO.IOException){}},CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
        try{child.WaitForExit();Task.WhenAll(reader,errors).GetAwaiter().GetResult();return child.ExitCode;}
        finally{if(console){SetConsoleMode(input,inputMode);SetConsoleMode(output,outputMode);}}
    }

}
