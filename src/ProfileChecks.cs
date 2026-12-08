using System.IO;
using System.Text.Json;
namespace MyTerm.Windows;

internal static class ProfileChecks
{
    public static void Run(Action<bool,string> check)
    {
        var directory=Path.Combine(Path.GetTempPath(),"MyTermProfileChecks-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path=Path.Combine(directory,"servers.json");
        var profile=new ServerProfile{Name="中文连接",Host="example.com",KeyFile=Path.Combine(directory,"missing-key"),ConfigFile=Path.Combine(directory,"missing-config")};
        try{
            ProfileStore.Save([profile],path);
            check(ProfileStore.Load(path).Single()==profile,"profiles retain unavailable key/config paths until connection time");
            var original=File.ReadAllBytes(path);
            void RejectSave(IEnumerable<ServerProfile> value,string name){
                bool rejected=false;try{ProfileStore.Save(value,path);}catch(ArgumentException){rejected=true;}catch(InvalidDataException){rejected=true;}catch(IOException){rejected=true;}
                check(rejected&&File.ReadAllBytes(path).SequenceEqual(original),name);
            }
            RejectSave([profile with{Host=null!}],"null profile fields cannot replace saved profiles");
            RejectSave([null!],"null profile entries cannot replace saved profiles");
            RejectSave([profile,profile],"duplicate IDs cannot replace saved profiles");
            RejectSave([profile with{Id=Guid.Empty}],"empty IDs cannot replace saved profiles");
            RejectSave([profile with{Authentication=(AuthenticationMode)999}],"invalid authentication cannot replace saved profiles");
            RejectSave([profile with{Name="bad\nname"}],"control characters cannot replace saved profiles");
            var large=Enumerable.Range(0,5000).Select(_=>profile with{Id=Guid.NewGuid(),Name=new string('中',100)});
            RejectSave(large,"oversized profile export cannot replace saved profiles");
            check(Directory.GetFiles(directory).Length==1,"failed profile saves leave no temporary files");
            foreach(var json in new[]{"null","[null]","[{\"Host\":null}]","[{\"Host\":\"\"}]",JsonSerializer.Serialize(new[]{profile,profile}),"["}){
                File.WriteAllText(path,json);
                bool rejected=false;try{ProfileStore.Load(path);}catch(Exception ex) when(ex is ArgumentException or InvalidDataException or JsonException){rejected=true;}
                check(rejected&&File.ReadAllText(path)==json,"invalid profile input rejected and original file retained");
            }
            File.WriteAllText(path,"[]");check(ProfileStore.Load(path).Count==0,"explicit empty profile list is valid");
            check(ProfileStore.Load(Path.Combine(directory,"absent.json")).Count==0,"missing profile file starts with empty list");
        }finally{Directory.Delete(directory,true);}
    }
}
