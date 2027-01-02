"""The Flowers Ranking window (355) of the 5987 client.
Conquer.exe gives its Confirm button the number 1537 (0x4A4ADB), but GUI.ini has the place of that button only under the old number 2, in every
version of the client, so it is drawn far below the window. This adds the place under 1537 and leaves 2 as it is. The eight labels with their
numbers go up 4 or 5 pixels, off the buttons below them and off each other, and "Flower Sender" goes 9 to the left, off the word "Rose".
Usage: flower_window.py <client folder> <folder for the changed files>"""
import hashlib, os, re, sys
FILES = {'GUI.ini': '18740E8BC83778E9128816C74084343DD73E4FF05ADB948BB5156AFD4E72BBFA', 'GUI800X600.ini': '0A917CDF3AA4A920A187A3BE34DCEC63B11FCA6E05FAD222F98055FE339A4A02'}
TODAY, ALL = (1582, 1584, 1586, 1588, 1507, 1034, 1032, 1030), (1583, 1585, 1587, 1589, 1508, 1509, 1033, 1031)  # labels, then their numbers
MOVES = {**{i: (0, -5) for i in TODAY}, **{i: (0, -4) for i in ALL}, 1037: (-9, 0)}

def block(b, i):
    """the section of control i of the window: where it begins and ends"""
    found = [(m.start(), m.end()) for m in re.finditer(rb'(?m)^\[355-%d\][^\n]*\n(?:(?!\[)[^\n]*\n)*' % i, b)]
    if len(found) != 1: raise SystemExit('Control 355-%d is there %d times' % (i, len(found)))
    return found[0]

def changed(b):
    if b'[355-1537]' in b: raise SystemExit('The Confirm button has a place already')
    for i, move in MOVES.items():
        at, end = block(b, i); part = b[at:end]
        for name, by in zip((b'x', b'y'), move):
            part, n = re.subn(rb'(?m)^' + name + rb'=(\d+)', lambda m: name + b'=%d' % (int(m[1]) + by), part)
            if n != 1: raise SystemExit('Control 355-%d has no single place' % i)
        b = b[:at] + part + b[end:]
    at, end = block(b, 2); return b[:end] + b[at:end].replace(b'[355-2]', b'[355-1537]', 1) + b[end:]

if __name__ == '__main__':
    client, out = sys.argv[1:3]; new = {}
    for name, mark in FILES.items():
        with open(os.path.join(client, 'ini', name), 'rb') as f: b = f.read()
        if hashlib.sha256(b).hexdigest().upper() != mark: raise SystemExit('Not the file of patch 5986: ' + name)
        new[name] = changed(b)
    os.makedirs(os.path.join(out, 'ini'), exist_ok=True)
    for name, b in new.items():
        with open(os.path.join(out, 'ini', name), 'wb') as f: f.write(b)
    print('READY ' + ' '.join(new))
