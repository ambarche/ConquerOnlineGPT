# X29-01 / T52: the red veil of low life reaches every edge of the screen. Reads a copy of the client, writes only to TEMP.
# The corners of the plane go through the same steps as in the game: movement, stretch, lean, place and rounding.
param([string]$Client = 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client')
$ErrorActionPreference = 'Stop'
$tmp = Join-Path $env:TEMP ('d29-hud-' + [Guid]::NewGuid().ToString('N')); [void](New-Item -ItemType Directory $tmp)
$code = @"
import math, os, struct, subprocess, sys
tool, client, tmp = sys.argv[1:4]
name = r'c3\effect\other\danger1024\1.c3'; bad = 0
def check(ok, text):
    global bad
    print(('PASS ' if ok else 'FAIL ') + text); bad += not ok
def read(p): return open(p, 'rb').read()
def parts(b):
    o, r = 16, []
    while o < len(b):
        k, n = struct.unpack('<4sI', b[o:o + 8]); r.append((k, b[o + 8:o + 8 + n])); o += 8 + n
    return r
exe, wdb = read(client + r'\Conquer.exe'), read(client + r'\ini\c3.wdb')
role, gfx = read(client + r'\Role3D.dll'), read(client + r'\graphic.dll')
at = lambda v, n: exe[v - 0x401000 + 1024:v - 0x401000 + 1024 + n].hex()
# what the numbers of this test rest on, in the files of this client
check(at(0x69C4B1, 12) == '6a016a02536a0168a4a79400' and exe[0x5493A4:0x5493AF] == b'danger1024\0', 'Conquer.exe plays danger1024 on the middle, for a screen of 1024x768')
check(at(0x688D3A, 6) == '81c272ffffff' and at(0x688BFA, 5) == 'bb8e000000', 'its height is stretched by (height - 142) / (768 - 142)')
i = wdb.index(b'danger1024\0'); j = wdb.index(struct.pack('<IIII', 99999999, 33, 0, 0), i, i + 200)
offy = struct.unpack('<f', wdb[j + 16:j + 20])[0]
check(offy == -30 and wdb[j + 12:j + 16] == bytes(4), 'its place is 0, -30 in ini\\c3.wdb')
p = struct.unpack_from('<I', gfx, 60)[0]; q = struct.unpack_from('<H', gfx, p + 20)[0]; lean = None
for s in range(struct.unpack_from('<H', gfx, p + 6)[0]):
    _, a, n, r = struct.unpack_from('<4I', gfx, p + 24 + q + 40 * s + 8)
    if a <= 0x44280 < a + n: lean = struct.unpack_from('<i', gfx, 0x44280 - a + r)[0]
check(lean == -30 and bytes.fromhex('c7400c01000000') in role, 'the view leans by -30 degrees and effects follow it')

def veil(b, w, h):
    c = dict(parts(b)); m, y = c[b'MOTI'], c[b'PHY4']; n = 4 + struct.unpack('<I', y[:4])[0] + 12; out = []
    sx, sz = w / 1024, (h - 142) / 626
    down = h // 2 + math.trunc(offy * (h - 142) / 626)          # middle and place, whole numbers as in the game
    a = math.radians(lean)
    for f in range(2):
        k = struct.unpack_from('<16f', m, 20 + 68 * f)
        for v in range(4):
            x = struct.unpack_from('<3f', y, n + 40 * v) + (1,)
            X, Y, Z = (sum(x[i] * k[4 * i + j] for i in range(4)) for j in range(3))
            X, Z = X * sx, Z * sz                                # the stretch comes before the lean
            out.append((w // 2 + X, down + Y * math.sin(a) + Z * math.cos(a), Y * math.cos(a) - Z * math.sin(a)))
    xs, ys, ds = zip(*out); return min(xs), min(ys), w - max(xs), h - max(ys), max(map(abs, ds))

run = lambda src, dst: subprocess.run([sys.executable, '-B', tool, src, dst], capture_output=True, text=True)
before = read(os.path.join(client, name)); r = run(client, tmp); check(r.returncode == 0, 'the changed file is made ' + r.stderr)
if r.returncode: sys.exit(1)
after = read(os.path.join(tmp, name)); o, n = parts(before), parts(after)
check(before == read(os.path.join(client, name)), 'the file of the client is untouched')
check(len(before) == len(after) and before[:16] == after[:16] and [x for x in o if x[0] != b'MOTI'] == [x for x in n if x[0] != b'MOTI'], 'only the movement differs: same plane, picture, colors and time')
gap = veil(before, 2560, 1440)[3]; check(90 < gap < 98, 'before: %d pixels stay free over the bottom of 2560x1440 (X29-01)' % gap)
gap = veil(before, 1920, 1080)[3]; check(55 < gap < 63, 'before: %d pixels stay free over the bottom of 1920x1080' % gap)
for w, h in ((800, 600), (1024, 768), (1280, 720), (1366, 768), (1600, 900), (1920, 1080), (2560, 1080), (2560, 1440), (3440, 1440), (3840, 2160)):
    e = veil(after, w, h); check(max(e[:4]) <= 0 and min(e[:4]) >= -.005 * max(w, h) - 1, '%dx%d covered, over the edges by %s' % (w, h, ' '.join('%.1f' % -x for x in e[:4])))
    check(e[4] < 900, '%dx%d stays before the eye of the game (%d of 999)' % (w, h, e[4]))
worst = max(max(veil(after, w, h)[:4]) for h in range(600, 2161) for w in (801, 2559)); check(worst <= 0, 'every height from 600 to 2160 covered, also while resizing (%.2f)' % worst)
wrong = os.path.join(tmp, 'wrong'); os.makedirs(os.path.dirname(os.path.join(wrong, name))); open(os.path.join(wrong, name), 'wb').write(after)
r = run(wrong, os.path.join(tmp, 'twice')); check(r.returncode != 0 and not os.path.exists(os.path.join(tmp, 'twice')), 'a file that is not the original is refused')
copy = os.path.join(wrong, name)
with open(copy, 'wb') as f: f.write(before)
check(run(wrong, wrong).returncode != 0 and read(copy) == before, 'in-place staging is refused')
print('FAILED %d' % bad if bad else 'D29-HUD PASS'); sys.exit(bool(bad))
"@
try {
    $file = Join-Path $tmp 'check.py'; [IO.File]::WriteAllText($file, $code)
    python -B $file (Join-Path $PSScriptRoot 'low_life.py') $Client $tmp; $result = $LASTEXITCODE
} finally { Remove-Item -LiteralPath $tmp -Recurse -Force }
exit $result
