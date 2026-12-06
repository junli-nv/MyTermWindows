# macOS / Windows parity audit (2026-12-06)

[简体中文](PARITY-AUDIT-2026-12-06.zh-CN.md) · [Earlier checklist](PARITY.en.md)

**Windows 0.5 has not fully matched the earlier macOS implementation. Gaps include previous omissions and changes in 3.5.4–3.5.5. Seven settings categories do not establish option, default or interaction parity.**

## Baselines and method

- Windows: source version 0.5.0, installed version 0.5.0.0; previous published commit `459a93ec01ac52197dc1a5509cb588e7bf0ecb1c`.
- The previously downloaded macOS reference was **3.5.3 (215)**; its features were not all ported.
- Latest published macOS: [3.5.5 (217)](https://github.com/junli-nv/MyTerm/releases/tag/v3.5.5), tag commit `2efa5c8a319158d5d601c6ce92e0816a4d105a36`.
- Inspected main commit `3019c6d4dc9747f0bb56c92ce5bdae4643ccfcad`: only two development-context documents differ from the release; application code matches. There are 59 added/modified/deleted files against the older reference directory.
- Method: GitHub release/API inspection, pinned source downloads, file hashes, Windows source review and existing Windows validation records. This audit did not execute the macOS app or rerun both complete suites. Presence is not exhaustive runtime verification.

## New gaps introduced by the macOS update

| Item | macOS 3.5.4–3.5.5 | Windows 0.5 | Priority |
| --- | --- | --- | --- |
| SSH-first conversation launch | Select SSH, then create/select a conversation; default per-SSH filter, All and search | SSH starts a new Codex directly; native resume exists only under local work, with no SSH conversation index | High |
| Independent conversation management | Search, SSH filter, create, native rename, refresh, remove MyTerm record only | No management UI, persistent index or native title synchronization | High |
| Stable server associations | Saved-server IDs survive reconnects; associate only after successful launch; prevent concurrent duplicate thread tabs | Temporary MCP binding to the live tab UUID only | High |
| Cross-target continuation/banner | Previous/current target warning; fixed current SSH/host/disconnection banner | No equivalent conversation-reuse workflow or fixed target banner | High |
| Missing history versus other errors | Explicit not-found offers retry/new independent conversation; timeouts/permission/proxy errors do not mean deletion; no automatic replacement | No thread/read preflight or matching error model | High |
| Conversation cwd/migration | Independent directories, future storage root, stable old cwd on rename, v1/v2 backups and matching 32 MiB limits | One local Codex directory; no compatible conversation index/migration | Medium |
| Remount focus | Fix active-terminal remount focus while preserving editors/inactive panes | Selection-triggered focus only; equivalent remount scenarios unverified, not a confirmed identical Windows defect | Medium; reproduce first |
| PTY finalization | Lost-event recovery, exact status, drained output, one callback, cancel/restart isolation | Different Windows process-handle wait architecture; equivalent race/stress checks still needed, not a direct SwiftTerm patch port | High validation item |

**Manual Codex cluster/folder management is no longer the correct new target.** Current macOS removes those controls and retains legacy organization for compatibility. Match SSH-based conversation management. This differs from the standalone chat sidebar removed at the user's request, which stays removed.

## Earlier macOS functionality still unmatched

| Item | Windows status and gap | Priority |
| --- | --- | --- |
| In-tab Codex execution controls | MCP execution/pages/cancel/limits exist; approvals use modal dialogs, renewal uses global configuration. Missing fixed-height execution bar, Details and in-tab cancel/settings/renewal | High |
| Execution completeness rules | truncated/all_output_delivered exist, but no equivalent incomplete_reason, blocking of subsequent commands after unread/incomplete results, or renewal cancelling old jobs. Renew currently updates preferences/expiry/count only | High |
| Execution defaults/polling | 15 minutes/20 commands versus macOS 60/300; immediate status response versus bounded waits up to 20 seconds; UTF-16 character offsets versus byte offsets | Medium |
| Approval modes | macOS offers session Always Allow; Windows retains individual confirmation. Explicit behavioral difference; this audit does not change permission boundaries | Separate design |
| SSH transport reuse/queue | SFTP/commands establish independent SSH connections; macOS reuses authenticated ControlMaster and serializes per transport. Windows queues are per Codex association | High; Windows-specific design |
| Codex file transfer | No upload_items/download_items/transfer_status/cancel_transfer. Manual SFTP does not provide MCP transfers, per-transfer confirmation or transfer scope rules | High |
| External MCP | No external Codex/IDE registration and shared-session discovery flow; current private helper serves internal launches | Medium |
| History options/meaning | Pagination exists, initial line/byte settings absent. Windows checkbox is a hard history-access boundary; macOS treats it as startup-reading intent and permits later explicit requests. Requires an explicit design, not silent access expansion | Medium |
| Terminal history search | No buffer search bar, next/previous, case/whole-word/regex workflow. Server-list filtering is unrelated | High |
| Splits/moving/broadcast | No nested horizontal/vertical splits, retained proportions, pane moves/detach, split shortcuts or explicitly targeted single-line broadcast | Medium |
| Tabs/workspaces | Rename/duplicate/switch/close exist; no drag reorder, environment labels/identity colors, saved tab collections or exit snapshots. Terminal color overrides are not tab identity labels | Medium |
| Server grouping | Group fields and list filtering exist; no equivalent collapsible two-level tree, drag grouping and full management interactions | Medium |
| SFTP layout | Separate window only; no inline panel, divider, pop-out/dock preserving state, or OS file dragging | Medium |
| SFTP reliability | Recursive/batch/progress/cancel/staged commit exist; missing metadata-validated resume, Overwrite/Skip All, rates, fallback backup/rollback without posix-rename. Depth bound 64 versus 128; both bound traversal and avoid links | High |
| Terminal transfer protocols | No trzsz, ZMODEM, terminal-drop initiation or related resume/cancel flows | Medium |
| Live forwarding controls | Editable -L/-R/-D; missing individual authenticated-start status/error/disable/retry and preservation of primary SSH on listener failures | High |
| Password-management details | Encrypted save/update/copy/delete exist; missing custom names, association lists, reveal with automatic hiding, clear-all and editor show/hide | Medium |
| Shared jump editing | Reusable library/snapshots exist; missing affected-session preview before shared changes and complete save-independent workflow | Medium |
| Appearance/default interactions | Basic themes/ANSI/highlighting exist; no opacity; integer font 8–40 versus 5–36 in 0.5 steps. Defaults are drag/menu versus single-click-word/right-click paste | Medium |
| Backup/config interchange | Connection JSON import/export and SSH alias import only; no complete encrypted preference backup/restore, OpenSSH export, session snapshots or macOS migration | Medium |
| In-app updating | Manual download/developer replacement script only; no stable-release check, validated download, rollback/restart product workflow | Medium |

## Existing foundations

Seven settings categories and bilingual UI, basic themes/fonts/ANSI/highlighting, history logs/limits, encrypted SSH passwords, key import/public-key copy, detailed jumps, SSH proxies, forwarding arguments, basic SFTP, native local Codex with child-only HTTP/SOCKS5 proxy, and selected-tab MCP output/command channels exist. Mark these as foundational/partial parity rather than treating all details above as complete.

Windows X11 parameters exist but actual graphics remain unverified. Successful real password-authenticated login, Windows 10/11 desktops, physical IMEs/trackpads and broad tmux/long Codex repaint acceptance cannot be inferred from existing automation. DPAPI, ConPTY and Windows shortcuts require matching user outcomes rather than copying macOS internals.

## Proposed order

1. Correct completion claims; prioritize execution completeness/cancellation/renewal, fixed execution controls and real failure regressions.
2. Implement 3.5.5 SSH conversation selection/management, continuation/error classification and current-target banner; retain removal of the standalone chat sidebar.
3. Add SFTP resume/conflicts/transport-reuse design, live forwarding and terminal search.
4. Complete splits/workspaces, backups/updating, credential/appearance details, terminal transfer protocols and external integration.

## Evidence

- macOS pinned release: [Codex guide](https://github.com/junli-nv/MyTerm/blob/2efa5c8a319158d5d601c6ce92e0816a4d105a36/docs/CODEX-INTEGRATION.en.md), [user guide](https://github.com/junli-nv/MyTerm/blob/2efa5c8a319158d5d601c6ce92e0816a4d105a36/README.en.md), CodexConversationPicker.swift, CodexClusterCatalog.swift, CodexThreadClient.swift, CodexBridge.swift, CredentialSettingsView.swift, ThemePreferences.swift, vendor/SwiftTerm/Sources/SwiftTerm/LocalProcess.swift.
- Windows: src/CodexConnectionWindow.cs, CodexIntegration.cs, CodexSshAssociation.cs, CodexExecutionPreferences.cs, MainWindow.cs, SftpClient.cs, SftpWindow.cs, CredentialWindow.cs, ConnectionLibraries.cs, ProfileDialog.cs, AppSettings.cs, Terminal/terminal.js, TerminalPane.cs, ConPtySession.cs.

This audit changes documentation only: no application changes, rebuild, installation replacement or new Release publication.
