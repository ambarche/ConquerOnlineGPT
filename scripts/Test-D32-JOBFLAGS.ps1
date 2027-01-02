# D32-JOBFLAGS: no sign of Monk, Pirate and Dragon-Warrior in the Job Center, the other signs stay. Reads a copy of the client, writes only to TEMP.
param([string]$Client = 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client')
$ErrorActionPreference = 'Stop'
$tmp = Join-Path $env:TEMP ('d32-jobflags-' + [Guid]::NewGuid().ToString('N')); [void](New-Item -ItemType Directory $tmp)
$code = @"
import os, re, struct, subprocess, sys
tool, client, tmp = sys.argv[1:4]; sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(tool)); import job_flags as s
out = os.path.join(tmp, 'out'); bad = 0
def check(ok, text):
    global bad
    print(('PASS ' if ok else 'FAIL ') + text); bad += not ok
def read(*p):
    with open(os.path.join(*p), 'rb') as f: return f.read()
def rgb(v): return (v >> 11) * 255 // 31, (v >> 5 & 63) * 255 // 63, (v & 31) * 255 // 31
def pixels(d):
    three = d[84:88] == b'DXT3'; step = 16 if three else 8; out = [None] * 65536
    for i in range(4096):
        a, b, bits = struct.unpack_from('<HHI', d, 128 + step * i + step - 8); p, q = rgb(a), rgb(b)
        c = (p, q, tuple((2 * m + n) // 3 for m, n in zip(p, q)), tuple((m + 2 * n) // 3 for m, n in zip(p, q))) if three or a > b else (p, q, tuple((m + n) // 2 for m, n in zip(p, q)), (0, 0, 0))
        o = (i // 64) * 1024 + i % 64 * 4
        for k in range(16): out[o + (k >> 2) * 256 + (k & 3)] = c[bits >> 2 * k & 3]
    return out
r = subprocess.run([sys.executable, '-B', tool, client, out], capture_output=True, text=True); check(r.returncode == 0, 'job_flags.py makes the files from the untouched client ' + r.stderr.strip()[-200:])
if r.returncode: sys.exit(1)
made = sorted(os.path.relpath(os.path.join(p, f), out).replace('\\', '/') for p, _, fs in os.walk(out) for f in fs)
check(made == sorted([s.TILE % i for i in s.TILES] + [s.SIGN]) and all(os.path.exists(os.path.join(client, *f.split('/'))) for f in made), 'six pictures, each in the place of one that the client has')
# the room
b = read(client, 'map', 'puzzle', 'forum.pul'); w, h = struct.unpack_from('<II', b, 264); grid = struct.unpack_from('<%dH' % (w * h), b, 272)
frame = {int(k): v.decode() for k, v in re.findall(rb'(?is)\[puzzle(\d+)\]\s*FrameAmount=1\s*Frame0=(\S+)', read(client, 'ani', 'room.ani'))}
def tile(name, new):
    if new and name in made: return read(out, *name.split('/'))
    p = os.path.join(client, *name.split('/')); return read(p) if os.path.exists(p) else s.packed(client, [name])[0]
names = [frame[i] for i in grid]; was = {n: pixels(tile(n, False)) for n in set(names)}; now = {n: pixels(tile(n, True)) if n in made else was[n] for n in was}
def point(room, x, y): return room[names[y // 256 * w + x // 256]][y % 256 * 256 + x % 256]
def paper(room, box): return sum(1 for y in range(box[1], box[3]) for x in range(box[0], box[2]) for p in [point(room, x, y)] if p[0] - p[2] > 30 and p[0] > 80 and abs(p[0] - p[1]) < 70)  # boxes of the closed ones lie below the window, whose frame is red too
SIGNS = {'beads': (1328, 300, 1372, 350), 'pirate hat': (2346, 812, 2390, 858)}; STAY = {'sword': (945, 360, 995, 480), 'bow': (560, 555, 605, 680), 'left front': (175, 755, 220, 860), 'katana': (1675, 410, 1725, 530), 'yin and yang': (2055, 605, 2105, 720)}
print({k: (paper(was, v), paper(now, v)) for k, v in {**SIGNS, **STAY}.items()})
check(all(paper(was, v) > 1000 and paper(now, v) < paper(was, v) // 50 for v in SIGNS.values()), 'the paper of the two painted signs is gone')
check(all(paper(was, v) > 300 and all(point(was, x, y) == point(now, x, y) for y in range(v[1], v[3]) for x in range(v[0], v[2])) for v in STAY.values()), 'the five signs of the open classes are there, every pixel as before')
far = lambda p, q: sum(abs(m - n) for m, n in zip(p, q)) / 3
def seams(room):
    a = [(sum(far(point(room, 256 * x + 255, 256 * y + k), point(room, 256 * x + 256, 256 * y + k)) for k in range(256)) / 256, x, y, 'right') for y in range(h) for x in range(w - 1)]
    return a + [(sum(far(point(room, 256 * x + k, 256 * y + 255), point(room, 256 * x + k, 256 * y + 256)) for k in range(256)) / 256, x, y, 'below') for y in range(h - 1) for x in range(w)]
a, c = seams(was), seams(now); worst = max((q[0] - p[0], q) for p, q in zip(a, c)); check(worst[0] < 3, 'no new seam between tiles: at most %.1f more, at %s' % (worst[0], worst[1][1:]))
# the third sign
t = read(out, *s.SIGN.split('/')); old = read(client, *s.SIGN.split('/'))
check(t[:128] == old[:128] and len(t) == len(old) and not any(t[128:]) and any(old[128:]), 'the picture of the nunchaku keeps its size and format and shows nothing')
ani = read(client, 'ani', 'MapScene.ani').lower(); check(ani.count(b'mapobj/forum/forum01.dds') == 1 and re.search(rb'\[forum01\.tga\]\s*frameamount=1\s*frame0=data/map/mapobj/forum/forum01\.dds', ani) is not None, 'only forum01.tga, the object of this map, uses it')
users = [f for f in os.listdir(os.path.join(client, 'map', 'puzzle')) if f.lower().endswith('.pul') for q in [read(client, 'map', 'puzzle', f)] if q[8:264].split(b'\0')[0].lower() == b'ani\\room.ani'
         and {frame.get(i) for i in struct.unpack_from('<%dH' % (struct.unpack_from('<I', q, 264)[0] * struct.unpack_from('<I', q, 268)[0]), q, 272)} & set(made)]
check([u.lower() for u in users] == ['forum.pul'], 'no other room uses the five tiles: ' + ' '.join(users))
# a changed file is refused
probe = os.path.join(out, *s.SIGN.split('/'))
with open(probe, 'wb') as f: f.write(b'keep')
r = subprocess.run([sys.executable, '-B', tool, client, out], capture_output=True, text=True)
check(r.returncode != 0 and read(probe) == b'keep', 'existing update files stay untouched')
fake = os.path.join(tmp, 'fake'); import shutil
for f in made: os.makedirs(os.path.dirname(os.path.join(fake, *f.split('/'))), exist_ok=True); shutil.copy(os.path.join(out, *f.split('/')), os.path.join(fake, *f.split('/')))
try: os.link(os.path.join(client, 'data.wdf'), os.path.join(fake, 'data.wdf')); linked = True
except OSError: linked = False
r = subprocess.run([sys.executable, '-B', tool, fake, os.path.join(tmp, 'no')], capture_output=True, text=True)
check(r.returncode != 0 and ('Not the untouched file' in r.stderr or not linked) and not os.path.exists(os.path.join(tmp, 'no')), 'a changed file is refused and nothing is written')
print('D32-JOBFLAGS: %s' % ('%d FAILED' % bad if bad else 'all passed')); sys.exit(bad > 0)
"@
try { [IO.File]::WriteAllText("$tmp\test.py", $code); & python -B "$tmp\test.py" (Join-Path $PSScriptRoot 'job_flags.py') $Client $tmp; $exit = $LASTEXITCODE }
finally { Remove-Item -LiteralPath $tmp -Recurse -Force }
exit $exit
