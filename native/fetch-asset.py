"""vcpkg asset provider for environments with unavailable WinHTTP downloads.

Uses the original HTTPS URL and mandatory vcpkg SHA512; no credentials or
global proxy configuration are changed. See Microsoft's asset caching API.
"""
import hashlib
import os
import pathlib
import sys
import urllib.parse
import urllib.request

url, expected, destination = sys.argv[1:]
parts = urllib.parse.urlsplit(url)
if parts.scheme != "https" or parts.username or parts.password:
    raise SystemExit("Only anonymous HTTPS build assets are supported")
if len(expected) != 128 or any(c not in "0123456789abcdefABCDEF" for c in expected):
    raise SystemExit("Missing SHA512")
path = pathlib.Path(destination)
temporary = path.with_name(path.name + ".myterm-download")
digest = hashlib.sha512()
try:
    with urllib.request.urlopen(url, timeout=120) as response, temporary.open("wb") as stream:
        while data := response.read(1024 * 1024):
            digest.update(data)
            stream.write(data)
    if digest.hexdigest().lower() != expected.lower():
        raise RuntimeError("Build asset SHA512 mismatch")
    os.replace(temporary, path)
finally:
    temporary.unlink(missing_ok=True)
