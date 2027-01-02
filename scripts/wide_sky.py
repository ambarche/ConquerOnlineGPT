"""The sky behind some maps of the 5987 client is a picture of its own, made for screens 1024 wide, and smaller than a big screen: the rest stays black.
Conquer.exe hangs its middle on the middle of the map and moves it by a part of the way of the camera, so equal borders move nothing. This makes
 - the stars (1064, 1100 to 1109, 1806) wider with the same tiles, without a second moon,
 - the clouds that drift (1012, 1038 and many more) twice as wide: the game repeats them once, which is too little over 3072 pixels,
 - the sea and the fields of 1010 and 1035 wider with the same tiles in the mirror, as new files; the moon at the corner becomes whole.
Usage: wide_sky.py <client copy> <new staging folder outside the client>"""
import hashlib, math, os, re, struct, sys
TILE, PICTURE, ANI = 256, 'data/map/puzzle/newbie/wide%03d.dds', r'ani\newbie.ani'
# picture: tiles across and down, borders left and right, above and below, hash of the untouched file
STARS = {'starbg01': (9, 8, 6, 3, 'D1F4AA957E9DE096'), 'starbg05': (9, 8, 6, 3, 'BA03411F45FFEFA6'), 'starbg': (9, 20, 6, 4, 'EDE8A90852569D5B')}
CLOUDS = {'skybg-move': (12, 40, '27CA880461EC161C'), 'bravebg-move': (12, 21, '9327913174605DF3'), 'cordiform-bg': (12, 12, '809C5D0BE130983A'), 'bp-contest02-bg': (12, 40, '372F7D03B70F8181')}
SEA = ('newbiebg', 6, 6, 6, 3, '1E5D8CA6A5E2E701')
ANIMARK, TILEMARK = '458D1714F455576D', '9A25C9DCAF95DDD9'
LIGHT = {i: 19 + k % 3 + 3 * (k // 3 % 2) for first in (9, 46, 82) for k, i in enumerate(range(first, first + 9))}  # the light in the sky: plain stars instead
EDGE = (5, 11, 17)  # its tiles of the sky at the right edge: their last four columns go dark, which was the end of the picture and is now a line in the sky
MOON = (1439, 31, 296)  # middle and radius in the picture of the sea, which cuts it at the top and on the right

def need(b, mark, name):
    h = hashlib.sha256(b).hexdigest()[:16].upper()
    if mark != h: raise SystemExit('Not the untouched file of the owner: %s %s' % (name, h))
    return b

def key(name):
    """the number under which data.wdf holds a file"""
    M = 0xFFFFFFFF; b = name.lower().encode(); b += b'\0' * (-len(b) % 4); v, di, si = 0xF4FA8928, 0x7758B42B, 0x37A8470E
    for a in struct.unpack('<%dI' % (len(b) // 4), b) + (0x9BE74448, 0x66F42C48):
        v = (v << 1 | v >> 31) & M; x = 0x267B0B11 ^ v; di ^= a; si ^= a
        n = ((x + di | 0x2040801) & 0xBFEF7FDF) * si; lo, hi = n & M, n >> 32; n = lo + (hi > 0) + hi; lo = n + (n >> 32) & M
        n = di * ((x + si | 0x804021) & 0x7DFEFBFF); si, lo, hi = lo, n & M, n >> 32
        n = hi * 2; lo = lo + (n >> 32) & M; n = lo + (n & M); di = n + 2 * (n >> 32) & M
    return si ^ di

def packed(client, names):
    with open(os.path.join(client, 'data.wdf'), 'rb') as f:
        _, n, o = struct.unpack('<4sII', f.read(12)); f.seek(o); b = f.read(16 * n); at = {}
        for i in range(n): k, a, s, _ = struct.unpack_from('<4I', b, 16 * i); at[k] = (a, s)
        out = []
        for name in names: a, s = at[key(name)]; f.seek(a); out.append(f.read(s))
    return out

def puzzle(b, w, h):
    end = 272 + 2 * w * h; kind = b[:8].split(b'\0')[0]
    if struct.unpack_from('<II', b, 264) != (w, h) or len(b) - end != (8 if kind == b'PUZZLE2' else 0): raise SystemExit('Unexpected picture')
    return struct.unpack_from('<%dH' % (w * h), b, 272), b[end:]

def made(b, w, h, tiles, rest): return b[:264] + struct.pack('<II', w, h) + struct.pack('<%dH' % len(tiles), *tiles) + rest

def stars(b, w, h, side, top):
    old, rest = puzzle(b, w, h); new = []
    for y in range(-top, h + top):
        for x in range(-side, w + side):
            i = old[y % h * w + x % w]; new.append(i if 0 <= x < w and 0 <= y < h else LIGHT.get(i, i))
    return made(b, w + 2 * side, h + 2 * top, new, rest)

def clouds(b, w, h):
    old, rest = puzzle(b, w, h); return made(b, 2 * w, h, [old[y * w + x % w] for y in range(h) for x in range(2 * w)], rest)

# ---- the sea: DXT1 tiles of 64 by 64 blocks
FLIP = bytes((b & 3) << 6 | (b >> 2 & 3) << 4 | (b >> 4 & 3) << 2 | b >> 6 for b in range(256))
def mirror(d, fx, fy):
    out = bytearray(d)
    for y in range(64):
        for x in range(64):
            s = 128 + 8 * ((63 - y if fy else y) * 64 + (63 - x if fx else x)); r = d[s + 4:s + 8]
            if fy: r = r[::-1]
            if fx: r = r.translate(FLIP)
            o = 128 + 8 * (y * 64 + x); out[o:o + 4] = d[s:s + 4]; out[o + 4:o + 8] = r
    return bytes(out)

def bright(d):
    """the last four columns again as the mirror of the four before them"""
    out = bytearray(d)
    for y in range(64):
        o = 128 + 8 * (y * 64 + 63); out[o:o + 8] = d[o - 8:o - 4] + d[o - 4:o].translate(FLIP)
    return bytes(out)

def rgb(v): return (v >> 11) * 255 // 31, (v >> 5 & 63) * 255 // 63, (v & 31) * 255 // 31
def pixels(d):
    out = [None] * 65536
    for i in range(4096):
        a, b, bits = struct.unpack_from('<HHI', d, 128 + 8 * i); p, q = rgb(a), rgb(b)
        c = (p, q, tuple((2 * m + n) // 3 for m, n in zip(p, q)), tuple((m + 2 * n) // 3 for m, n in zip(p, q))) if a > b else (p, q, tuple((m + n) // 2 for m, n in zip(p, q)), (0, 0, 0))
        o = (i // 64) * 1024 + i % 64 * 4
        for k in range(16): out[o + (k >> 2) * 256 + (k & 3)] = c[bits >> 2 * k & 3]
    return out

def squeezed(head, px):
    out = bytearray(head[:128])
    for i in range(4096):
        o = (i // 64) * 1024 + i % 64 * 4; c = [px[o + (k >> 2) * 256 + (k & 3)] for k in range(16)]
        lo, hi = min(c, key=sum), max(c, key=sum); pack = lambda p: int(p[0] * 31 / 255 + .5) << 11 | int(p[1] * 63 / 255 + .5) << 5 | int(p[2] * 31 / 255 + .5)
        a, b = pack(hi), pack(lo)
        if a < b: a, b = b, a
        if a == b: out += struct.pack('<HHI', a, b, 0); continue
        p, q = rgb(a), rgb(b); pal = (p, q, [(2 * m + n) / 3 for m, n in zip(p, q)], [(m + 2 * n) / 3 for m, n in zip(p, q)]); bits = 0
        for k in range(16): bits |= min(range(4), key=lambda j: sum((m - n) ** 2 for m, n in zip(c[k], pal[j]))) << 2 * k
        out += struct.pack('<HHI', a, b, bits)
    return bytes(out)

def sea(tiles, w, h, side, top):
    """number of every tile of the wider picture: below w * h an old one, from there on the new ones, and the files of these"""
    size = w * TILE; cx, cy, r = MOON; open_ = {}; files = []; known = {}
    tiles = [bright(d) if k in EDGE else d for k, d in enumerate(tiles)]
    def at(x, y):
        k = y // TILE * w + x // TILE
        if k not in open_: open_[k] = pixels(tiles[k])
        return open_[k][(y % TILE) * TILE + x % TILE]
    mix = lambda a, b, t: tuple(int(m + (n - m) * t + .5) for m, n in zip(a, b))
    def sky(x, y, out):  # a point of the old picture without the moon: the sky of the other side in its place
        d = math.hypot(x - cx, y - cy) - r
        if d >= 70: return at(x, y)
        t = 1 if d <= 8 else (70 - d) / 62 * min(1, out / 64)
        return mix(at(x, y), at(size - 1 - x, y), t)
    def new(what, make):
        if what not in known: known[what] = w * h + len(files); files.append(make())
        return known[what]
    def painted(col, row):  # beside or above the moon: the picture goes on in the mirror, the moon becomes whole
        px = []
        for y in range(row * TILE, row * TILE + TILE):
            b = y if y >= 0 else -1 - y
            for x in range(col * TILE, col * TILE + TILE):
                a = x if x < size else 2 * size - 1 - x; d = math.hypot(x - cx, y - cy) - r; out = max(x - size + 1, -y, 0)
                p = at(a, b) if d <= -3 else sky(a, b, out); px.append(mix(at(a, b), p, (d + 3) / 3) if -3 < d < 0 else p)
        return squeezed(tiles[0], px)
    def bare(k): return squeezed(tiles[0], [sky(k % w * TILE + x, k // w * TILE + y, 64) for y in range(TILE) for x in range(TILE)])
    moon = {k for k in range(w * h) if k % w >= w - 2 and k // w < 2}; empty = {}; grid = []
    for row in range(-top, h + top):
        for col in range(-side, w + side):
            fx, fy = not 0 <= col < w, not 0 <= row < h
            a = -1 - col if col < 0 else 2 * w - 1 - col if col >= w else col; b = -1 - row if row < 0 else 2 * h - 1 - row if row >= h else row; k = b * w + a
            if not fx and not fy: grid.append(new(k, lambda: tiles[k]) if k in EDGE else k)
            elif w - 2 <= col < w + 2 and -2 <= row < 2: grid.append(new((col, row), lambda: painted(col, row)))
            else:
                if k in moon and k not in empty: empty[k] = bare(k)
                grid.append(new((k, fx, fy), lambda: mirror(empty.get(k, tiles[k]), fx, fy)))
    return grid, files

def write(out, path, b):
    path = os.path.join(out, *re.split(r'[\\/]', path)); os.makedirs(os.path.dirname(path), exist_ok=True); open(path, 'wb').write(b)

if __name__ == '__main__':
    client, out = sys.argv[1:3]; take = lambda p, mark: need(open(os.path.join(client, p), 'rb').read(), mark, p); path = lambda n: 'map\\puzzle\\%s.pul' % n
    source, target = (os.path.normcase(os.path.realpath(p)) for p in (client, out))
    if os.path.exists(out) or target.startswith(source.rstrip(os.sep) + os.sep):
        raise SystemExit('Choose a new staging folder outside the client')
    pictures = {}
    for n, (w, h, side, top, mark) in STARS.items(): pictures[path(n)] = stars(take(path(n), mark), w, h, side, top)
    for n, (w, h, mark) in CLOUDS.items(): pictures[path(n)] = clouds(take(path(n), mark), w, h)
    n, w, h, side, top, mark = SEA; b = take(path(n), mark); ani = take(ANI, ANIMARK); old, rest = puzzle(b, w, h)
    frame = {int(k): v for k, v in re.findall(r'(?is)\[puzzle(\d+)\]\s*FrameAmount=1\s*Frame0=(\S+)', ani.decode('ascii'))}
    tiles = packed(client, [frame[i] for i in old]); need(b''.join(tiles), TILEMARK, 'data.wdf')
    grid, files = sea(tiles, w, h, side, top); first = max(frame) + 1
    os.makedirs(out)
    for name, data in pictures.items(): write(out, name, data)
    write(out, path(n), made(b, w + 2 * side, h + 2 * top, [old[g] if g < w * h else first + g - w * h for g in grid], rest))
    for i, f in enumerate(files): write(out, PICTURE % i, f)
    write(out, ANI, ani.rstrip() + b''.join(b'\r\n\r\n[Puzzle%d]\r\nFrameAmount=1\r\nFrame0=%s' % (first + i, (PICTURE % i).encode()) for i in range(len(files))) + b'\r\n')
    print('READY %d pictures, %d new tiles' % (len(STARS) + len(CLOUDS) + 1, len(files)))
