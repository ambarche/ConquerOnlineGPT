"""Write the file index of D:\\CQ GPT that Work.ps1 find searches. Reads names, sizes and dates only."""
import os
import sys
import time

ROOT, OUT = sys.argv[1], sys.argv[2]
SKIP_DIRS = {'.git', '.svn', 'node_modules', '.worker-state', 'obj'}
KEEP = {'.cs', '.cpp', '.c', '.h', '.hpp', '.vb', '.sql', '.sln', '.csproj', '.vcxproj', '.vcproj', '.ini', '.cfg',
        '.config', '.xml', '.md', '.txt', '.ps1', '.py', '.cmd', '.bat', '.exe', '.dll', '.dat', '.rar', '.7z', '.zip'}

rows, stack = [], [ROOT]
while stack:
    try:
        entries = list(os.scandir(stack.pop()))
    except OSError:
        continue
    for entry in entries:
        if entry.is_dir(follow_symlinks=False):
            if entry.name not in SKIP_DIRS:
                stack.append(entry.path)
        elif os.path.splitext(entry.name)[1].lower() in KEEP:
            info = entry.stat(follow_symlinks=False)
            date = time.strftime('%Y-%m-%d', time.localtime(info.st_mtime))
            rows.append(f'{os.path.relpath(entry.path, ROOT)}\t{info.st_size}\t{date}')

with open(OUT, 'w', encoding='utf-8') as file:
    file.write('\n'.join(sorted(rows)))
print(f'{len(rows)} files indexed')
