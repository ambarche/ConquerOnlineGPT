from pathlib import Path
import hashlib,re
root=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
sources=[root/'Combat5517-GuildMagicDef'/'Database.cs',
         root/'Build-v3'/'WorldOverlay'/'Database.cs',
         Path(r'D:\CQ GPT\Albetros1.1 source\Albetros.Game\Database\Database.cs')]
def extract(s,name):
 p=s.index(name)
 i=s.index('{',p)
 depth=0
 for j in range(i,len(s)):
  if s[j]=='{':depth+=1
  elif s[j]=='}':
   depth-=1
   if depth==0:return s[p:j+1]
 raise RuntimeError('Malformed method source')
methods=[extract(f.read_text(encoding='utf-8-sig'),'internal static ItemMoveResult ExecuteInventoryTransaction') for f in sources]
checks={
 'InnoDB engine guard':r'ENGINE=.InnoDB.',
 'Serializable isolation':r'BeginTransaction\(System\.Data\.IsolationLevel\.Serializable\)',
 'Owner FOR UPDATE':r'Characters WHERE UID=@owner FOR UPDATE',
 'Inventory FOR UPDATE':r'Items WHERE Owner=@owner AND Position=0 ORDER BY UID FOR UPDATE',
 'Source ValidInventoryWrites precondition':r'!ValidInventoryWrites\(rows, writes\)',
 'Single-row affected guard':r'ExecuteNonQuery\(\) != 1',
 'Readback conflict guard':r'Inventory readback conflict',
 'Owner recheck before commit':r'if \(!owns\(\)\) throw new InvalidOperationException\("Inventory owner changed"\)',
 'Transaction commit':r'tx\.Commit\(\)',
 'Exception rollback':r'tx\.Rollback\(\)',
 'Rollback failure indeterminate':r'catch \(Exception\) \{ return ItemMoveResult\.Indeterminate; \}',
 'Commit uncertainty indeterminate':r'committing \? ItemMoveResult\.Indeterminate : ItemMoveResult\.Rejected',
}
if len(set(methods))!=1:raise AssertionError('ExecuteInventoryTransaction diverged among sources')
count=0
for name,pattern in checks.items():
 ok=bool(re.search(pattern,methods[0]))
 print(('PASS' if ok else 'FAIL'),name)
 count+=ok
print('GUARD_AUDIT='+str(count)+'/'+str(len(checks)))
print('EXACT_EXECUTE_METHOD_SHA256='+hashlib.sha256(methods[0].encode()).hexdigest().upper())
print('STATIC_GUARD_ONLY; IDbConnection and rollback are NOT executed')
if count<len(checks):raise SystemExit(1)
