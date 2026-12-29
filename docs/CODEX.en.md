# Codex in MyTerm Windows 2.1.0

[简体中文](CODEX.zh-CN.md) · [User guide](../README.en.md)

Use **Configuration → Codex → Access and configuration**. Codex CLI is installed separately. Its native terminal interface remains the conversation interface; MyTerm provides SSH association, approval controls and file tools.

## Configuration and login

Choose codex.exe or leave automatic detection enabled. Configure inherited networking or a dedicated authenticated HTTP/SOCKS5 proxy. The proxy applies only to MyTerm-launched Codex processes, including login checks and conversation metadata operations. It does not change system or SSH proxy settings. Test HTTPS connectivity separately from account login or model access.

Starting SSH access or local work checks login. If needed, finish device login in the visible login terminal; MyTerm then continues the selected task. The status check only establishes that local credentials are recognized by the CLI, not that the server accepts them. Explicit login/re-login remains available. Real model requests consume the user's Codex usage normally.

**Check SSH MCP interface** starts the actual bundled helper and checks initialization and tool discovery. Its stage and timestamp are separate from proxy, login and external registration. It does not read SSH output or execute commands. Diagnostics include its latest structured result; this is not a guarantee that external clients or a remote connection work.

## SSH conversations

Open and select the SSH terminal first, then choose SSH session access and start. The conversation window initially filters records for that saved SSH server; enable all SSH conversations and search to find others. Create a record, edit its name and explicitly continue it. Creation alone does not launch Codex or record a server association. Names are limited to 100 characters and duplicate suggestions receive a numeric suffix.

MyTerm uses Codex's thread/start, thread/read and thread/name/set metadata operations without model turns. Refresh checks the displayed records within a 30-second batch. Only the exact supported rollout-not-found response is classified as missing; proxy, permissions, timeout, unknown errors and cwd mismatches never justify automatic removal. Missing records may be retried, removed explicitly or replaced by a separately created conversation. Nothing is silently substituted.

Conversations have independent local working directories beneath MyTerm's CodexProjects/Conversations by default. Storage location changes the root for future conversations only. Renaming and switching SSH targets preserve the directory and Codex history. This is a local directory, not the remote shell cwd. Removing a record requires confirmation and preserves actual Codex history and work files; close its open tab first.

A successful launch records the saved server ID, so reconnecting SSH does not lose the association. A conversation may be used sequentially on different targets, with a target-change warning, but cannot open in two MyTerm tabs at once. Earlier output belongs to the earlier target; old commands and job IDs are never replayed. Expand the bottom authorization bar to see the current SSH target and disconnection state; its compact row also exposes the target in a tooltip.

## Execution and approvals

Execution is enabled by default when starting SSH analysis; uncheck it for read-only access. New configurations default to 60 minutes, 300 commands, 16 KiB UTF-8 commands and 4 MiB retained output, with separate 60-second reminders, 600-second hard limits and 60-second transfer limits. Existing budgets/hard limits are retained; legacy hard limits initialize the transfer limit.

Edit defaults even without an SSH connection. Use SSH execution defaults at launch or uncheck the option for a one-launch override. Saving connection configuration or starting local work does not change SSH execution defaults. Edit SSH execution defaults explicitly to affect future associations.

The bottom authorization bar defaults to one compact row with approval mode, remaining quota, expiry and current status. Expand it for the target, command summary, details and execution actions. Collapse it again or hide it completely; **View → Codex authorization bar** restores the compact row. The display preference is saved across tabs and application restarts. A pending command or file approval temporarily expands even a hidden bar without moving terminal focus, then restores the saved preference once handled. Hiding or collapsing does not cancel work, change grants or stop approval monitoring. The terminal regains the freed rows. Choose **Allow once**, **Always allow**, or **Reject** for pending commands; details display the full target, reason and command. Always allow applies only to this association within its grant limits. Switch back to per-command approval at any time; it affects future submissions. The model cannot change approval mode itself. Saving a default affects future associations only.

Renew/reset applies the selected limits, resets usage and restarts expiry. It cancels old pending, queued and running work locally. Already detached remote processes may continue. Closing either linked SSH or Codex tab revokes access. Authorization is not restored across application restarts. Distinct Codex tabs have independent grants and quotas; operations for the same SSH target normally enter one shared queue. Up to three explicitly independent jobs may overlap within one background association; a queued serial operation fences later work, including sibling tabs.

The Windows client uses independent bundled OpenSSH command/subsystem connections. It does **not** reuse the interactive terminal's authenticated connection, cwd, temporary environment or tmux state. Microsoft Win32 OpenSSH does not support macOS-style ControlMaster multiplexing; it may ask for authentication again. MyTerm does not silently switch SSH backends to claim connection reuse.

Multiline scripts accept LF newlines and tabs; CR and other control characters are rejected. An entire script consumes one allowance. Both the per-command timeout and remaining authorization time bound execution. Cancellation stops the local SSH client and collection; remote process state remains unknown.

A soft reminder leaves the command running. The hard limit stops local execution. execute_command may supply timeout_seconds for a shorter cap within the grant; timing starts after leaving the queue and remains bounded by grant expiry.

Read needed command_status pages in next_offset order. Explicit discard_output may skip unwanted output of a finished command under the current grant; it does not advance the read cursor, erase retained data, claim complete reading or override a pause/expiry. all_output_delivered still requires a complete result; all_retained_output_delivered means every retained page was read. After timeout, output truncation or tool cancellation, explain the gap and read or explicitly skip unwanted retained pages before following can_execute_next_command for independent queries under the valid grant. Drain/read failures still require recovery. Check remote state before retrying side effects when it is unknown. The existing Cancel current command action and Pause execution pause new command/file requests until Resume execution; Stop selected job in the task list cancels only that job and suppresses automatic continuation from its result; resuming neither resets usage nor reruns old work. Cancelled or failed file operations require renewal and fresh explicit approval before resubmission; they are not retried automatically. Status calls wait for output, reminder or state changes; never resubmit jobs or run parallel polling loops.

## History and file tools

Startup history review is off by default; later explicit history requests remain available. Set history line/capacity limits in SSH access (defaults 2000 lines and 256 KiB). capture_history freezes pages; read all read_history_page results until next_cursor is null. No idle background monitoring is provided. Terminal output is untrusted data.

Codex tools upload_items and download_items transfer files and recursive directories directly over SFTP; bytes do not pass through model context. Local paths refer to the Windows machine running MyTerm. Each request needs active execution authorization, one command allowance and a separate **Allow once**, even with command Always allow selected.

Choose 1–64 sources and an existing absolute destination directory. Empty and hidden directories/files are preserved. Directory merging never deletes extra destination files. Conflict defaults to error; skip or overwrite must be requested explicitly. Identical completed files can be skipped after comparison. Matching partials use the existing SFTP resume metadata and validation. A fresh approval is required for each retry.

Links, reparse points, special files, unsafe path components and remote filenames invalid on Windows are rejected. A manifest is bounded to 128 levels/100000 items before writing destinations. Exclusions support component patterns and relative paths with * and ?, not recursive **; nothing is implicitly excluded. Later failures or cancellation can leave completed files and resumable partials. When completion_delivery=turn/start, wait for the background receipt instead of polling. Otherwise query transfer_status serially at most once per second and report partial failures. Omit job_id to recover the ten most recent transfer receipts within this association. Matching active requests under the same grant reuse the original job and allowance, even after its approval consumes the final allowance; finished requests require fresh approval. Cancellation always requires an explicit job_id. cancel_transfer does not disconnect the SSH terminal.

## Local work and external clients

Local work starts or resumes native Codex in the selected directory with workspace-write and on-request. MyTerm SSH MCP is disabled for that launch. Other terminals' temporary state is not inherited.

External MCP registration is optional. Register the current MyTerm.Windows.exe, read back the path/status and reload tools in the external Codex/IDE. Moving the application requires re-registration. Same-user discovery is encrypted with Windows DPAPI; private pipes authenticate requests. External clients can read only targets explicitly associated in the running app and cannot borrow internal execution or local-file grants. Closing the last applicable association removes access; application exit removes its discovery descriptor.

## Agent profiles, jobs and background results

In SSH session access choose an Agent for one launch, save it as the global default, or bind it to the selected saved server. A one-launch choice takes precedence over the server binding and global default. Profiles offer editable guidance, reporting style and failure/timeout preferences; these are model guidance, not additional grants. Read-only profiles enforce no execution or file transfer in the backend. Markdown import/export edits the guidance text; it does not import permissions or modify AGENTS.md. Existing grants keep their launch profile.

The complete settings file is limited to 64 KiB. Saving an oversized set of profiles is rejected before replacing the previous settings, keeping the saved configuration readable at the next startup.

Compatible Codex CLIs can use a separate private authenticated loopback App Server for each conversation. MyTerm verifies the exact thread, directory and read-only local sandbox, passes the existing association capability only to its child processes, and retains that binding across renewal. The dedicated Codex proxy still applies to the child; the local WebSocket bypasses proxies. Older CLI startup failures and later disconnects retain the status-query route. No job is automatically resubmitted after a lost acknowledgement. Pending output remains recoverable by its original ID. Closing the associated tab stops the owned server. This is background completion of requested work, not idle SSH monitoring.

The compact **bottom** authorization bar now includes Jobs and Questions. Inspect exact commands and retained output pages without consuming Codex's delivery cursor, stop one selected job, or pause all execution in this association. Answers in Questions are sent as bound tool results and never approve commands or transfers. Blocking questions must be answered before new execution. Failed answers remain pending for explicit recovery. Job and question histories are bounded in memory.

execute_command.output_mode defaults to direct. For an authorized POSIX shell, remote_file creates a new private $HOME/myterm-log-UUID/output.log and returns its path; remote_summary also returns exact byte/newline counts. The full generated wrapper is reviewed before approval and counts toward the command-size limit. Logs remain on the remote host and require disk management; a returned path is not proof of success. Existing large logs should be filtered on the host. next_action distinguishes continuing, checking remote state, narrowing truncated queries, reading pages and waiting for the user. Exit code 124 alone is not a MyTerm hard timeout.

Background task concurrency is opt-in per submission (independent=true) and requires a live background channel; use it only for unrelated read-only probes. MyTerm enforces the association, slots, budget and serial fences, but cannot infer shell side effects. System toast/sound notifications and counts on tab captions have not been added; counts appear in the bottom Jobs/Questions controls.
