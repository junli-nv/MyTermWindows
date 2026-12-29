namespace MyTerm.Windows;

internal static class CodexTransferSchemas
{
    public static object[] Tools(){
        object Text()=>new{type="string"};object Paths()=>new{type="array",items=Text(),minItems=1,maxItems=64};
        Dictionary<string,object> Transfer(bool upload)=>new(){{"session_id",Text()},{upload?"local_paths":"remote_paths",Paths()},{upload?"remote_directory":"local_directory",Text()},{"reason",Text()},{"conflict",new{type="string",@enum=new[]{"error","skip","overwrite"}}},{"exclude",new{type="array",items=Text(),maxItems=64}}};
        Dictionary<string,object> Job()=>new(){{"session_id",Text()},{"job_id",Text()}};
        const string policy="Files are transferred directly by MyTerm SFTP; never encode file contents in commands. Requires active execution authorization and one allowance. Every transfer requires separate MyTerm Allow Once even in command Always Allow mode. Local paths refer to this Windows machine. Absolute destinations must already exist. Recursive directories preserve empty/hidden files and merge without deleting extras. Links/reparse points/special files are rejected. conflict defaults to error; skip/overwrite require user intent. Exclusions support component * and ?, not **. Matching partials can resume after a separately approved retry. Poll transfer_status serially at most once per second; report failures and partial results.";
        return [CodexMcp.Tool("upload_items","Upload local files/directories to the selected SSH target. "+policy,Transfer(true),["session_id","local_paths","remote_directory","reason"],false),CodexMcp.Tool("download_items","Download remote files/directories to this Windows machine. "+policy,Transfer(false),["session_id","remote_paths","local_directory","reason"],false),CodexMcp.Tool("transfer_status","Read this association's transfer phase, progress, resumed bytes, counts and bounded failures. Omit job_id to recover up to ten recent transfer receipts in this association. Reuse a matching active job; never resubmit merely to poll.",Job(),["session_id"]),CodexMcp.Tool("cancel_transfer","Cancel this transfer. Completed files and resumable partials remain; do not claim full success.",Job(),["session_id","job_id"],false)];
    }
}
