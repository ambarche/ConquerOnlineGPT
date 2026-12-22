from pathlib import Path
import json,hashlib,sys
R=Path('D:/CQ GPT/ConquerOnlineGPT-CP03')
S=Path('D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client')
policy=(R/'src/ClassicEvolution.NativeBaseline/Launcher/OriginalBaseline.cs').read_text(encoding='utf-8-sig')
official=json.loads((R/'docs/inventory/gate2-partA-step4-provenance-20261222.json').read_text(encoding='utf-8'))
by={x['file']:x for x in official['files']}
names=['Assist.dll','Chat.dll','DataThread.dll','GameData.dll','msvcp60.dll',
       'ndist.dll','NdSafeDll.dll','NDSound.dll','Net.dll','RoleView.dll',
       'Microsoft.VC90.MFC\\mfcm90.dll']
removed={'msvcp60.dll','ndist.dll','NDSound.dll','Net.dll','Microsoft.VC90.MFC\\mfcm90.dll'}
unproven={'Chat.dll','GameData.dll','RoleView.dll'}
qualified={'DataThread.dll','NdSafeDll.dll'}
files=[]
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
for n in names:
 f=S/n
 if n in removed:
  if f.exists():raise SystemExit('FAIL previously authorized stage removal undone: '+n)
  state='EXCLUDED_STAGED'
 elif n in unproven:
  if not f.is_file():raise SystemExit('FAIL unproven file missing: '+n)
  if by[n]['identicalToOfficial6090']:raise SystemExit('FAIL source evidence changed: '+n)
  if 'relative,"'+n+'"' in policy:raise SystemExit('FAIL unapproved trust pin remained: '+n)
  state='BLOCKED_OFFICIAL_CHAIN_NOT_PROVEN'
 elif n in qualified:
  if not f.is_file():raise SystemExit('FAIL qualified file missing '+n)
  if n=='NdSafeDll.dll' and not by[n]['identicalToOfficial6090']:
   raise SystemExit('FAIL official NdSafeDll SHA mismatch')
  if 'relative,"'+n+'"' not in policy:raise SystemExit('FAIL qualified pin absent: '+n)
  state='PIN_QUALIFIED'
 elif n=='Assist.dll':
  if not f.is_file() or sha(f)!='11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568':
   raise SystemExit('FAIL Assist content changed')
  if 'ApprovedSandboxPackedAssist' not in policy:
   raise SystemExit('FAIL sandbox-only pin missing')
  state='HOST_DENIED_SANDBOX_ONLY'
 else:raise SystemExit('Unexpected file: '+n)
 files.append({'file':n,'state':state,'present':f.exists(),
               'sha256':sha(f) if f.exists() else None})
result={'unit':'PART A step6 expected host policy status','perFile':files,
   'removedStageCount':5,'unprovenOfficialChain':sorted(unproven),
   'hostAssistRejected':True,'actualVerifyFiles':'PENDING_REAL_LAUNCHER_CHECK',
   'sandboxHarnessExecuted':False,'clientExecuted':False}
(R/'docs/inventory/gate2-partA-file-status-20261222.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
print('STAGED_EXCLUSIONS=5; VERIFIED_PINS=2; UNPROVEN_OFFICIAL_CHAIN=3; ASSIST_HOST_DENY=1')
