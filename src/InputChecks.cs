using System.IO;
using System.Security.Cryptography;
using System.Text;
namespace MyTerm.Windows;
internal static class InputChecks
{
    public static void Run(Action<bool,string> check)
    {
        string? fixture=null;
        try{
            var payload=string.Concat(Enumerable.Repeat("abc中文😀XYZ",16000));
            var expected=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload+"TAIL")));
            var output=new StringBuilder();using var ready=new ManualResetEventSlim();using var exited=new ManualResetEventSlim();
            using var child=new ConPtySession();
            child.Output+=data=>{lock(output){output.Append(Encoding.UTF8.GetString(data));if(output.ToString().Contains("INPUT_READY"))ready.Set();}};
            child.Exited+=_=>exited.Set();
            var exe=Environment.ProcessPath!;var args=new[]{"--input-fixture",(payload.Length+4).ToString()};
            if(Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))args=new[]{typeof(Program).Assembly.Location}.Concat(args).ToArray();
            else{
                // A GUI apphost intentionally has no console. Use a test-only console-subsystem copy.
                fixture=Path.Combine(AppContext.BaseDirectory,"MyTerm.InputFixture.exe");
                var image=File.ReadAllBytes(exe);int pe=BitConverter.ToInt32(image,0x3c);
                if(pe<0||pe+94>image.Length||image[pe]!=80||image[pe+1]!=69)throw new InvalidDataException("Invalid test apphost PE header");
                image[pe+92]=3;image[pe+93]=0;File.WriteAllBytes(fixture,image);exe=fixture;
            }
            child.Start(exe,args);check(ready.Wait(7000),"native Unicode input fixture ready");
            using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(12));
            var paste=child.WriteAsync(payload,deadline.Token);var tail=child.WriteAsync("TAIL",deadline.Token);
            Task.WhenAll(paste,tail).GetAwaiter().GetResult();
            check(exited.Wait(12000),"large input fixture exits after receipt");
            lock(output){if(!output.ToString().Contains(expected))throw new Exception("Input digest mismatch: "+output);check(true,"160K character paste hash, Unicode boundaries and input ordering");}
        }finally{if(fixture!=null&&File.Exists(fixture))File.Delete(fixture);}
    }
}
