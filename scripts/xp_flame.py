"""The flame of the XP time (effect KOfire01) of the 5987 client is 920 pixels long, made for screens 1024 wide.
The game moves its right end over the whole width of the screen, so on wide screens a short piece wanders alone.
Two more pieces on its left close the gap for screens up to 2560 wide; the right end stays where the game puts it.
Usage: xp_flame.py <client folder> <folder for the changed file>"""
import hashlib, os, struct, sys
NAME, MARK, STRIDE = r'c3\effect\interface\KOfire01\1.c3', '6294C785C2E9864B', 76
STEP = 728  # the length of its two longest-lasting planes: a copy begins where they end, so the flame stays equally thick

def chunks(b):
    o, L = 16, []
    while o + 8 <= len(b):
        k, n = struct.unpack('<4sI', b[o:o + 8]); L.append([k, b[o + 8:o + 8 + n]]); o += 8 + n
    if o != len(b): raise SystemExit('Unexpected end of ' + NAME)
    return L

def span(L):  # left and right end of each plane, from its corners and its place
    r = []
    for (k, p), (m, q) in zip(L[::2], L[1::2]):
        n = 4 + struct.unpack('<I', p[:4])[0]; count = sum(struct.unpack('<III', p[n:n + 12])); at = n + 12
        keys = struct.unpack('<II', q[:8])[1]
        x = [struct.unpack('<f', p[at + i * STRIDE:at + i * STRIDE + 4])[0] for i in range(count)]
        for f in (0, keys - 1): a, t = struct.unpack('<f', q[8 + f * 64:12 + f * 64])[0], struct.unpack('<f', q[56 + f * 64:60 + f * 64])[0]
        r.append((min(x) * a + t, max(x) * a + t))
    return r

def moved(q, by):
    q = bytearray(q); bones, keys = struct.unpack('<II', q[:8])
    if bones != 1 or 8 + keys * 64 > len(q): raise SystemExit('Unexpected movement in ' + NAME)
    for f in range(keys):
        o = 56 + f * 64; struct.pack_into('<f', q, o, struct.unpack_from('<f', q, o)[0] + by)
    return bytes(q)

if __name__ == '__main__':
    b = open(os.path.join(sys.argv[1], NAME), 'rb').read()
    if hashlib.sha256(b).hexdigest()[:16].upper() != MARK: raise SystemExit('Not the untouched file of the owner: ' + NAME)
    L = chunks(b); s = span(L); left, right = min(x for x, _ in s), max(x for _, x in s)
    print('planes', [(round(x), round(y)) for x, y in sorted(s)], 'length', round(right - left))
    new = [x for i in range(3) for k, q in L for x in [[k, moved(q, -i * STEP) if k == b'MOTI' else q]]]
    s = span(new); print('now', len(new) // 2, 'planes', round(min(x for x, _ in s)), round(max(x for _, x in s)))
    out = os.path.join(sys.argv[2], NAME); os.makedirs(os.path.dirname(out), exist_ok=True)
    open(out, 'wb').write(b[:16] + b''.join(k + struct.pack('<I', len(q)) + q for k, q in new)); print('READY', NAME)
