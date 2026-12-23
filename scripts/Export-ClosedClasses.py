"""Copies the rows of Monk, Pirate and Dragon-Warrior and the script of the Monk teacher to build/ClosedClasses-Backup.
Reads the owner's original data only. See docs/closed-classes.md."""
import mmap, re, shutil
from pathlib import Path
repo = Path(__file__).resolve().parents[1]; out = repo / 'build' / 'ClosedClasses-Backup'; out.mkdir(parents=True, exist_ok=True)
source = (repo / 'src/ClassicEvolution.NativeBaseline/Game/Structures/Itemtype.cs').read_text('utf-8-sig')
numbers = lambda name: {int(n) for n in re.findall(r'\d+', re.sub(r'//.*', '', source.split(' ' + name + ' = ', 1)[1].split('};', 1)[0].split('{', 1)[1]))}
kinds, packs, skills = numbers('Kinds'), numbers('Packs'), numbers('Skills')
total = {}
with open('D:/CQ GPT/Albetros1.1 source/sql/FullBackup.sql', 'rb') as f, mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ) as sql:
    # Which column holds the item or skill number, and which one the class.
    for table, column, job in (('itemtype', 0, 2), ('itemaddition', 1, None), ('droprules', 1, None), ('spellinfo', 1, None)):
        rows = []
        for m in re.finditer(rb'INSERT INTO `?' + table.encode() + rb'`? VALUES *\((.*?)\);', sql, re.S):
            v = re.findall(rb"'((?:[^'\\\\]|\\\\.)*)'|(NULL)", m.group(1)); n = int(v[column][0] or 0)
            closed = n in skills if table == 'spellinfo' else n // 1000 in kinds or n in packs or job is not None and 60 <= int(v[job][0] or 0) < 90
            if closed: rows.append(m.group(0))
        (out / (table + '.sql')).write_bytes(b'\n'.join(rows) + b'\n'); total[table] = len(rows)
client = repo / 'build/ClassicEvolution.Native/Misc/Client5987Itemtypes.txt'
rows = [l for l in client.read_text('utf-8').splitlines() if l.split('@@', 3)[0].isdigit() and (int(l.split('@@', 1)[0]) // 1000 in kinds or 60 <= int(l.split('@@', 3)[2]) < 90)]
(out / 'Client5987Itemtypes.txt').write_text('\n'.join(rows) + '\n', 'utf-8'); total['client itemtypes'] = len(rows)
shutil.copy2(repo / 'build/ClassicEvolution.Native/NPCs/8314.npc', out / '8314.npc')
shutil.copy2(repo / 'docs/closed-classes.md', out / 'README.md')
assert total['itemtype'] and total['spellinfo'] and rows, total
print('CLOSED_CLASSES_BACKUP=PASS', total)
