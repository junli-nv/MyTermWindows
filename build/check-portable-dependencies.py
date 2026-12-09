"""Audit PE import/delay-import closure without consulting installed VC/.NET/OpenSSH.

This checks imported libraries, not dynamic LoadLibrary calls or every Windows SKU.
Only baseline Windows DLLs/API sets may be supplied by the OS; other imports must
be beside the importing component or at the package root. Output has no host data.
"""
import json
import struct
import sys
from pathlib import Path

SYSTEM = set("""advapi32.dll avrt.dll bcrypt.dll bcryptprimitives.dll cabinet.dll
cfgmgr32.dll clbcatq.dll combase.dll comctl32.dll comdlg32.dll credui.dll crypt32.dll
cryptbase.dll cryptnet.dll cryptsp.dll d2d1.dll d3d9.dll d3d11.dll d3d12.dll
d3dcompiler_47.dll dbghelp.dll dcomp.dll dnsapi.dll dsound.dll dwmapi.dll dwrite.dll
dxcore.dll dxgi.dll dxva2.dll gdi32.dll gdiplus.dll hid.dll imagehlp.dll imm32.dll
iphlpapi.dll icu.dll kernel32.dll kernelbase.dll magnification.dll mpr.dll mscoree.dll
msimg32.dll msvcrt.dll ncrypt.dll netapi32.dll normaliz.dll ntdll.dll ole32.dll
oleacc.dll oleaut32.dll opengl32.dll powrprof.dll profapi.dll propsys.dll psapi.dll
rpcrt4.dll rsaenh.dll runtimeobject.dll secur32.dll setupapi.dll shell32.dll
shlwapi.dll shcore.dll sspicli.dll ucrtbase.dll uiautomationcore.dll urlmon.dll
user32.dll userenv.dll usp10.dll uxtheme.dll version.dll wer.dll windowscodecs.dll
winhttp.dll wininet.dll winmm.dll winscard.dll winspool.drv wintrust.dll wldap32.dll
wldp.dll ws2_32.dll wtsapi32.dll xmllite.dll""".split())


def imports(path):
    data = path.read_bytes()
    if data[:2] != b"MZ":
        raise ValueError("Not PE: " + path.name)
    nt = struct.unpack_from("<I", data, 60)[0]
    count = struct.unpack_from("<H", data, nt + 6)[0]
    optional = nt + 24
    size = struct.unpack_from("<H", data, nt + 20)[0]
    pe64 = struct.unpack_from("<H", data, optional)[0] == 0x20B
    directories = optional + (112 if pe64 else 96)
    image_base = struct.unpack_from("<Q" if pe64 else "<I", data, optional + (24 if pe64 else 28))[0]
    sections = [struct.unpack_from("<IIII", data, optional + size + 40*i + 8) for i in range(count)]

    def offset(rva):
        for virtual_size, address, raw_size, raw_pointer in sections:
            if address <= rva < address + max(virtual_size, raw_size):
                return rva - address + raw_pointer
        raise ValueError("Unmapped RVA in " + path.name)

    def name(rva):
        at = offset(rva)
        return data[at:data.index(0, at)].decode("ascii").lower()

    found = set()
    for index, width in [(1, 20), (13, 32)]:
        rva, length = struct.unpack_from("<II", data, directories + index * 8)
        if not rva:
            continue
        at = offset(rva)
        for pos in range(at, at + length, width):
            values = struct.unpack_from("<" + "I" * (width // 4), data, pos)
            if not any(values):
                break
            target = values[3] if index == 1 else values[1] - (0 if values[0] & 1 else image_base)
            found.add(name(target))
    return sorted(found)


root = Path(sys.argv[1]).resolve()
files = sorted(p for p in root.rglob("*") if p.suffix.lower() in (".dll", ".exe") and "ssh-fixture-" not in str(p) and "InputFixture" not in p.name and "tmux-fixture-" not in str(p))
report = {"scope": "Static PE imports and delay imports; baseline OS DLL allowlist, no installed runtime lookup", "passed": True, "components": []}
for path in files:
    # Runtime alternate-architecture directories are inspected in their own scope.
    local = {p.name.lower() for p in path.parent.iterdir() if p.is_file()}
    local.update(p.name.lower() for p in root.iterdir() if p.is_file())
    required = imports(path)
    missing = [n for n in required if n not in local and n not in SYSTEM and not n.startswith(("api-ms-win-", "ext-ms-win-"))]
    report["components"].append({"file": path.relative_to(root).as_posix(), "imports": required, "missing": missing})
    report["passed"] &= not missing
target = Path(sys.argv[2])
target.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
if not report["passed"]:
    for component in report["components"]:
        if component["missing"]:
            print(component["file"], component["missing"])
    raise SystemExit("FAIL portable dependency closure")
print("PASS portable static/delay import closure:", len(files), "components; no external OpenSSH/VC/.NET library required")
