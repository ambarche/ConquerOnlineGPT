from pathlib import Path
import json, subprocess, hashlib
R=Path('D:/CQ GPT/ConquerOnlineGPT-CP03')
B=R/'build/ClassicEvolution.Native'
A=json.loads((B/'Gate2.PinAssertions.json').read_text(encoding='utf-8-sig'))
X=json.loads((B/'Build.Result.json').read_text(encoding='utf-8-sig'))
if len(A)!=10 or not all(x['pass'] for x in A):raise SystemExit('FAIL Assist negative tests')
if not all(X[x]=='PASS' for x in ('Game','Login','Launcher')):raise SystemExit('FAIL build')
p=R/'docs/inventory/gate2-partA-step5-assist-20261222.json'
if p.exists():raise SystemExit('Already step5 checkpointed')
assist=Path('D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client/Assist.dll')
sha=hashlib.sha256(assist.read_bytes()).hexdigest().upper()
assert sha=='11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568'
r={'step':'PART A 5','sha256':sha,'VirusTotal':'1/72 Cynet armadillo/detect-debug-environment OWNER_REPORTED',
 'Defender':'0 threats OWNER_REPORTED','SandboxOnly':'WDAGUtilityAccount identity + SID RID 504 + profile directory',
 'HostRejected':True,'ModifiedAssistRejected':True,'CompiledNegativeTests':'10/10',
 'Build':'Game/Login/Launcher PASS','SandboxRan':False,'ClientStarted':False,'TrustBypass':False}
p.write_text(json.dumps(r,indent=2)+'\n',encoding='utf-8')
status=R/'docs/STATUS.md'
lines=status.read_text(encoding='utf-8-sig').splitlines()
if len(lines)!=60 or 'PART A IN PROGRESS' not in lines[2]:raise SystemExit('STATUS drift')
lines[2]='2. PART A IN PROGRESS — steps 1-5 staged cleanup + provenance; Assist SANDBOX-ONLY exact SHA via WDAGUtilityAccount SID504, host/tampered negatives 10/10 PASS. NEXT step 6 rebuild + real Verify; no Part C.'
status.write_text('\n'.join(lines)+'\n',encoding='utf-8')
def git(*args):
 x=subprocess.run(['git','-C',str(R),*args],capture_output=True,text=True)
 if x.returncode:raise RuntimeError('Git error '+' '.join(args)+': '+(x.stdout+x.stderr)[-300:])
 return x.stdout.strip()
git('add','--','docs/STATUS.md','docs/inventory/gate2-partA-step5-assist-20261222.json',
 'src/ClassicEvolution.NativeBaseline/Launcher/OriginalBaseline.cs','scripts/Gate2-PinAssertions.ps1',
 'scripts/Gate2-PartA-Step5.py','scripts/Gate2-PartA-Step5Commit.py')
git('diff','--cached','--check')
git('commit','-m','Part A step5 pin packed Assist only for Windows Sandbox guests')
git('push','origin','HEAD:main')
print('STEP5_CHECKPOINT='+git('rev-parse','--short','HEAD')+' BUILD=PASS NEGATIVES=10/10')
