# D29-SKY1: no black round the sky of 1010, 1100 to 1109 and the other maps with the same pictures, up to 3840x2160. Reads a copy of the client, writes only to TEMP.
# The picture goes through the same steps as in the game: middle of the map, rate, size of the window, one repeat when it drifts.
param([string]$Client = 'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client')
$ErrorActionPreference = 'Stop'
$tmp = Join-Path $env:TEMP ('d29-sky1-' + [Guid]::NewGuid().ToString('N')); [void](New-Item -ItemType Directory $tmp)
$code = @"
import hashlib, os, re, shutil, struct, subprocess, sys
tool, client, tmp = sys.argv[1:4]; sys.dont_write_bytecode = True; sys.path.insert(0, os.path.dirname(tool)); import wide_sky as s
out = os.path.join(tmp, 'out'); bad = 0
def check(ok, text):
    global bad
    print(('PASS ' if ok else 'FAIL ') + text); bad += not ok
def read(*p): return open(os.path.join(*p), 'rb').read()
def size(b): return struct.unpack_from('<II', b, 264)
def rolls(b): w, h = size(b); e = b[272 + 2 * w * h:]; return struct.unpack('<ii', e) if e else (0, 0)
exe = read(client, 'Conquer.exe')
for at, n, mark, what in ((0x7FD26F, 160, '98594FEFB7A87981', 'the way of the layer: (camera - middle of the map) * rate / 100'), (0x815267, 96, '96D096859E515768', 'the middle of the picture on the middle of the map'), (0x7F8EF1, 400, '0750FA7D09075D77', 'one repeat of a picture that drifts, none of one that stands still')):
    check(hashlib.sha256(exe[at - 0x401000 + 1024:at - 0x401000 + 1024 + n]).hexdigest()[:16].upper() == mark, 'Conquer.exe has the code that was read: ' + what)
r = subprocess.run([sys.executable, '-B', tool, client, out], capture_output=True, text=True); print(r.stdout.strip(), r.stderr.strip()[-300:])
check(r.returncode == 0, 'wide_sky.py makes the files from the untouched client')
names = list(s.STARS) + list(s.CLOUDS) + ['newbiebg'] + list(s.EXTRA); old = {n: read(client, 'map', 'puzzle', n + '.pul') for n in names}; new = {n: read(out, 'map', 'puzzle', n + '.pul') for n in names}
# every walkable edge of every map with one of these pictures
def black(b, rx, ry, X, Y, W, H):
    w, h = (256 * v for v in size(b)); u, v = rolls(b); over = 0
    for have, want, move, roll in ((w, W, X * rx // 100, u), (h, H, Y * ry // 100, v)):
        over = max(over, want - have if roll else (want - have + 1) // 2 + move)  # a picture that drifts comes by with every edge
    return max(over, 0)
WINDOWS = ((1024, 768), (1920, 1080), (2560, 1440), (3440, 1440), (3840, 2160)); count = extra = 0; short = {n: 0 for n in names}; left = []
for f in sorted(os.listdir(os.path.join(client, 'map', 'map'))):
    if not f.lower().endswith('.dmap'): continue
    d = read(client, 'map', 'map', f); w, h = struct.unpack_from('<II', d, 268); o = 276 + h * (w * 6 + 4); tail = d[o:]
    hits = [(struct.unpack('<i', x.group(1))[0], struct.unpack('<i', x.group(2))[0], x.group(3).decode().lower()) for x in re.finditer(rb'(?is)\x04\0\0\0(.{4})(.{4}).{4}\x08\0\0\0map\\puzzle\\([ -~]+?)\.pul\0', tail)]
    hits = [x for x in hits if x[2] in old]
    if not hits: continue
    X = Y = 0
    for y in range(h):
        row = d[276 + y * (w * 6 + 4):276 + y * (w * 6 + 4) + 6 * w]
        free = [x for x in range(w) if row[6 * x] == 0]
        for x in free[:1] + free[-1:]: X = max(X, abs(x - y) * 32); Y = max(Y, abs(x + y - w) * 16)
    for rx, ry, n in hits:
        if n in s.EXTRA: extra += 1
        else: count += 1
        for W, H in WINDOWS:
            if black(new[n], rx, ry, X, Y, W, H): left.append((f, n, W, H))
        short[n] = max(short[n], black(old[n], rx, ry, X, Y, 3840, 2160))
check(count == 52 and not left, 'no black at any edge of %d layers, from 1024x768 to 3840x2160 %s' % (count, left[:3]))
check(all(short.values()), 'before: black pixels at the worst edge at 3840x2160 ' + ' '.join('%s %d' % x for x in short.items()))
check(extra == 9 and not left, '9 additional layers cover the walkable edges through 4K')
cloud = read(client, 'map', 'puzzle', '2009-7x-bg2.pul')
check(rolls(cloud) == (40, 40) and not black(cloud, 100, 100, 6944, 4928, 3840, 2160) and 65535 not in s.puzzle(cloud, 60, 40)[0], '1930 rolling sky covers the sparse foreground')
expected = set()
for n, (w, h, side, top, _) in s.EXTRA.items():
    W, H = size(new[n])
    ids, tail = s.puzzle(old[n], w, h)
    grid, end = s.puzzle(new[n], W, H)
    center = [grid[(y+top)*W+x+side] for y in range(h) for x in range(w)]
    same = all(i == 65535 or i == j for i, j in zip(ids, center))
    filled = sum(i != 65535 for i in grid) == 8 if n == '2009-7x-bg1' else 65535 not in grid
    check(same and filled and tail == end and old[n][:264] == new[n][:264] and (W,H) == (w+2*side,h+2*top), n + ' preserves original art and layer position')
    if n in ('2009-7x-bg1', 'christmas01-bg01'): continue
    name = new[n][8:].split(b'\0')[0].decode()
    ani = read(out, name)
    frames = re.findall(rb'(?is)\[puzzle(\d+)\]\s*FrameAmount=1\s*Frame0=(\S+)', ani)
    paths = {int(i): p.decode() for i,p in frames}
    files = [p for p in paths.values() if '/wide' in p]
    expected.update(files)
    check(ani.startswith(read(client,name)) and len(paths) == len(frames) and set(grid) <= paths.keys() and files and all(not os.path.exists(os.path.join(client,p)) and len(read(out,p)) == 32896 and read(out,p)[84:88] == b'DXT1' for p in files), n + ' resolves every tile without overwriting artwork')
# nothing of the old picture moves
def tiles(b): w, h = size(b); return w, h, struct.unpack_from('<%dH' % (w * h), b, 272)
for n, (w, h, side, top, _) in list(s.STARS.items()) + [('newbiebg', s.SEA[1:])]:
    W, H, a = tiles(new[n]); b = tiles(old[n])[2]
    check((W, H) == (w + 2 * side, h + 2 * top) and all(a[(y + top) * W + x + side] == b[y * w + x] or n == 'newbiebg' and y * w + x in s.EDGE for y in range(h) for x in range(w)) and new[n][:264] == old[n][:264] and rolls(new[n]) == rolls(old[n]), n + ' keeps its old picture in the middle, with equal borders')
    if n in s.STARS: lamp = [i for i in b if i in s.LIGHT]; check(len(lamp) >= 9 and all(a.count(i) == b.count(i) for i in lamp), n + ' has one moon only')
for n, (w, h, _) in s.CLOUDS.items():
    W, H, a = tiles(new[n]); b = tiles(old[n])[2]
    check((W, H) == (2 * w, h) and all(a[y * W + x] == b[y * w + x % w] for y in range(h) for x in range(W)) and rolls(new[n]) == rolls(old[n]), n + ' repeats the same clouds with the same speed')
# the new tiles of the sea
ani, was = read(out, 'ani', 'newbie.ani'), read(client, 'ani', 'newbie.ani'); frame = {int(k): v.decode() for k, v in re.findall(rb'(?is)\[puzzle(\d+)\]\s*FrameAmount=1\s*Frame0=(\S+)', ani)}
W, H, a = tiles(new['newbiebg']); wide = sorted({i for i in a if 'wide' in frame[i]})
check(ani.startswith(was.rstrip()) and len(set(frame)) == ani.count(b'FrameAmount') and len(wide) == sum(len(f) for _, _, f in os.walk(os.path.join(out, 'data', 'map', 'puzzle', 'newbie'))), 'newbie.ani keeps its text, all %d new tiles are named in it' % len(wide))
expected.update(frame[i] for i in wide)
actual = {os.path.relpath(os.path.join(root,f), out).replace(os.sep, '/') for root, _, files in os.walk(os.path.join(out, 'data')) for f in files}
check(actual == expected, 'every staged DDS has a matching animation entry')
head = s.packed(client, [frame[tiles(old['newbiebg'])[2][0]]])[0]; data = {i: read(out, *frame[i].split('/')) for i in wide}
check(all(len(d) == len(head) and d[:128] == head[:128] for d in data.values()), 'the new tiles have the format of the old ones')
check(not any(os.path.exists(os.path.join(client, *frame[i].split('/'))) for i in wide), 'the new tiles replace no file of the client')
b = [i for i in set(a) if i not in data]; data.update(zip(b, s.packed(client, [frame[i] for i in b]))); px = {i: s.pixels(data[i]) for i in set(a)}
o = tiles(old['newbiebg'])[2]; was = [s.pixels(d) for d in s.packed(client, [frame[o[k]] for k in s.EDGE])]; now = [px[a[(k // 6 + 3) * W + k % 6 + 6]] for k in s.EDGE]
check(all(p[i] == q[i] for p, q in zip(was, now) for i in range(65536) if i % 256 < 252), 'the three tiles at the right edge of the sky change only in their last four columns')
light = lambda p, x: sum(sum(p[y * 256 + x]) for y in range(256)) / 768
check(all(light(p, 250) - light(p, 255) > 9 for p in was) and all(abs(light(p, 250) - light(p, 255)) < 2 for p in now), 'no dark line where that edge was: before %.0f darker, now %.1f' % (max(light(p, 250) - light(p, 255) for p in was), max(abs(light(p, 250) - light(p, 255)) for p in now)))
far = lambda p, q: sum(abs(m - n) for m, n in zip(p, q)) / 3
def seam(x, y, down): p, q = px[a[y * W + x]], px[a[(y + down) * W + x + (not down)]]; return sum(far(p[255 * 256 + k], q[k]) if down else far(p[k * 256 + 255], q[k * 256]) for k in range(256)) / 256
worst = max([(seam(x, y, 0), x, y, 'right') for y in range(H) for x in range(W - 1)] + [(seam(x, y, 1), x, y, 'below') for y in range(H - 1) for x in range(W)])
inner = max([seam(x, y, 0) for y in range(3, 9) for x in range(6, 11)] + [seam(x, y, 1) for y in range(3, 8) for x in range(6, 12)])
check(worst[0] <= max(inner, 1) + 2, 'no seam between tiles: worst %.1f at %s, in the old picture %.1f' % (worst[0], worst[1:], inner))
# a changed file is refused
fake = os.path.join(tmp, 'fake'); os.makedirs(os.path.join(fake, 'map', 'puzzle')); open(os.path.join(fake, 'map', 'puzzle', 'starbg01.pul'), 'wb').write(new['starbg01'])
r = subprocess.run([sys.executable, '-B', tool, fake, os.path.join(tmp, 'no')], capture_output=True, text=True); check(r.returncode != 0 and 'Not the untouched file' in r.stderr and not os.path.exists(os.path.join(tmp, 'no')), 'a changed file is refused and nothing is written')
for dest in (out, os.path.join(fake, 'stage')):
    r = subprocess.run([sys.executable, '-B', tool, fake, dest], capture_output=True, text=True)
    check(r.returncode != 0 and 'new staging folder outside the client' in r.stderr, 'refuse existing or in-client output')
print('D29-SKY1: %s' % ('%d FAILED' % bad if bad else 'all passed')); sys.exit(bad > 0)
"@
try { [IO.File]::WriteAllText("$tmp\test.py", $code); & python -B "$tmp\test.py" (Join-Path $PSScriptRoot 'wide_sky.py') $Client $tmp; $exit = $LASTEXITCODE }
finally { Remove-Item -LiteralPath $tmp -Recurse -Force }
exit $exit
