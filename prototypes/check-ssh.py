"""Current-user loopback-only native renderer acceptance. Never reads saved profiles."""
from pathlib import Path
import getpass
import json
import os
import shutil
import socket
import subprocess
import time
import uuid

ROOT = Path(__file__).resolve().parent.parent
OUTPUT = ROOT / 'dist/NativePrototype/native'
FIXTURE = ROOT / ('dist/NativePrototype/SSH fixture ' + uuid.uuid4().hex)
BIN = Path(os.environ['SystemRoot']) / 'System32/OpenSSH'
STABLE = ROOT / 'dist/portable-v1.0.1/MyTermWindows'
SERVERS = []
LOGS = []

def run(args):
    return subprocess.run([str(a) for a in args], check=True, capture_output=True, text=True)

def quote(path):
    return '"' + str(path).replace('\\', '/') + '"'

def listening(port):
    try:
        with socket.create_connection(('127.0.0.1', port), timeout=.15):
            return True
    except OSError:
        return False

def main():
    FIXTURE.mkdir(parents=True)
    try:
        run(['icacls.exe', FIXTURE, '/inheritance:r', '/grant:r', '*S-1-5-18:(OI)(CI)F', '*S-1-5-32-544:(OI)(CI)F'])
        host, client = FIXTURE/'host', FIXTURE/'client'
        for key in (host, client):
            run([BIN/'ssh-keygen.exe', '-q', '-t', 'ed25519', '-N', '', '-f', key])
        authorized = FIXTURE/'authorized_keys'
        shutil.copyfile(str(client)+'.pub', authorized)
        ports = []
        for i in range(4):
            with socket.socket() as sock:
                sock.bind(('127.0.0.1', 0))
                port = sock.getsockname()[1]
            ports.append(port)
            config = FIXTURE/f'sshd-{i}.conf'
            config.write_text(f'Port {port}\nListenAddress 127.0.0.1\nHostKey {quote(host)}\nAuthorizedKeysFile {quote(authorized)}\nPidFile {quote(FIXTURE / str(i))}\nStrictModes no\nPubkeyAuthentication yes\nPasswordAuthentication no\nAllowTcpForwarding yes\nSubsystem sftp internal-sftp\nAllowUsers {getpass.getuser()}\nLogLevel ERROR\n', encoding='utf-8')
            log = open(FIXTURE/f'sshd-{i}.log', 'w', encoding='utf-8')
            LOGS.append(log)
            server = subprocess.Popen([str(BIN/'sshd.exe'), '-D', '-e', '-f', str(config)], stdout=log, stderr=log, creationflags=subprocess.CREATE_NO_WINDOW)
            SERVERS.append(server)
            limit = time.monotonic()+8
            while not listening(port):
                if server.poll() is not None or time.monotonic()>limit:
                    raise RuntimeError('Loopback SSH server failed to start')
                time.sleep(.05)
        fields = (str(host)+'.pub')
        public = Path(fields).read_text().split()
        known = FIXTURE/'known_hosts'
        known.write_text(''.join(f'[127.0.0.1]:{port} {public[0]} {public[1]}\n' for port in ports), encoding='utf-8')
        config = FIXTURE/'SSH config with spaces'
        names = ('gate-a','gate-b','gate-c','test-target')
        config.write_text(''.join(f'Host {name}\n HostName 127.0.0.1\n Port {port}\n' for name, port in zip(names, ports))+f'Host *\n User {getpass.getuser()}\n IdentityFile {quote(client)}\n IdentitiesOnly yes\n UserKnownHostsFile {quote(known)}\n StrictHostKeyChecking yes\n BatchMode yes\n ConnectTimeout 5\n ConnectionAttempts 1\n LogLevel ERROR\n', encoding='utf-8')
        source=FIXTURE/'原生终端 payload.bin';source.write_bytes(os.urandom(150123))
        downloads, uploads, home = (FIXTURE/name for name in ('downloads','uploads','home'))
        for directory in (downloads, uploads, home):
            directory.mkdir()
        (home/'.trzsz.conf').write_text('DefaultDownloadPath = '+str(downloads).replace('\\','/')+'\n', encoding='utf-8')
        fixture=FIXTURE/'fixture.json'
        fixture.write_text(json.dumps({key:str(value) for key,value in dict(config=config,helper=STABLE/'MyTerm.Askpass.exe',trzsz=STABLE/'Transfer/trzsz.exe',sender=STABLE/'Transfer/tsz.exe',directory=FIXTURE,source=source,uploads=uploads,downloads=downloads,home=home).items()},ensure_ascii=False), encoding='utf-8')
        for name in ('prototype-failure.txt','native-ssh-checks.txt','native-ssh-failure-output.json'):
            (OUTPUT/name).unlink(missing_ok=True)
        result=subprocess.run([str(OUTPUT/'MyTerm.NativePrototype.exe'),'--fixture='+str(fixture)],cwd=OUTPUT,timeout=120)
        if result.returncode:
            raise RuntimeError('Native SSH prototype failed; inspect local failure report')
        for _ in range(50):
            connections=run(['netstat.exe','-ano','-p','tcp']).stdout
            active=[line for line in connections.splitlines() if 'ESTABLISHED' in line and any(f'127.0.0.1:{p} ' in line for p in ports)]
            if not active:
                break
            time.sleep(.1)
        else:
            raise RuntimeError('Native fixture left established SSH connections after close')
        with (OUTPUT/'native-ssh-checks.txt').open('a',encoding='utf-8') as report:
            report.write('PASS closing native windows leaves no established fixture SSH connections\n')
        print((OUTPUT/'native-ssh-checks.txt').read_text(encoding='utf-8'))
    finally:
        for server in SERVERS:
            if server.poll() is None:
                # These exact PIDs were launched above by this fixture, never the system service.
                subprocess.run(['taskkill.exe','/PID',str(server.pid),'/T','/F'],capture_output=True,creationflags=subprocess.CREATE_NO_WINDOW)
            server.wait(timeout=5)
        for log in LOGS:
            log.close()
        resolved = FIXTURE.resolve()
        if not resolved.is_relative_to((ROOT/'dist/NativePrototype').resolve()):
            raise RuntimeError('Refusing cleanup outside native prototype fixture directory')
        for attempt in range(30):
            try:
                shutil.rmtree(resolved)
                break
            except PermissionError:
                if attempt == 29:
                    raise
                time.sleep(.1)

if __name__ == '__main__':
    main()
