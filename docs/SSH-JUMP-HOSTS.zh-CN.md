# SSH 跳板机条件与排查

[English](SSH-JUMP-HOSTS.en.md) · [使用说明](../README.zh-CN.md)

对于“本机 → 跳板 A → 跳板 B → 目标机”，每一级中转都要允许连到它的下一跳。某一级能登录，不代表整条链路可用。

| 检查项 | 要求 |
| --- | --- |
| SSH 入口 | 本机或前一跳能连接当前节点的 SSH 地址和端口；不一定是 22。 |
| 下一跳网络 | 当前跳板能访问下一跳 SSH 端口；若使用域名，由承担该段连接的跳板正确解析。检查对应路由和两侧防火墙。 |
| 各级认证 | 每一级及最终目标的用户名、端口、密钥、密码或交互认证分别正确；账号未被锁定，提示能正常完成。 |
| TCP 转发 | 中转节点允许本地 TCP 转发。`AllowTcpForwarding yes` 或支持该值的 `local` 可用于此类跳转；仅开放 `remote` 不够。 |
| 转发禁令 | `DisableForwarding yes` 会禁止转发；需要管理员核对该账号的最终有效限制。 |
| 目的地限制 | `PermitOpen` 和密钥的 `permitopen` 须允许下一跳实际请求的名称及端口；域名和 IP 不应视为可以互换。 |
| 密钥与证书 | `authorized_keys` 的 `no-port-forwarding`、`restrict`，证书权限，以及 `Include`、`Match`、账号/组规则都会影响结果。 |
| 主机身份与算法 | 各级服务器须与客户端有兼容算法，并完成主机密钥验证。不要通过关闭主机校验或全局启用过时算法来规避错误。 |

## 配置在哪里

这些转发选项属于**跳板服务器的 sshd 配置**，不是本机用户的 `.ssh/config`。Linux 通常使用 `/etc/ssh/sshd_config`；Windows 通常使用 `%ProgramData%\ssh\sshd_config`。以服务实际使用的文件、包含文件和条件块为准。

由服务器管理员运行 `sshd -t` 检查语法，使用 `sshd -T` 查看有效值；存在 `Match` 时结合 `-C` 提供实际用户和来源条件，自定义配置文件使用 `-f`。修改后按对应系统方式重新加载或重启服务，并建立新连接测试。不要只在文件末尾重复追加配置。

只需对中转账号和必要目的地开放，不要求对所有用户和目标放开转发。纯中转节点不必开放 Shell、PTY、SFTP、X11、agent 转发或 root 登录，也不需要复制目标私钥到跳板。最终目标如果需要终端或文件传输，则须允许对应服务。Windows 管理员账号还可能使用 `%ProgramData%\ssh\administrators_authorized_keys`，需要核对实际公钥文件和 ACL。

参考：[OpenSSH 服务端配置](https://man.openbsd.org/sshd_config.5)、[密钥限制](https://man.openbsd.org/sshd.8#AUTHORIZED_KEYS_FILE_FORMAT)、[Windows OpenSSH 配置](https://learn.microsoft.com/en-us/windows-server/administration/openssh/openssh-server-configuration)。

## 测试连接与实际使用

Windows MyTerm 能检查 SSH 认证；指定下一跳的探测还会真实请求转发并等待下一跳的 SSH 标识。单节点认证、转发探测、最终终端输入输出及 SFTP 是不同层次的验证。前两项通过仍不能证明后续认证、远端 Shell 或 SFTP 服务一定正常，也不能替代多级链路的实际使用。

| 现象 | 优先排查 |
| --- | --- |
| `administratively prohibited` | 报错所处中转节点的 TCP 转发、目的地和密钥限制，不能只检查第一跳。 |
| `Connection refused` | 对应节点的地址、端口、服务监听和防火墙拒绝。 |
| 超时、无路由、解析失败 | 对应连接段的路由、DNS、防火墙及地址。 |
| `Permission denied` | 失败节点的用户名、账号状态和认证方式。 |
| 认证期间断开或间歇性拒绝连接 | 交互认证等待、连接速率/并发限制及服务端日志。 |
| `Connection closed by UNKNOWN port 65535` | 继续查看更早的跳板或代理错误，不要据此把目标端口改成 65535。 |

可开启该连接的 SSH 调试输出定位失败阶段，并由管理员结合服务器日志核对。以上是排查线索，不能单凭最后一行就确定原因。MyTerm 的密码、代理设置不能绕过服务端策略；不要在反馈中附带密码、私钥或完整私人连接清单。
