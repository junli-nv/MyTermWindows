using System.IO;
using System.Text;
namespace MyTerm.Windows;

internal static class CodexCommandPolicy
{
    internal const string Guidance="[MyTerm Windows managed instructions v2.1] These replace earlier MyTerm-generated defaults, never explicit user restrictions. Never attribute product defaults to the user. Explain the SSH target and purpose briefly; Details contains the exact approved script. A nonzero exit including 124 is not itself a MyTerm timeout. Follow next_action; it grants no permission. When completion_delivery=turn/start, wait for the bound background result without polling or resubmitting. Otherwise query command_status. Read necessary pages in order or explicitly discard unwanted finished output; report omitted data. For verify_and_continue check remote state before retrying side effects. Keep large existing logs on the host and filter there. output_mode remote_file/remote_summary creates private logs on the host and requires permission to write them. Read-only means no execution or transfers. Never bypass MyTerm with local SSH or credential helpers.";
    internal static string Prepare(string command,string mode,int maximumBytes)
    {
        void Validate(string value){if(string.IsNullOrWhiteSpace(value)||Encoding.UTF8.GetByteCount(value)>maximumBytes||value.Any(c=>char.IsControl(c)&&c is not ('\n' or '\t')))throw new IOException("命令无效或超过长度限制；多行脚本请使用 LF 换行。");}
        Validate(command);if(mode=="direct")return command;if(mode is not ("remote_file" or "remote_summary"))throw new IOException("输出方式无效。");
        var quoted="'"+command.Replace("'","'\\''")+"'";
        string script="(\ncase \"$HOME\" in /*) ;; *) exit 125 ;; esac\ndir=\"$HOME/myterm-log-"+Guid.NewGuid().ToString("D")+"\"\n(umask 077 && mkdir \"$dir\") || exit 125\nlog=\"$dir/output.log\"\n(umask 077 && : > \"$log\") || exit 125\nprintf 'remote_log=%s\\n' \"$log\"\n\"${SHELL:-/bin/sh}\" -c "+quoted+" >>\"$log\" 2>&1\nstatus_code=$?\n"+(mode=="remote_summary"?"LC_ALL=C wc -lc < \"$log\" | awk '{print \"newlines=\" $1, \"bytes=\" $2}'\n":"")+"exit \"$status_code\"\n)";
        Validate(script);return script;
    }
    internal static string NextAction(string state,bool consumed,bool allowed,bool stopped,bool truncated,string incomplete)=>stopped?"wait_for_user":state switch{"awaiting_approval"=>"wait_for_approval","running" or "queued"=>"wait_for_result","rejected"=>"do_not_resubmit",_=>!consumed?"read_next_page":!allowed?"check_access":incomplete is "cancelled" or "timeout"?"verify_and_continue":truncated?"narrow_query":"continue"};
}
