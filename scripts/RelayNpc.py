"""Extended npcfind.py export for Relay. Only local reference dumps are read."""
from collections import deque
from pathlib import Path
import re
import subprocess
import sys


def rows(line):
    # npcfind.py VALUES format, including quoted commas and escaped quotes.
    fields = []
    for match in re.finditer(r"'((?:\\.|[^'\\])*)'|([^,()']+)|([,)])", line):
        quoted, plain, end = match.groups()
        if end:
            if end == ')':
                yield fields
                fields = []
        elif quoted is not None:
            fields.append(re.sub(r'\\(.)', r'\1', quoted))
        elif plain.strip():
            fields.append(plain.strip())


def load(path):
    tables = {k: {} for k in ('npc', 'dynanpc', 'task', 'action')}
    insert = re.compile(r'\s*INSERT INTO \x60?cq_(npc|dynanpc|task|action)\x60?\s+.*?VALUES', re.I)
    with path.open(encoding='utf8', errors='replace') as source:
        for number, line in enumerate(source, 1):
            m = insert.match(line)
            if m:
                table = tables[m[1].lower()]
                for row in rows(line[m.end():]):
                    table[str(int(row[0]))] = number, row
    return tables


def chains(tables, ids, tasks):
    todo = deque((kind, uid) for kind in ('npc', 'dynanpc') for uid in sorted(ids)
                 if uid in tables[kind])
    todo.extend(('task', uid) for uid in sorted(tasks))
    seen = set()
    while todo:
        kind, uid = todo.popleft()
        if not uid.isdecimal() or not int(uid):
            continue
        uid = str(int(uid))
        if (kind, uid) in seen:
            continue
        seen.add((kind, uid))
        if uid not in tables[kind]:
            yield f'UNKNOWN cq_{kind} {uid}'
            continue
        number, row = tables[kind][uid]
        yield f'{number} cq_{kind} {row}'
        if kind in ('npc', 'dynanpc'):
            todo.extend(('task', v) for v in row[10:18])  # task0..7 in both dumps
            continue
        todo.extend(('action', v) for v in row[1:3])
        if kind == 'action':
            # Canyon GameAction.cs MenuLink/Edit, RandAction and ChangeName.
            args = row[5].split()
            if row[3] in ('102', '103'):
                if len(args) > 1 and args[1].isdecimal():
                    todo.append(('task', args[1]))
                else:
                    yield f'UNKNOWN answer of {uid}'
            elif row[3] == '122':
                todo.extend(('action', v) for v in args)
            elif row[3] in ('220', '732') and args:
                todo.append(('action', args[0]))


def prepare(task, state, root):
    # Relay's own instructions can mention NPCs as examples.
    if re.search(r'\.worker-state[\\/]relay-task\.txt\b', task, re.I):
        return ''
    match = re.match(r'(?:@\w+\s+)?([A-Z]+\d+)\b', task, re.I)
    title = re.split(r'\s+Task in |\.worker-state[\\/]', task, maxsplit=1, flags=re.I)[0]
    parts = [task]
    if match:
        header = re.compile(r'^(?:\([a-z]\)\s+)?' + match[1] + r'\b', re.I)
        for name in dict.fromkeys(re.findall(r'\.worker-state[\\/]([\w-]+\.txt)', task)):
            lines = (state / name).read_text(encoding='utf-8-sig').splitlines()
            active = False
            for i, line in enumerate(lines, 1):
                if not line.strip() or re.match(r'^(?:\([a-z]\)\s+)?[A-Z]+\d+\b', line):
                    active = False
                if header.match(line):
                    active = True
                if active:
                    parts.append(f'{name}:{i}: {line}')
    context = '\n'.join([title] + [line.split(': ', 1)[1] for line in parts[1:]])
    if not re.search(r'\b(?:npcs?|quests?|questinfo|cq_npc|uids?)\b|npc-task\.txt', task + '\n' + context, re.I):
        return ''
    candidates = re.sub(r'[^.\n]*\bbelongs to [A-Z]+\d+\b[^.\n]*', '', context)
    candidates = re.sub(r'\b(?:map|mission|task|level|line)\s+\d+', '', candidates, flags=re.I)
    candidates = re.sub(r'\b\d+,\d+\b', '', candidates)
    ids = set(re.findall(r'\b\d{3,10}\b', candidates))
    ids.update(re.findall(r'\b(?:npc|uid)\s*[:=#]?\s*(\d+)', context, re.I))
    for a, b in re.findall(r'\b(\d+)\s*(?:to|-)\s*(\d+)\b', candidates):
        if 0 <= int(b) - int(a) <= 10000:
            ids.update(map(str, range(int(a), int(b) + 1)))
    tasks = set(re.findall(r'\b(?:cq_)?tasks?\s+(\d+)', context, re.I))
    ini = root / 'ClientCandidates/5987-PEQualifiedStage-20261218/Client/ini/Questinfo.ini'
    parts.append(str(ini))
    quests = ini.read_text(encoding='cp1252', errors='replace')
    quest_npcs = set()
    for section in re.split(r'(?m)(?=^\[\d+\])', quests):
        name = re.search(r'(?m)^Name=(.+)', section)
        npcs = set(re.findall(r'(?m)^(?:Begin|Finish)NpcId=(\d+)', section)) - {'0'}
        mission = re.search(r'(?m)^MissionId=(\d+)', section)
        if (npcs & ids or (mission and re.search(r'\bmission(?:id)?[ =]+' + mission[1] + r'\b', context, re.I)) or
                (name and name[1].strip() and name[1].strip().lower() in context.lower())):
            parts.append(section.rstrip())
            quest_npcs.update(npcs)
    ids.update(quest_npcs)
    if parts[-1] == str(ini):
        parts.append('UNKNOWN matching quest')
    parts.append('Candidate IDs from task text may include unrelated numbers. Verify all matches.')
    for relative in ('5517-CandidateReview/FoxConquer5517/Database/zf.sql',
                     'ClientCandidates/Canyon6090-Evaluation/sql/dump-cq-202402181058.sql'):
        path = root / relative
        parts.append(f'{path} (SQL line, table, row)')
        parts.extend(chains(load(path), ids, tasks))
    return '\n'.join(parts)


if __name__ == '__main__':
    target = Path(sys.argv[1]).resolve()
    state = Path(sys.argv[2]).resolve() if len(sys.argv) > 2 else target.parent.parent
    # Keep task inputs in this worktree, but read shared dumps beside the main checkout.
    checkout = state.parent
    if (checkout / '.git').is_file():
        common = subprocess.check_output(
            ['git', '-C', str(checkout), 'rev-parse', '--path-format=absolute', '--git-common-dir'],
            encoding='utf-8',
        )
        checkout = Path(common.rstrip('\r\n')).parent
    evidence = prepare(target.read_text(encoding='utf-8-sig'), state, checkout.parent)
    target.write_text(evidence, encoding='utf8')
