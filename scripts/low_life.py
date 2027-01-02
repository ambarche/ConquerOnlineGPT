"""The red veil of low life (effect danger1024) of the 5987 client does not reach the edges of a screen taller than 768.
Conquer.exe plays it below a third of the life and hangs it on the middle of the screen, stretched by width / 1024 and by
(height - 142) / 626. The veil leans, so only three quarters of its height follow that stretch, and its place of 30 above
the middle grows with it: at 2560x1440 it ends 94 pixels above the bottom, as the line over the HUD that X29-01 shows.
Another lean and place of the same plane make it exactly as tall as the screen at every size; its picture stays as it is.
Usage: low_life.py <client folder> <folder for the changed file>"""
import hashlib, math, os, struct, sys
NAME, MARK = r'c3\effect\other\danger1024\1.c3', '460B7DC80756F1E0'
WIDE, TALL, HUD, LIFT = 1024, 768, 142, 30  # the sizes Conquer.exe reckons with and OffsetY of the effect in ini\c3.wdb
TURN = math.radians(30)                     # the lean of the game's view (graphic.dll), added after the stretch
OVER = 1 + 4 / TALL                         # two pixels more on each side, for the whole numbers the game rounds to
KEY, KEYS = 68, 16                          # one key of the movement: its frame and 4x4 numbers; where the keys begin

def chunks(b):
    o, L = 16, []
    while o + 8 <= len(b):
        k, n = struct.unpack('<4sI', b[o:o + 8]); L.append((k, b[o + 8:o + 8 + n])); o += 8 + n
    if o != len(b): raise SystemExit('Unexpected end of ' + NAME)
    return L

def place():
    """cos * across * stretch + sin * deep = height / 768 for every height, when stretch = (height - 142) / 626"""
    deep, down = HUD / TALL / math.sin(TURN) * OVER, (TALL - HUD) / TALL / math.cos(TURN) * OVER
    return (OVER, 0, 0, 0,  0, deep, -down, 0,  0, down, deep, 0,  0, 0, LIFT / math.cos(TURN), 1)

def moved(q):
    bones, _, kind, keys = struct.unpack('<II4sI', q[:KEYS])
    if (bones, kind, keys) != (1, b'KKEY', 2) or len(q) != KEYS + keys * KEY + 4: raise SystemExit('Unexpected movement in ' + NAME)
    q = bytearray(q)
    for i in range(keys): struct.pack_into('<16f', q, KEYS + i * KEY + 4, *place())
    return bytes(q)

if __name__ == '__main__':
    b = open(os.path.join(sys.argv[1], NAME), 'rb').read()
    if hashlib.sha256(b).hexdigest()[:16].upper() != MARK: raise SystemExit('Not the untouched file of the owner: ' + NAME)
    new = [(k, moved(q) if k == b'MOTI' else q) for k, q in chunks(b)]
    out = os.path.join(sys.argv[2], NAME); os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out, 'xb') as target:
        target.write(b[:16] + b''.join(k + struct.pack('<I', len(q)) + q for k, q in new))
    print('READY', NAME)
