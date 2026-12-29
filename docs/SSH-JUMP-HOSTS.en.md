# SSH jump-host requirements and troubleshooting

[简体中文](SSH-JUMP-HOSTS.zh-CN.md) · [User guide](../README.en.md)

For “this PC → jump A → jump B → target”, every relay must permit a connection to its next hop. Logging into one node does not establish that the complete route works.

| Check | Requirement |
| --- | --- |
| SSH entry | This PC or the preceding hop can reach the current node's SSH address and port, which need not be 22. |
| Next-hop network | Each relay can reach the next SSH port and resolve any hostname it uses. Check the route and both firewalls for that segment. |
| Authentication | Usernames, ports, keys, passwords or interactive authentication work independently at every hop and the final target. Accounts must be allowed to log in and prompts must complete. |
| TCP forwarding | Relays allow local TCP forwarding. `AllowTcpForwarding yes`, or `local` where supported, permits this type of hop; `remote` alone does not. |
| Forwarding prohibition | `DisableForwarding yes` blocks forwarding. Have the administrator inspect the effective restrictions for the account. |
| Destination limits | `PermitOpen` and key-level `permitopen` allow the requested next-hop name and port. Do not assume a hostname and its IP are interchangeable. |
| Keys and certificates | `no-port-forwarding`, `restrict`, certificate permissions, `Include`, `Match`, and account/group rules can restrict the route. |
| Identity and algorithms | Each server and the client need compatible algorithms and host-key verification. Do not bypass failures by disabling host checking or globally enabling obsolete algorithms. |

## Where to configure it

Forwarding options belong to the **jump server's sshd configuration**, not this PC's user `.ssh/config`. Linux commonly uses `/etc/ssh/sshd_config`; Windows commonly uses `%ProgramData%\ssh\sshd_config`. Check the files, includes and conditional blocks actually used by the service.

The server administrator can use `sshd -t` for syntax and `sshd -T` for effective settings. For `Match` rules, supply the actual user/source conditions with `-C`; use `-f` for a custom configuration file. Reload or restart the service as appropriate, then test a new connection. Appending another setting at the end of a file is insufficient.

Permit only the relay accounts and destinations needed. Pure relays do not require a Shell, PTY, SFTP, X11, agent forwarding, root login or a copy of the target's private key. The final target must allow the requested terminal or file-transfer service. Windows administrator accounts may use `%ProgramData%\ssh\administrators_authorized_keys`; verify the actual public-key file and its ACL.

References: [OpenSSH server configuration](https://man.openbsd.org/sshd_config.5), [key restrictions](https://man.openbsd.org/sshd.8#AUTHORIZED_KEYS_FILE_FORMAT), [Windows OpenSSH configuration](https://learn.microsoft.com/en-us/windows-server/administration/openssh/openssh-server-configuration).

## Connection tests and actual use

Windows MyTerm can check SSH authentication. A probe with a specified next hop additionally requests real forwarding and waits for that hop's SSH identification. Authentication, forwarding, final terminal input/output and SFTP are separate checks. The first two do not establish that subsequent authentication, the remote Shell or SFTP works, and cannot replace actual multi-hop use.

| Symptom | First checks |
| --- | --- |
| `administratively prohibited` | TCP forwarding, destination and key restrictions at the failing relay, which need not be the first hop. |
| `Connection refused` | Address, port, listening service and firewall rejection at the relevant node. |
| Timeout, no route, name-resolution failure | Routing, DNS, firewalls and addresses on that connection segment. |
| `Permission denied` | Username, account status and authentication at the failing node. |
| Disconnect during authentication or intermittent refusal | Interactive authentication waits, connection rate/concurrency limits and server logs. |
| `Connection closed by UNKNOWN port 65535` | Earlier jump/proxy errors; do not change the target port to 65535 based on this line. |

Enable that connection's SSH debug output to locate the failing stage, and have the administrator correlate server logs. These are investigation leads, not diagnoses from the last line alone. MyTerm passwords and proxy options cannot bypass server policy. Do not attach passwords, private keys or complete private connection inventories to feedback.
