param([Parameter(Mandatory=$true)][string]$FixtureProfile)
$ErrorActionPreference='Stop'
@'
from pathlib import Path
import json,shlex,subprocess,sys
spec=Path(sys.argv[1]).resolve();root=Path.cwd().resolve()
data=json.loads(spec.read_text(encoding='utf-8-sig'));pub=Path(data['PublicKeyFile']).resolve()
if not pub.parent.is_relative_to(root/'build') or not pub.parent.name.startswith('private-'):
    raise SystemExit('Not an isolated test key directory')
key=pub.read_text(encoding='utf-8').strip()
if not key.startswith('ssh-ed25519 ') or not key.endswith('MyTerm-one-time-regression') or '\n' in key:
    raise SystemExit('Unexpected temporary key')
p=data['Profile'];private=pub.parent/'id_ed25519'
command=('set -eu; temp=$(mktemp "$HOME/.ssh/.myterm-key.XXXXXX"); '
    'trap \'rm -f "$temp"\' EXIT; awk -v key='+shlex.quote(key)+
    ' \'$0 != key\' "$HOME/.ssh/authorized_keys" >"$temp"; '
    'cat "$temp" >"$HOME/.ssh/authorized_keys"; ! grep -Fqx -- '+
    shlex.quote(key)+' "$HOME/.ssh/authorized_keys"')
args=['C:/Windows/System32/OpenSSH/ssh.exe','-F',p['ConfigFile'],'-i',str(private),
    '-o','BatchMode=yes','-o','IdentitiesOnly=yes','-o','StrictHostKeyChecking=yes',
    '-p',str(p.get('Port',22)),'-l',p['User'],'--',p['Host'],command]
result=subprocess.run(args,stdout=subprocess.PIPE,stderr=subprocess.PIPE,timeout=30)
if result.returncode:raise SystemExit('Temporary key cleanup failed; private fixture retained')
private.unlink();pub.unlink()
print('PASS exact temporary authorized key removed and local synthetic private key deleted')
'@ | python - $FixtureProfile
if($LASTEXITCODE -ne 0){throw 'Temporary Linux fixture cleanup failed'}
