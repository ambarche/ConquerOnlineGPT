"""The window for a new character of the 5987 client (data\\main\\role.dat, data\\main\\flash\\characterInAndOut.swf).
Takes the owner's untouched files, leaves out the figures of the closed classes and fills the whole width of wide screens.
Usage: class_window.py <client folder> <folder for the changed files>"""
import hashlib, os, struct, sys, zlib

SOURCES = {r'data\main\role.dat': '9487A2D5CA3AB2FD', r'data\main\flash\characterInAndOut.swf': '630DF11BFD8CBD73'}
CLOSED = {11, 12, 13, 14, 15, 16}  # places of ini\selectCharacter.ini, from 1: Monk, Saint, Pirate twice, Dragon-Warrior twice
STRIP = {2: 235, 1: 526, 6: 776, 5: 1009, 3: 1423, 4: 1683, 9: 2260, 10: 2599, 8: 2982, 7: 3290}  # where each figure stands now
CENTER, OLD = 1755.0, -3127.8
PAN, LIMIT = 2.6, 1250  # how far the row moves with the mouse, and where it stops

class Bits:
    def __init__(s, d, o=0): s.d, s.p = d, o * 8
    def u(s, n):
        v = 0
        for _ in range(n): v = v << 1 | (s.d[s.p >> 3] >> (7 - (s.p & 7)) & 1); s.p += 1
        return v
    def i(s, n): v = s.u(n); return v - (1 << n) if n and v >> (n - 1) else v
    def byte(s): return (s.p + 7) // 8

def need(*v):
    n = 0
    for x in v:
        n = max(n, (x if x >= 0 else ~x).bit_length() + 1)
    return n

class Out:
    def __init__(s): s.v, s.n = 0, 0
    def u(s, x, n): s.v = s.v << n | (x & ((1 << n) - 1)); s.n += n
    def pair(s, a, b): k = need(a, b); s.u(k, 5); s.u(a, k); s.u(b, k)
    def bytes(s): pad = -s.n % 8; return (s.v << pad).to_bytes((s.n + pad) // 8, 'big')

def get_matrix(d, o):
    b = Bits(d, o); m = [65536, 65536, 0, 0, 0, 0]
    if b.u(1): n = b.u(5); m[0], m[1] = b.i(n), b.i(n)
    if b.u(1): n = b.u(5); m[2], m[3] = b.i(n), b.i(n)
    n = b.u(5); m[4], m[5] = b.i(n), b.i(n)
    return m, b.byte()

def put_matrix(m):
    o = Out()
    if m[0] != 65536 or m[1] != 65536: o.u(1, 1); o.pair(m[0], m[1])
    else: o.u(0, 1)
    if m[2] or m[3]: o.u(1, 1); o.pair(m[2], m[3])
    else: o.u(0, 1)
    o.pair(m[4], m[5]); return o.bytes()

class Place:  # PlaceObject2
    def __init__(s, b):
        s.flags = b[0]; s.depth = struct.unpack('<H', b[1:3])[0]; q = 3; s.id = None; s.m = None
        if s.flags & 2: s.id = struct.unpack('<H', b[q:q + 2])[0]; q += 2
        if s.flags & 4: s.m, q = get_matrix(b, q)
        s.rest = b[q:]
    def bytes(s):
        f = s.flags | (4 if s.m else 0)
        return bytes([f]) + struct.pack('<H', s.depth) + (struct.pack('<H', s.id) if s.id is not None else b'') + (put_matrix(s.m) if s.m else b'') + s.rest

def place(depth, char, sx=1.0, x=0.0, y=0.0):
    return [26, bytes([6]) + struct.pack('<HH', depth, char) + put_matrix([round(sx * 65536), 65536, 0, 0, round(x * 20), round(y * 20)])]

def tags(d, o):
    L = []
    while o < len(d):
        h = struct.unpack('<H', d[o:o + 2])[0]; o += 2; t, l = h >> 6, h & 63
        if l == 63: l = struct.unpack('<I', d[o:o + 4])[0]; o += 4
        L.append([t, d[o:o + l]]); o += l
        if t == 0: break
    return L

def pack(L):
    return b''.join((struct.pack('<HI', t << 6 | 63, len(b)) if len(b) > 62 or t in (2, 20, 21, 22, 32, 35, 36, 46) else struct.pack('<H', t << 6 | len(b))) + b for t, b in L)

def read(path, mark):
    b = open(path, 'rb').read()
    if hashlib.sha256(b).hexdigest()[:16].upper() != mark: raise SystemExit('Not the untouched file of the owner: ' + path)
    d = zlib.decompress(b[8:]) if b[:1] == b'C' else b[8:]
    o = (5 + 4 * (d[0] >> 3) + 7) // 8 + 4
    return b[3], d[:o], tags(d, o)

def write(path, version, head, L):
    d = head + pack(L); os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, 'wb').write(b'CWS' + bytes([version]) + struct.pack('<I', len(d) + 8) + zlib.compress(d, 9))

def once(b, a, c):
    if b.count(a) != 1 or len(a) != len(c): raise SystemExit('Unexpected program in the picture file')
    return b.replace(a, c)

def number(v): p = struct.pack('<d', v); return p[4:] + p[:4]  # the order of a double in a push

def wide_mask(L, char):  # the inner picture of a dark layer: three times as wide, the middle stays
    n = 0
    for t in L:
        if t[0] == 39 and struct.unpack('<H', t[1][:2])[0] in char:
            inner = tags(t[1], 4)
            for x in inner:
                if x[0] == 26: p = Place(x[1]); p.m = [round(char_scale * 65536) if i == 0 else v for i, v in enumerate(p.m or [65536, 65536, 0, 0, 0, 0])]; p.m[4] = round(512 * (1 - char_scale) * 20); x[1] = p.bytes(); n += 1
            t[1] = t[1][:4] + pack(inner)
    if n != len(char): raise SystemExit('Dark layers: %d' % n)

char_scale = 3.0

def role(L):
    L[[t for t, _ in L].index(9)][1] = b'\0\0\0'  # behind everything: black, not white
    wide_mask(L, {2, 80, 96})
    new = []; k = 900
    for t in L:  # the landscape, the bar below and the bar above: a mirrored copy on each side, so that no seam is seen
        if t[0] == 26:
            p = Place(t[1])
            if (p.id, p.depth) in ((67, 1), (87, 67), (90, 89)):
                base = -512 if p.id == 87 else 0  # where this shape starts
                inner = [place(1, p.id, -1, 2 * base), place(2, p.id, -1, 2 * (base + 1024)), place(3, p.id), [1, b''], [0, b'']]
                if p.id == 67:  # its last column is white: a mask cuts it off, and the copy begins below it
                    cut = place(3, 1, 1021 / 1024.0); cut[1] = bytes([cut[1][0] | 64]) + cut[1][1:] + struct.pack('<H', 4)
                    inner[1:3] = [place(2, 67, -1, 2042), cut, place(4, 67)]
                new.append([39, struct.pack('<HH', k, 1) + pack(inner)]); p.id = k; k += 1; t = [26, p.bytes()]
        new.append(t)
        if t[0] == 39 and struct.unpack('<H', t[1][:2])[0] == 339:  # the paper of the second step, the same way
            inner = tags(t[1], 4); hit = [x for x in inner if x[0] == 26 and Place(x[1]).id == 190]
            if len(hit) != 1: raise SystemExit('Paper of the second step')
            p = Place(hit[0][1]); p.id = 903; hit[0][1] = p.bytes(); at = {}
            for x in inner:  # the open part of it and the roll that opens it
                if x[0] != 26: continue
                p = Place(x[1]); at[p.depth] = p.id if p.id is not None else at.get(p.depth)
                if p.m and at[p.depth] in (187, 188):
                    p.m[4] = round(p.m[4] * 1.35)
                    if at[p.depth] == 188: p.m[0] = round(p.m[0] * 1.35)
                    x[1] = p.bytes()
            t[1] = t[1][:4] + pack(inner)
            new.insert(-1, [39, struct.pack('<HH', 903, 1) + pack([place(1, 190, -1, -1012), place(2, 190, -1, 1032), place(3, 190), [1, b''], [0, b'']])])
    if k != 903: raise SystemExit('Bars: %d' % (k - 900))
    return new

def push(*v):
    b = b''
    for x in v:
        b += b'\0' + x.encode() + b'\0' if isinstance(x, str) else b'\7' + struct.pack('<i', x)
    return b'\x96' + struct.pack('<H', len(b)) + b
def jump_if(code): return b'\x9d' + struct.pack('<Hh', 2, len(code)) + code
GET, SET, LESS, NOT, POP, CALL = b'\x1c', b'\x1d', b'\x48', b'\x12', b'\x17', b'\x3d'

def limit(code):
    """Added behind the program of the row: setPos stops the row at both ends.
    var toPos = setPos; setPos = function (x) { if (camX > L) camX = L; if (camX < -L) camX = -L; toPos(camX); }"""
    if code[-1:] != b'\0': raise SystemExit('Unexpected end of the program')
    body = push(LIMIT) + push('camX') + GET + LESS + NOT + jump_if(push('camX', LIMIT) + SET)
    body += push('camX') + GET + push(-LIMIT) + LESS + NOT + jump_if(push('camX', -LIMIT) + SET)
    body += push('camX') + GET + push(1) + push('toPos') + CALL + POP
    function = b'\0' + struct.pack('<H', 1) + b'x\0' + struct.pack('<H', len(body))
    function = b'\x9b' + struct.pack('<H', len(function)) + function + body
    return code[:-1] + push('toPos') + push('setPos') + GET + SET + push('setPos') + function + SET + b'\0'

def figures(L):
    who = {}; old = {}
    for t, b in L:
        if t == 39:
            for u, c in tags(b, 4):
                if u == 12:
                    i = c.find(b'\x96')
                    for n in range(1, 17):
                        if b'id\0\7' + struct.pack('<i', n) in c or b'id\0\6' + number(n) in c: who[struct.unpack('<H', b[:2])[0]] = n
    if sorted(who.values()) != list(range(1, 17)): raise SystemExit('Figures: %s' % who)
    move = round((-CENTER - OLD) * 20)
    for t in L:
        if t[0] != 39: continue
        i = struct.unpack('<H', t[1][:2])[0]
        if i == 267:  # the row in which the player chooses
            inner = []
            for u, c in tags(t[1], 4):
                if u == 26:
                    p = Place(c); n = who[p.id]
                    if n in CLOSED: continue
                    old[n] = p.m[4]; p.m[4] = round(STRIP[n] * 20); c = p.bytes()
                inner.append([u, c])
            t[1] = t[1][:4] + pack(inner)
        if i == 272:
            inner = tags(t[1], 4)
            for x in inner:
                if x[0] == 26:
                    p = Place(x[1])
                    if p.id == 267: p.m[4] += move; x[1] = p.bytes()
                if x[0] == 12: x[1] = limit(once(x[1], number(4.3), number(PAN)))
            t[1] = t[1][:4] + pack(inner)
    new = []; frame = 1; at = {}; a = 1900 / 1118.0; b0 = 1500 - 1092 * a
    for t, b in L:
        if t == 1: frame += 1
        if t == 26:
            p = Place(b)
            if p.id is not None: at[p.depth] = p.id
            c = at.get(p.depth)
            if c in who:  # the figures of the opening, one after the other
                if who[c] in CLOSED: continue
                if p.m: p.m[4] += round(STRIP[who[c]] * 20) - old[who[c]] + move
            elif c == 267 and p.m: p.m[4] += move
            elif c == 95 and p.m: p.m[4] = round((73.45 + (p.m[4] / 20 - 73.45) * 1.5) * 20)  # the roll that opens the paper
            elif c == 9 and p.m:  # the part of the paper that is open already
                left = p.m[4] / 20; right = left + 87 * p.m[0] / 65536
                p.m[0] = round((73.45 + (right - 73.45) * 1.5 - left) / 87 * 65536)
            elif c == 271: p.m = [round(a * 65536), 65536, 0, 0, round(b0 * 20), 0]  # the same when it closes
            elif c == 273 and p.m: p.m[4] = round((a * (p.m[4] / 20 + 87) + b0 - 87) * 20)
            b = p.bytes() if p.m else b
        if t == 28:
            depth = struct.unpack('<H', b[:2])[0]
            if who.get(at.pop(depth, None)) in CLOSED: continue
        new.append([t, b])
    return new

if __name__ == '__main__':
    client, out = sys.argv[1:3]
    for (name, mark), change in zip(SOURCES.items(), (role, figures)):
        n = name.replace('\\', os.sep); v, h, L = read(os.path.join(client, n), mark)
        before = pack(L); write(os.path.join(out, n), v, h, change(L)); print('READY', name)
