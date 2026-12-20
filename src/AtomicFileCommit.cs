using System.IO;
namespace MyTerm.Windows;

internal static class AtomicFileCommit
{
    // Keep replacement atomic. Brief Windows sharing/access conflicts may
    // resolve; persistent permission errors still propagate with the old file.
    public static void Replace(string temporary,string target){
        int[] delays=[25,50,100,150,250];
        for(int attempt=0;;attempt++){
            try{File.Move(temporary,target,true);return;}
            catch(Exception error)when(attempt<delays.Length&&(error is IOException or UnauthorizedAccessException)&&(error.HResult&0xffff) is 5 or 32 or 33){Thread.Sleep(delays[attempt]);}
        }
    }
}
