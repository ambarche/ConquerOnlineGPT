"""The signs of the three closed classes in the Job Center (map 1004, client 5987) go: beads (Monk), pirate hat (Pirate), nunchaku (Dragon-Warrior).
The first two are painted into tiles of the floor picture map\\puzzle\\forum.pul. The client still holds the older tiles without them in data.wdf,
behind the newer loose files; they are given out again under the same names. The third is the picture forum01.dds of its own, the only object of the
map; it becomes wholly transparent. The map file, its walls and the signs of the open classes stay as they are.
Usage: job_flags.py <client folder> <new staging folder for Updates/files>"""
import hashlib, os, struct, sys
TILE, SIGN = 'data/map/puzzle/room/forum/forum%03d.dds', 'data/map/mapobj/forum/forum01.dds'
# tile: hash of the loose file with the sign, hash of the older one in data.wdf
TILES = {5: ('CD0264CFA9B84F83', '4206EC1909CB727D'), 14: ('3C0650507B7ADB1C', '06A4064D50E777E3'), 15: ('6773C2DD76D62591', '0D361FCBA49105EA'),
         29: ('B91F06D92BDE3CB8', '30E8BDBF75497C49'), 39: ('97B352A1C541D484', '636E4F6324D7BBA2')}
SIGNMARK = '44A0CD7EBB0B8D6D'

def need(b, mark, name):
    if hashlib.sha256(b).hexdigest()[:16].upper() != mark: raise SystemExit('Not the untouched file of the owner: ' + name)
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

def clear(b):
    if b[84:88] != b'DXT3' or len(b) != 65664: raise SystemExit('Unexpected picture')
    return b[:128] + bytes(len(b) - 128)  # DXT3: alpha 0 in every block

if __name__ == '__main__':
    client, out = sys.argv[1:3]; new = {}
    from pathlib import Path
    if Path(client).resolve() in Path(out).resolve().parents:
        raise SystemExit('Stage outside the client')
    def loose(name, mark):
        with open(os.path.join(client, *name.split('/')), 'rb') as f: return need(f.read(), mark, name)
    for (i, (mark, old)), b in zip(TILES.items(), packed(client, [TILE % i for i in TILES])): loose(TILE % i, mark); new[TILE % i] = need(b, old, 'data.wdf ' + TILE % i)
    new[SIGN] = clear(loose(SIGN, SIGNMARK))
    os.makedirs(out, exist_ok=False)
    for name, b in new.items():
        path = os.path.join(out, *name.split('/')); os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, 'xb') as f: f.write(b)
    print('READY %d pictures' % len(new))
