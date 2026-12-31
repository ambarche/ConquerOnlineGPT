"""Where a player can stand, taken from the maps of the 5987 client.

The server came with maps of 2011. On many of them the client of today has other walls, so the server sent the player back
from places where the client let him go. Every map that differs is written again in the format of the server
(.smap); the maps that are the same are left alone. The maps of 2011 have the scenes (bridges, stairs) mirrored and one
tile off, so they prove the format of the tiles, not the place of the scenes. cells.txt beside maps.txt lists every map.
"""
import hashlib, struct, subprocess
from pathlib import Path

# Twin City and Training Ground have another size; their places are translated in NewTwinCity (Handlers\Portal.cs).
TRANSLATED = {1002, 1039}
FREE = bytes([1]) + bytes(255)
BITS = [bytes((v >> i) & 1 for i in range(8)) for v in range(256)]

def map_names(data):
    count = struct.unpack_from('<I', data)[0]; at = 4; names = {}
    for _ in range(count):
        number, size = struct.unpack_from('<II', data, at); at += 8
        names.setdefault(number, data[at:at + size].decode('latin1')); at += size + 4
    if at != len(data): raise RuntimeError('GameMap.dat has another format')
    return names

def scene_parts(data):
    count = struct.unpack_from('<I', data)[0]; at = 4; parts = []
    for _ in range(count):
        at += 332; w, h, _, x, y, _ = struct.unpack_from('<IIIiiI', data, at); at += 24
        cells = struct.unpack_from('<%di' % (w * h * 3), data, at); at += w * h * 12
        parts.append((w, h, x, y, cells[0::3], cells[2::3]))
    if at != len(data): raise RuntimeError('A scene has another format')
    return parts

def walkable(data, read_scene):
    """Standing cells, portals and signed little-endian heights, including closed cells crossed in flight."""
    w, h = struct.unpack_from('<II', data, 268); at = 276; free = bytearray()
    heights = bytearray(w * h * 2)
    for row in range(h):
        if any(data[at + 1:at + w * 6:6]): raise RuntimeError('A tile has another format')
        for b in (0, 1):
            heights[row*w*2+b:(row+1)*w*2:2] = data[at+4+b:at+w*6:6]
        free += data[at:at + w * 6:6].translate(FREE); at += w * 6 + 4
    count = struct.unpack_from('<I', data, at)[0]; at += 4
    portals = [struct.unpack_from('<II', data, at + 12 * i) for i in range(count)]; at += 12 * count
    layers = struct.unpack_from('<I', data, at)[0]; at += 4
    for _ in range(layers):
        kind = struct.unpack_from('<I', data, at)[0]; at += 4
        if kind == 1:
            path = data[at:at + 260].split(b'\0')[0].decode('latin1'); ox, oy = struct.unpack_from('<II', data, at + 260); at += 268
            # The first tile of a part lies on its anchor, the others go back from there on both axes
            # (OpenConquer, DMapTerrainAttachmentSource.cs). Log of 25 Dec on 1012: the client went to 229,195, 171,145 and
            # 157,134, the anchors of stand04 and stand03, whose only open corner is the first tile. The rails of
            # bridgeA also meet at its end parts only this way.
            for pw, ph, sx, sy, mask, delta in read_scene(path):
                for j in range(ph):
                    for i in range(pw):
                        x, y = ox + sx - i, oy + sy - j
                        if 0 <= x < w and 0 <= y < h:
                            cell, part = y * w + x, j * pw + i
                            free[cell] = int(mask[part] == 0)
                            # OpenConquer MapTerrainCollisionComposer adds each layer in file order.
                            z = struct.unpack_from('<h', heights, cell * 2)[0] + delta[part]
                            struct.pack_into('<H', heights, cell * 2, z & 65535)
        elif kind in (4, 10, 15): at += {4: 416, 10: 72, 15: 276}[kind]
        else: raise RuntimeError('Unknown layer in a map: %d' % kind)
    return w, h, bytes(free), portals, heights

def server_tiles(data):
    _, count, w, h = struct.unpack_from('<IIII', data)
    return w, h, b''.join(BITS[v] for v in data[16:16 + count])[:w * h]

def compared(number, name, w, h, free, ow, oh, old):
    """One line of cells.txt: the open cells of the client and how many the map of 2011 had closed or open instead."""
    line = '%d %s %dx%d open=%d' % (number, name, w, h, sum(free))
    if (w, h) != (ow, oh): return line + ' server=%dx%d %s\n' % (ow, oh, 'translated' if number in TRANSLATED else 'left as it is')
    a, b = int.from_bytes(free, 'little'), int.from_bytes(old, 'little')
    return line + ' opened=%d closed=%d\n' % ((a & (a ^ b)).bit_count(), (b & (a ^ b)).bit_count())

def server_map(number, w, free, portals):
    cells = w * w; packed = 0
    for bit in range(8): packed |= int.from_bytes(free[bit::8], 'little') << bit
    # The legacy packed field cannot hold signed client heights. Keep those separately.
    return (struct.pack('<IIII', number, cells // 8 + 1, w, w) + packed.to_bytes(cells // 8, 'little') + bytes(1 + 4 + cells // 4 - 1 + 5) +
            struct.pack('<I', len(portals)) + b''.join(struct.pack('<HH', x, y) for x, y in portals))

def made_by():
    """First line of cells.txt: maps made by another version of this file are made again, else the old ones would stay for ever."""
    return 'native_maps.py ' + hashlib.sha256(Path(__file__).read_bytes().replace(b'\r\n', b'\n')).hexdigest().upper()

def verified(target, expected):
    listing = target / 'maps.txt'; cells = target / 'cells.txt'
    if not cells.is_file() or cells.read_text('latin1').split('\n', 1)[0] != made_by(): return False
    if not listing.is_file() or hashlib.sha256(listing.read_bytes()).hexdigest().upper() != expected: return False
    for line in listing.read_text('ascii').splitlines():
        name, _, sha = line.split(' '); f = target / name
        if not f.is_file() or hashlib.sha256(f.read_bytes()).hexdigest().upper() != sha: return False
    return True

def write(client, pinned, server, target):
    """Reads only client files whose hash is in the approved manifest. Returns the hash of maps.txt."""
    def read(name):
        data = (client / name).read_bytes()
        if hashlib.sha256(data).hexdigest().upper() != pinned[name.replace('/', '\\').lower()]: raise RuntimeError('Client file differs from the manifest: ' + name)
        return data
    names = map_names(read('ini/GameMap.dat')); scenes = {}; files = {}; cells = []
    def scene(path):
        path = path.replace('\\', '/')
        if path not in scenes: scenes[path] = scene_parts(read(path))
        return scenes[path]
    for f in sorted(server.glob('*.smap'), key=lambda p: int(p.stem)):
        number = int(f.stem)
        if number in (1927, 2056): continue
        if number not in names: continue
        name = names[number]; data = read(name)
        if name.lower().endswith('.7z'):
            data = subprocess.run([r'C:\Windows\System32\tar.exe', '-xOf', str(client / name)], stdout=subprocess.PIPE, check=True).stdout
        w, h, free, portals, heights = walkable(data, scene); ow, oh, old = server_tiles(f.read_bytes())
        cells.append(compared(number, name, w, h, free, ow, oh, old))
        # Another size means other places, so without a translation the map stays as it is.
        if w != h or w % 4 or number not in TRANSLATED and (w, h) != (ow, oh): continue
        if heights.count(0) != len(heights):
            files['heights/%d.bin' % number] = (0, struct.pack('<I', w) + heights)
        if number not in TRANSLATED and free == old: continue
        files['map/smap/%d.smap' % number] = (w, server_map(number, w, free, portals))
    # Frozen Grotto II is absent from Albetros and VI has different dimensions.
    for number in (1927, 2056):
        name = names[number]
        read(name)  # enforce the same client manifest as the other archives
        data = subprocess.run([r'C:\Windows\System32\tar.exe', '-xOf', str(client / name)], stdout=subprocess.PIPE, check=True).stdout
        w, h, free, portals, heights = walkable(data, scene)
        if w != h or w % 4: raise RuntimeError('Invalid Grotto dimensions')
        cells.append('%d %s %dx%d open=%d client terrain\n' % (number, name, w, h, free.count(1)))
        if heights.count(0) != len(heights):
            files['heights/%d.bin' % number] = (0, struct.pack('<I', w) + heights)
        files['map/smap/%d.smap' % number] = (w, server_map(number, w, free, portals))
    numbers = [int(n.split('/')[2][:-5]) for n in files if n.endswith('.smap')]; listing = [struct.pack('<I', len(numbers))]
    for n in numbers: path = ('map/map/%d.DMap' % n).encode('ascii'); listing.append(struct.pack('<II', n, len(path)) + path + struct.pack('<I', 256))
    files['ini/GameMap.dat'] = (0, b''.join(listing)); lines = []
    for name, (w, data) in files.items():
        f = target / name; f.parent.mkdir(parents=True, exist_ok=True)
        if not f.is_file() or f.read_bytes() != data: f.write_bytes(data)
        lines.append('%s %d %s\n' % (name, w, hashlib.sha256(data).hexdigest().upper()))
    (target / 'cells.txt').write_text(made_by() + '\n' + ''.join(cells), encoding='latin1')
    text = ''.join(lines).encode('ascii'); (target / 'maps.txt').write_bytes(text)
    return hashlib.sha256(text).hexdigest().upper()
