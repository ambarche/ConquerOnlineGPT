from pathlib import Path
import subprocess, hashlib, json, sys
repo=Path('D:/CQ GPT/ConquerOnlineGPT-CP03')
archive=Path('D:/CQ GPT/conqer clients/-NewGeneration-.rar')
unrar=Path('C:/Program Files/WinRAR/UnRAR.exe')
stage=Path('D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client')
reference=Path('D:/CQ GPT/ClientCandidates/5987-ArchiveReference/selected-reference/app')
official6090=Path('D:/CQ GPT/conqer clients/6090')
names=['Conquer.exe','Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll']
out=[]
for name in names:
    proc=subprocess.run([str(unrar),'p','-inul','-p-',str(archive),'*'+name],capture_output=True)
    if proc.returncode or not proc.stdout.startswith(b'MZ'):
        raise SystemExit('FAIL RAR read '+name+' exit '+str(proc.returncode))
    digest=lambda b:hashlib.sha256(b).hexdigest().upper()
    a=digest(proc.stdout)
    b=digest((stage/name).read_bytes())
    sixty=official6090/name
    s=digest(sixty.read_bytes()) if sixty.is_file() else None
    selected=reference/name
    selectedsha=digest(selected.read_bytes()) if selected.is_file() else None
    out.append({'file':name,'rarMember':'-NewGeneration-\\'+name,'rarSHA256':a,'stageSHA256':b,
       'stageEqualsRAR':a==b,'selectedReferencePath':str(selected),'selectedReferenceSHA256':selectedsha,
       'stageEqualsSelectedReference':b==selectedsha,'official6090Path':str(sixty),
       'official6090SHA256':s,'stageEquals6090':b==s})
if not all(r['stageEqualsRAR'] for r in out[1:]):raise SystemExit('FAIL one of four official RAR DLL identities')
if not out[0]['stageEqualsSelectedReference']:raise SystemExit('FAIL staged Conquer differs selected ArchiveReference')
result={'archive':str(archive),'stage':str(stage),'selectedReference':str(reference),
    'contentExtractedForHashOnly':True,'noBinaryExecuted':True,'noBinaryReplaced':True,
    'files':out,'fourDLLsOfficialRARProven':True,
    'conquerRARVariantDiffersFromSelectedArchiveReference':not out[0]['stageEqualsRAR']}
p=repo/'docs/inventory/gate2-official-rar-sha-evidence-20261222.json'
p.write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
for r in out:
    print(r['file']+' SHA='+r['stageSHA256']+' RAR='+str(r['stageEqualsRAR'])+' SELECTED='+str(r['stageEqualsSelectedReference'])+' 6090='+str(r['stageEquals6090']))
print('OFFICIAL_5987_FOUR_DLLS=PASS; CONQUER_SELECTED_REFERENCE='+str(out[0]['stageEqualsSelectedReference']))
