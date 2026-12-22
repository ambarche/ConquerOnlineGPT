from pathlib import Path
import hashlib,json,subprocess
R=Path('D:/CQ GPT/ConquerOnlineGPT-CP03')
stage=Path('D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client')
net=stage/'Net.dll'
official=Path('D:/CQ GPT/conqer clients/6090/Net.dll')
receipt=R/'docs/inventory/gate2-partA-step3-net-20261222.json'
if receipt.exists():raise SystemExit('Step 3 already completed')
if not net.is_file() or not official.is_file():raise SystemExit('Missing Net source')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
if sha(net)!=sha(official):raise SystemExit('Official 6090 Net SHA mismatch')
imports=json.loads((R/'docs/inventory/cp03-client-trust-batch-20261222.json').read_text(encoding='utf-8'))
n=next(x for x in imports['files'] if x['file']=='Net.dll')
c=next(x for x in imports['files'] if x['file']=='Conquer.exe')
hooks={'SetWindowsHookExA','UnhookWindowsHookEx','CallNextHookEx'}
if not hooks.issubset(set(n['sensitiveImports'])):raise SystemExit('Net hook import drift')
if 'net.dll' in [x.lower() for x in c.get('importModules',[])]:raise SystemExit('Net import present, owner decision changed')
doc={'unit':'PART A step3','removedStagedOnly':'Net.dll','path':str(net),'sha256':sha(net),
 'official6090Path':str(official),'official6090SHAEqual':True,
 'hookAPIs':sorted(hooks),'ConquerDirectImport':False,
 'indirectOrDynamicNeed':'UNVERIFIED until client startup log',
 'lowLevelHookIdReferences':'UNVERIFIED', 'NetPinned':False,
 'clientStarted':False,'originalModified':False}
net.unlink()
if net.exists():raise SystemExit('Stage-only Net removal failed')
receipt.write_text(json.dumps(doc,indent=2)+'\n',encoding='utf-8')
status=R/'docs/STATUS.md'
a=status.read_text(encoding='utf-8-sig').splitlines()
if len(a)!=60 or 'PART A IN PROGRESS' not in a[2]:raise SystemExit('STATUS drift')
a[2]='2. PART A IN PROGRESS — steps 1-3 staged copies removed: msvcp60/mfcm90, revoked ndist/NDSound, Net (unapproved global input hooks). NEXT step 4 official 5987/6090 provenance; no Part C, no client execution.'
status.write_text('\n'.join(a)+'\n',encoding='utf-8')
def git(*args):
 p=subprocess.run(['git','-C',str(R),*args],capture_output=True,text=True)
 if p.returncode:raise RuntimeError('git '+str(args)+': '+(p.stdout+p.stderr)[-250:])
 return p.stdout.strip()
git('add','--','docs/STATUS.md',receipt.relative_to(R).as_posix(),'scripts/Gate2-PartA-Step3.py')
git('diff','--cached','--check')
git('commit','-m','Part A step3 exclude staged Net with official SHA and hook evidence')
git('push','origin','HEAD:main')
print('STEP3_CHECKPOINT='+git('rev-parse','--short','HEAD'))
print('STAGED_NET_EXCLUDED; CONQUER_NO_DIRECT_IMPORT; HOOKS='+','.join(sorted(hooks)))
