"""The login window of the 5987 client (data\\main\\start.dat): one server, no More, no figure of a closed class, wide screens filled.
Uses only pictures of the owner's own client. Needs class_window.py beside it.
Usage: login_window.py <client folder> <folder for the changed file>"""
import os, struct, sys, zlib
import class_window as c
from class_window import Place, place, tags, pack, push, GET, SET, LESS, NOT, POP, CALL

NAME, MARK = r'data\main\start.dat', 'EF43FDE585DC4425'
SERVER, PICTURE = 'Champions_EU', 'Group10/server1.swf'
MEMBER, METHOD, SETM, OBJECT, FUNCTION = b'\x4e', b'\x52', b'\x4f', b'\x43', b'\x9b'
AND, STRICT = b'\x10', b'\x66'
BLACK, CLOUD, FIGURE_PICTURE, FIGURE, BARS = 900, 901, 902, 903, 904

def function(body, *names):
    head = b'\0' + struct.pack('<H', len(names)) + b''.join(n.encode() + b'\0' for n in names) + struct.pack('<H', len(body))
    return FUNCTION + struct.pack('<H', len(head)) + head + body
def when(code): return NOT + c.jump_if(code)  # what is on the stack decides
def get(*path):
    b = push(path[0]) + GET
    for p in path[1:]: b += push(p) + MEMBER
    return b

def black(depth, x, y, w, h):  # a piece of the black shape, 100 by 100, stretched
    t = place(depth, BLACK, w / 100, x, y); p = Place(t[1]); p.m[1] = round(h / 100 * 65536); return [26, p.bytes()]

def shape(char, box, rects, picture=None, color=b'\0\0\0', at=(0, 0)):
    """A flat picture made of rectangles, filled with a bitmap of the file or one colour."""
    o = c.Out(); v = [round(x * 20) for x in box]; n = c.need(*v); o.u(n, 5)
    for x in (v[0], v[2], v[1], v[3]): o.u(x, n)
    b = struct.pack('<H', char) + o.bytes() + b'\1'
    b += b'\x41' + struct.pack('<H', picture) + c.put_matrix([20 * 65536, 20 * 65536, 0, 0, at[0] * 20, at[1] * 20]) if picture is not None else b'\0' + color
    b += b'\0'; o = c.Out(); o.u(1, 4); o.u(0, 4)
    for x0, y0, x1, y1 in rects:
        x, y, w, h = [round(t * 20) for t in (x0, y0, x1 - x0, y1 - y0)]; n = c.need(x, y)
        o.u(0, 1); o.u(0b00101, 5); o.u(n, 5); o.u(x, n); o.u(y, n); o.u(1, 1)
        for up, d in ((0, w), (1, h), (0, -w), (1, -h)):
            n = max(2, c.need(d)); o.u(0b11, 2); o.u(n - 2, 4); o.u(0, 1); o.u(up, 1); o.u(d, n)
    o.u(0, 6); return [2, b + o.bytes()]

def clean(tag, w, h):
    """The picture without its light dust, which was made for the paper of the class window and not for a dark background."""
    n = struct.unpack('<I', tag[2:6])[0]; a = zlib.decompress(tag[6 + n:])
    if len(a) != w * h: raise SystemExit('Unexpected size of the figure')
    a = bytes(255 if v >= 250 else 0 for v in a)
    def three(line, how): return [how(line[max(0, i - 1)], line[i], line[min(len(line) - 1, i + 1)]) for i in range(len(line))]
    def both(a, how):
        rows = [three(a[y * w:y * w + w], how) for y in range(h)]
        return bytes(v for y in range(h) for v in map(how, rows[max(0, y - 1)], rows[y], rows[min(h - 1, y + 1)]))
    a = both(both(a, min), lambda x, y, z: (x + y + z) // 3)
    return tag[2:6 + n] + zlib.compress(a, 9)

def server_code():
    """Behind the program of the server window. The names of the original functions stay, so the game talks to it as before.
    The one server is always shown and chosen, whatever the game says about the last login or new servers."""
    own = push('name', SERVER, 'pic', PICTURE, 'hintWord', SERVER, 'state') + get('ownState') + push(4) + OBJECT
    keep = when(b'')  # nothing to do, see below
    state = get('o') + when(push('ownState') + get('o', 'state') + SET)
    show = state + own + push(1) + push('showSaved') + CALL + POP
    show += push(12) + push(1) + get('ssOld') + push('gotoAndStop') + METHOD + POP
    code = push('ownState', 2) + SET + push('showSaved') + get('setSaveServer') + SET
    code += push('setSaveServer') + function(show, 'o') + SET
    code += push('setData') + function(push('isGetNewServer', 1) + SET + push(0) + push('visibleRecommondPanel') + CALL + POP, 'a') + SET
    return code + b'\x96\1\0\2' + push(1) + push('setSaveServer') + CALL + POP  # once at the start, with null

def choose_code():
    """A client that was on another server before goes back to the own one, once, soon after the window is there."""
    say = lambda cmd: push('0') + push(cmd) + push(2) + push('setCmd2VC') + CALL + POP
    act = say('CMD_SELECTGROUP') + say('CMD_SELECTSERVER') + push('currentR', 0) + SET + push('currentS', 0) + SET
    once = get('ownCheck') + push(1) + push('clearInterval') + CALL + POP
    once += get('currentR') + NOT + get('currentS') + NOT + AND + NOT + when(act)
    return push('ownCheck') + push(700) + function(once) + push(2) + push('setInterval') + CALL + SET + b'\0'

def login(L, other):
    picture = [b for t, b in other if t == 35 and b[:2] == struct.pack('<H', 162)][0]  # the Trojan of the class window
    new = []; frame = 1; done = set()
    for t, b in L:
        i = struct.unpack('<H', b[:2])[0] if len(b) > 1 else None
        if t == 39 and i == 267:  # the background: clouds from the corner of the old picture, mirrored to all sides
            new += [shape(BLACK, (0, 0, 100, 100), [(0, 0, 100, 100)]),
                    shape(CLOUD, (0, -40, 512, 728), [(0, -40, 183, 728), (183, -40, 512, 140), (183, 445, 512, 728)], 265, at=(0, -40)),
                    [35, struct.pack('<H', FIGURE_PICTURE) + clean(picture, 506, 590)], shape(FIGURE, (0, 0, 506, 590), [(0, 0, 506, 590)], FIGURE_PICTURE)]
            b = b[:4] + pack([black(1, -1400, -60, 3824, 860), place(2, CLOUD), place(3, CLOUD, -1, 1023.5), place(4, CLOUD, -1, 0.5), place(5, CLOUD, 1, 1023), [1, b''], [0, b'']]); done.add(1)
        if t == 39 and i == 285:
            inner = []
            for u, x in tags(b, 4):
                if u == 26:
                    p = Place(x)
                    if p.id in (269, 275, 282) or p.id == 284 and p.depth in (10, 23): continue
                    if p.id == 284: p.m = [round(1.5 * 65536), round(1.5 * 65536), 0, 0, 215 * 20, 215 * 20]
                    if p.id == 272: p.m[4], p.m[5] = 118 * 20, 370 * 20
                    x = p.bytes()
                    if p.id == 272: f = place(3, FIGURE, 0.92, 545, 96); q = Place(f[1]); q.m[1] = q.m[0]; inner.append([26, q.bytes()])
                if u == 12:
                    if x[-1:] != b'\0': raise SystemExit('Unexpected end of the program')
                    x = x[:-1] + server_code() + b'\0'; done.add(2)
                inner.append([u, x])
            b = b[:4] + pack(inner)
        if t == 26 and Place(b).id == 474:
            new.append([39, struct.pack('<HH', BARS, 1) + pack([place(1, 474, -1, 0), place(2, 474, -1, 2048), place(3, 474), [1, b''], [0, b'']])])
            p = Place(b); p.id = BARS; b = p.bytes(); done.add(3)
        if t == 26 and frame == 1 and Place(b).id == 445:  # the opening is 1024 wide: black at its sides until it is over
            new += [black(337, -1400, -60, 1400, 900), black(338, 1024, -60, 1400, 900)]; done.add(5)
        if t == 1:
            frame += 1
            if frame == 3: gone = [[28, struct.pack('<H', x)] for x in (337, 338)]; new.append([t, b]); new += gone; continue
            if frame == 4: new.append([12, choose_code()]); done.add(4)
        new.append([t, b])
    if done != {1, 2, 3, 4, 5}: raise SystemExit('Login window: %s' % done)
    c.wide_mask(new, {288, 351}); return new

if __name__ == '__main__':
    client, out = sys.argv[1:3]
    v, h, L = c.read(os.path.join(client, NAME.replace('\\', os.sep)), MARK)
    _, _, other = c.read(os.path.join(client, r'data\main\flash\characterInAndOut.swf'.replace('\\', os.sep)), c.SOURCES[r'data\main\flash\characterInAndOut.swf'])
    c.write(os.path.join(out, NAME.replace('\\', os.sep)), v, h, login(L, other)); print('READY', NAME)
