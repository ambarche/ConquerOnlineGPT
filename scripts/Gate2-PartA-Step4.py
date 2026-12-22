from pathlib import Path
import hashlib,json,subprocess
R=Path('D:/CQ GPT/ConquerOnlineGPT-CP03')
S=Path('D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client')
official=Path('D:/CQ GPT/conqer clients/6090')
source=R/'src/ClassicEvolution.NativeBaseline/Launcher/OriginalBaseline.cs'
receipt=R/'docs/inventory/gate2-partA-step4-provenance-20261222.json'
if receipt.exists():raise SystemExit('Step4 already recorded, no changes')
sha=lambda f:hashlib.sha256(f.read_bytes()).hexdigest().upper()
names=['Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll']
rows=[]
for n in names:
    p=S/n;q=official/n
    if not p.is_file() or not q.is_file():raise SystemExit('Official path missing '+n)
    same=sha(p)==sha(q)
    rows.append({'file':n,'stagedPath':str(p),'stagedSHA256':sha(p),
        'official6090Path':str(q),'official6090SHA256':sha(q),
        'identicalToOfficial6090':same,
        'independentOfficial5987Evidence':'NOT_ESTABLISHED',
        'approvedPin':same})
    print(n+': OFFICIAL_6090_MATCH='+str(same)+' SHA='+sha(p))
if sum(x['approvedPin'] for x in rows)!=1:raise SystemExit('Official 6090 matrix drift')
text=source.read_text(encoding='utf-8-sig')
for x in rows:
    if x['approvedPin']:continue
    n=x['file'];line='  if(String.Equals(relative,"'+n+'",StringComparison.OrdinalIgnoreCase)) expected="'+x['stagedSHA256']+'";\n'
    if text.count(line)!=1:raise SystemExit('Exact pin source drift '+n)
    text=text.replace(line,'',1)
source.write_text(text,encoding='utf-8')
doc={'unit':'PART A step4','ownerOfficialChainRequirement':'6090 package or independently verified official 5987 only, never -NewGeneration-.rar',
     'files':rows,'withdrawnUnprovenExpiredPins':[r['file'] for r in rows if not r['approvedPin']],
     'verifiedNdSafeDllPinRetained':True,'noStagedFileRemovedHere':True,
     'noClientStarted':True}
receipt.write_text(json.dumps(doc,indent=2)+'\n',encoding='utf-8')
status=R/'docs/STATUS.md'
lines=status.read_text(encoding='utf-8-sig').splitlines()
if len(lines)!=60 or 'PART A IN PROGRESS' not in lines[2]:raise SystemExit('STATUS drift')
lines[2]='2. PART A IN PROGRESS — steps 1-4: staged six removals; official 6090 proves NdSafeDll only; Chat/GameData/RoleView pins withdrawn (no independent official 5987 proof). NEXT step 5 Assist sandbox-only; Part C prohibited.'
status.write_text('\n'.join(lines)+'\n',encoding='utf-8')
def git(*args):
 p=subprocess.run(['git','-C',str(R),*args],capture_output=True,text=True)
 if p.returncode:raise RuntimeError('Git '+str(args)+': '+(p.stderr+p.stdout)[-300:])
 return p.stdout.strip()
git('add','--','src/ClassicEvolution.NativeBaseline/Launcher/OriginalBaseline.cs','docs/STATUS.md',
    receipt.relative_to(R).as_posix(),'scripts/Gate2-PartA-Step4.py')
git('diff','--cached','--check')
git('commit','-m','Part A step4 withdraw three unproven legacy DLL pins; retain official 6090 NdSafeDll')
git('push','origin','HEAD:main')
print('STEP4_CHECKPOINT='+git('rev-parse','--short','HEAD')+' UNPROVEN_PINS_REJECTED=3')
