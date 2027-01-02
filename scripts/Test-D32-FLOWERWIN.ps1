# D32-FLOWERWIN: the Flowers Ranking window (355). Confirm has a place, no label lies on a button. Reads a copy of the client, writes only to TEMP.
param([string]$Client = 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client',
      [string]$Patch = 'D:\CQ GPT\ClientCandidates\5987-Repair-Isolated-20261217\5986')
$ErrorActionPreference = 'Stop'
$tmp = Join-Path $env:TEMP ('d32-flowerwin-' + [Guid]::NewGuid().ToString('N')); [void](New-Item -ItemType Directory $tmp)
$code = @"
import os, re, struct, subprocess, sys
tool, client, patch, tmp = sys.argv[1:5]; out = os.path.join(tmp, 'out'); bad = 0
def check(ok, text):
    global bad
    print(('PASS ' if ok else 'FAIL ') + text); bad += not ok
def read(*p):
    with open(os.path.join(*p), 'rb') as f: return f.read()
def parts(b): return {m[1].decode('latin1'): dict(re.findall(r'(?m)^(\w+)=([^\r\n]*)', m[2].decode('latin1'))) for m in re.finditer(rb'(?m)^\[([^\]\r\n]+)\][^\n]*\n((?:(?!\[)[^\n]*(?:\n|$))*)', b)}
exe = read(client, 'Conquer.exe'); at = 0x4A4ADB - 0x401000 + 1024
check(exe[at:at + 5] == b'\x68' + struct.pack('<I', 1537), 'Conquer.exe binds the number 1537 in window 355')
def run(folder, to): return subprocess.run([sys.executable, '-B', tool, folder, to], capture_output=True, text=True)
r = run(patch, out); check(r.returncode == 0, 'flower_window.py makes the files from patch 5986 ' + r.stderr.strip()[-200:])
if r.returncode: sys.exit(1)
ani = parts(read(client, 'ani', 'Control.Ani'))
def art(name):  # the part of a DXT3/DXT5 or 32 bit picture that is drawn: left, top, right, bottom
    b = read(client, *ani[name]['Frame0'].split('/')); h, w = struct.unpack_from('<II', b, 12); four = b[84:88]; seen = []
    if four in (b'DXT3', b'DXT5'):
        for k in range(w // 4 * (h // 4)):
            a = b[128 + 16 * k:136 + 16 * k]
            if four == b'DXT3': al = [(a[i // 2] >> 4 * (i % 2) & 15) * 17 for i in range(16)]
            else:
                p, q = a[:2]; t = [p, q] + ([((7 - i) * p + i * q) // 7 for i in range(1, 7)] if p > q else [((5 - i) * p + i * q) // 5 for i in range(1, 5)] + [0, 255]); v = int.from_bytes(a[2:], 'little'); al = [t[v >> 3 * i & 7] for i in range(16)]
            seen += [(k % (w // 4) * 4 + i % 4, k // (w // 4) * 4 + i // 4) for i in range(16) if al[i] > 60]
    elif four == b'\0\0\0\0' and len(b) >= 128 + 4 * w * h: seen = [(i % w, i // w) for i in range(w * h) if b[131 + 4 * i] > 60]
    else: raise SystemExit('Unknown picture %s %s' % (name, four))
    return min(x for x, _ in seen), min(y for _, y in seen), max(x for x, _ in seen), max(y for _, y in seen)
LABELS, NUMBERS, BUTTONS, HEADS = range(1582, 1590), (1507, 1508, 1034, 1509, 1032, 1033, 1030, 1031), (2025, 2026, 2027, 2028, 1568), range(1037, 1042)
MOVED = {**{i: (0, -5) for i in (1582, 1584, 1586, 1588, 1507, 1034, 1032, 1030)}, **{i: (0, -4) for i in (1583, 1585, 1587, 1589, 1508, 1509, 1033, 1031)}, 1037: (-9, 0)}
def place(g, i): return tuple(int(g['355-%d' % i][k]) for k in 'xywh')
def drawn(g, i): x, y, _, _ = place(g, i); a, b, c, d = art(g['355-%d' % i]['AniSection']); return x + a, y + b, x + c, y + d
def box(g, i): x, y, w, h = place(g, i); return x, y, x + w - 1, y + h - 1
def lies(a, b): return a[0] <= b[2] and b[0] <= a[2] and a[1] <= b[3] and b[1] <= a[3]
def faults(g):
    labels = {i: drawn(g, i) for i in LABELS}; heads = {i: drawn(g, i) for i in HEADS}; buttons = {i: box(g, i) for i in BUTTONS}; numbers = {i: box(g, i)[:3] + (box(g, i)[1] + 11,) for i in NUMBERS}
    top = {**labels, **numbers}; pairs = [(i, j) for i in top for j in buttons if lies(top[i], buttons[j])]
    both = list({**top, **heads}.items()); return pairs + [(i, j) for k, (i, a) in enumerate(both) for j, b in both[k + 1:] if lies(a, b)]
for name in ('GUI.ini', 'GUI800X600.ini'):
    old, new = read(patch, 'ini', name), read(out, 'ini', name); a, b = parts(old), parts(new)
    check('355-1537' not in a and a['355-2']['x'] == '260', name + ': before, Confirm has a place only under its old number')
    check(place(b, 1537) == place(a, 2) == place(b, 2) == (260, 368, 63, 21), name + ': Confirm stands at 260, 368, beside Senders Today')
    check(not lies(box(b, 1537), box(b, 2024)), name + ': Confirm does not lie on Senders Today')
    was, now = faults(a), faults(b); check(was and not now, '%s: %d places on top of each other before, now %d %s' % (name, len(was), len(now), now[:4]))
    want = {k: dict(v) for k, v in a.items()}; want['355-1537'] = a['355-2']
    for i, (x, y) in MOVED.items(): c = want['355-%d' % i]; c['x'] = str(int(c['x']) + x); c['y'] = str(int(c['y']) + y)
    check(b == want and new.count(b'[355-1537]') == 1, name + ': nothing else changed in %d sections' % len(a))
    lines = lambda t: [l for l in t.split(b'\n')]; check(len(lines(new)) - len(lines(old)) == 7 and new.count(b'\r\n') - old.count(b'\r\n') == (7 if b'\r\n' in old else 0), name + ': only seven lines more, the same line ends')
r = run(out, os.path.join(tmp, 'no')) if os.path.isdir(out) else r
check(r.returncode != 0 and 'Not the file of patch 5986' in r.stderr and not os.path.exists(os.path.join(tmp, 'no')), 'a changed file is refused and nothing is written')
print('D32-FLOWERWIN: %s' % ('%d FAILED' % bad if bad else 'all passed')); sys.exit(bad > 0)
"@
try { [IO.File]::WriteAllText("$tmp\test.py", $code); & python -B "$tmp\test.py" (Join-Path $PSScriptRoot 'flower_window.py') $Client $Patch $tmp; $exit = $LASTEXITCODE }
finally { Remove-Item -LiteralPath $tmp -Recurse -Force }
exit $exit
