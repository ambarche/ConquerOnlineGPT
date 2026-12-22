"""Read-only: find which original patches hold the NewGeneration client files.

Lists every patch archive and hashes matching members in memory. Runs no patch
or client file and writes nothing to disk. Prints JSON.
"""
import hashlib
import json
import subprocess
import sys
from pathlib import Path

UNRAR = r'C:\Program Files\WinRAR\UnRAR.exe'
CLIENTS = Path(r'D:\CQ GPT\conqer clients')
PATCHES = CLIENTS / 'enzf_5000_5999'
CLIENT = CLIENTS / '-NewGeneration-'
WANT = sys.argv[1:] or [
    'Conquer.exe', 'Chat.dll', 'GameData.dll', 'RoleView.dll', 'Assist.dll', 'mfcm90.dll', 'NdSafeDll.dll',
    'C3_CORE_DLL.dll', 'graphic.dll', 'GraphicData.dll', 'TqPackage.dll', 'DataThread.dll', 'GameInput.dll',
    'GameRole.dll', 'Net.dll', 'ndist.dll', 'NDSound.dll', 'msvcp60.dll', 'Server.dat']


def sha(data):
    return hashlib.sha256(data).hexdigest().upper()


def unrar(*args):
    return subprocess.run([UNRAR, *map(str, args)], capture_output=True, stdin=subprocess.DEVNULL)


client = {}
for name in WANT:
    file = next(CLIENT.rglob(name), None)
    if file is None:
        sys.exit(f'{name} is not in {CLIENT}')
    client[name.lower()] = sha(file.read_bytes())

found = {name: [] for name in client}
unreadable = []
for patch in sorted(PATCHES.glob('*.exe')):
    listing = unrar('lb', '-p-', patch)
    if listing.returncode:
        unreadable.append(patch.name)
        continue
    for member in listing.stdout.decode('mbcs', 'replace').splitlines():
        name = member.replace('/', '\\').rsplit('\\', 1)[-1].lower()
        if name in client:
            data = unrar('p', '-inul', '-p-', patch, member).stdout
            found[name].append((patch.name, member, sha(data) if data else 'UNREADABLE'))

print(json.dumps({
    'unreadablePatches': unreadable,
    'files': {name: {
        'clientSha256': digest,
        'patchesContaining': len(found[name]),
        'identicalIn': [f'{patch}:{member}' for patch, member, value in found[name] if value == digest],
    } for name, digest in client.items()},
}, indent=1))
