from pathlib import Path
import hashlib,json,subprocess,re

R=Path('D:/CQ GPT/ConquerOnlineGPT-CP03')
S=Path('D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client')
manifest=json.loads((R/'docs/inventory/cp03-client-trust-batch-20261222.json').read_text(encoding='utf-8'))
out=R/'docs/inventory/gate2-partA-step2-revoked-20261222.json'
if out.exists():raise SystemExit('Step2 already recorded; no re-execution')
pinned=['Conquer.exe','Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll','DataThread.dll',
        'C3_CORE_DLL.dll','graphic.dll','GraphicData.dll','Role3D.dll','TqPackage.dll','TqPackageWdf.dll']
rows={x['file'].lower():x for x in manifest['files']}
identity=json.loads((R/'docs/inventory/gate2-verified-file-identity-20261222.json').read_text(encoding='utf-8-sig'))
stagedsha={x['role'][7:].lower():x['sha256'] for x in identity['files'] if x['role'].startswith('STAGED_') and x.get('sha256')}
stagedsha['conquer.exe']=next(x['sha256'] for x in identity['files'] if x['role']=='STAGED_5987')
all_inputs=[]
for n in pinned:
    path=S/n
    if not path.is_file():raise SystemExit('Pinned input missing '+n)
    f=rows.get(n.lower())
    if f is None or stagedsha.get(n.lower(),f.get('sha256'))!=hashlib.sha256(path.read_bytes()).hexdigest().upper():
        raise SystemExit('Pinned source hash drift '+n)
    all_inputs.append((n,path,f))
result=[]
for name in ['ndist.dll','NDSound.dll']:
    target=S/name
    if not target.is_file():raise SystemExit('Revoked file missing '+name)
    digest=hashlib.sha256(target.read_bytes()).hexdigest().upper()
    references=[]
    for src,path,f in all_inputs:
        direct=name.lower() in [m.lower() for m in f.get('importModules',[])]
        data=path.read_bytes()
        # The explicit case-insensitive DLL name must be present to infer a static LoadLibrary target.
        text=bool(re.search(re.escape(name).encode(),data,re.I) or
                  re.search(re.escape(name).encode('utf-16le'),data,re.I))
        loadlib=any(x.lower().startswith('loadlibrary') for x in
                    [i for values in f.get('imports',{}).values() for i in values])
        references.append({'file':src,'directImport':direct,'literalNameReference':text,
                           'LoadLibraryImport':loadlib,
                           'literalNameAndLoadLibraryImport':text and loadlib})
    if any(x['directImport'] or x['literalNameReference'] for x in references):
        raise SystemExit('Revoked DLL referenced by a pinned file: '+name)
    result.append({'file':name,'stagedPath':str(target),'sha256Before':digest,
                   'directImporters':[],'literalNameReferences':[],
                   'LoadLibrarySpecificReference':False,
                   'runtimeDynamicLoad':'UNVERIFIED (not executable test)',
                   'allPinnedFileReferences':references})
for x in result:
    f=S/x['file']
    if f.parent.resolve()!=S.resolve():raise SystemExit('Stage path violation '+str(f))
    f.unlink()
    if f.exists():raise SystemExit('Failed staged removal '+str(f))
doc={'unit':'PART A step2','removedStagedOnly':result,
     'originalFilesChanged':False,'clientExecuted':False}
out.write_text(json.dumps(doc,indent=2)+'\n',encoding='utf-8')
status=R/'docs/STATUS.md'
a=status.read_text(encoding='utf-8-sig').splitlines()
if len(a)!=60 or 'PART A IN PROGRESS' not in a[2]:raise SystemExit('STATUS drift')
a[2]='2. PART A IN PROGRESS — steps 1-2 staged runtime and revoked ndist/NDSound removed; static pinned-binary direct/import literal searches negative; dynamic runtime UNVERIFIED. NEXT step 3 Net exclusion; no Part C.'
status.write_text('\n'.join(a)+'\n',encoding='utf-8')
def git(*args):
    p=subprocess.run(['git','-C',str(R),*args],capture_output=True,text=True)
    if p.returncode:raise RuntimeError('git '+' '.join(args)+': '+(p.stdout+p.stderr)[-300:])
    return p.stdout.strip()
git('add','--','docs/STATUS.md',out.relative_to(R).as_posix(),'scripts/Gate2-PartA-Step2.py')
git('diff','--cached','--check')
git('commit','-m','Part A step2 remove staged revoked DLLs after bounded import checks')
git('push','origin','HEAD:main')
print('STEP2_COMMIT='+git('rev-parse','--short','HEAD'))
for x in result:
 print(x['file']+': pinned direct imports=NONE; pinned LoadLibrary literal refs=NONE; dynamic use=UNVERIFIED')
