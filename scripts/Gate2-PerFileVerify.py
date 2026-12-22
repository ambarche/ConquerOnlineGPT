from pathlib import Path
import json,hashlib,re,sys
repo=Path('D:/CQ GPT/ConquerOnlineGPT-CP03')
stage=Path('D:/CQ GPT/ClientCandidates/5987-PEQualifiedStage-20261218/Client')
src=repo/'src/ClassicEvolution.NativeBaseline/Launcher'
v=json.loads((repo/'docs/inventory/gate2-verified-file-identity-20261222.json').read_text(encoding='utf-8-sig'))
rar=json.loads((repo/'docs/inventory/gate2-official-rar-sha-evidence-20261222.json').read_text(encoding='utf-8'))
ex=json.loads((repo/'docs/inventory/gate2-strict-expired-pins-20261222.json').read_text(encoding='utf-8'))
un=json.loads((repo/'docs/inventory/gate2-strict-unsigned-pins-20261222.json').read_text(encoding='utf-8'))
pins=(src/'BlockedInstallationPins.cs').read_text(encoding='utf-8-sig')
policy=(src/'OriginalBaseline.cs').read_text(encoding='utf-8-sig')
by={f['role']:f for f in v['files']}
rby={f['file']:f for f in rar['files']}
names=['Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll','DataThread.dll',
       'msvcp60.dll','Microsoft.VC90.MFC\\mfcm90.dll','ndist.dll','NDSound.dll',
       'Net.dll','Assist.dll']
checks=[]
for name in names:
    role='STAGED_'+name
    row=by.get(role,{})
    f=stage/name
    actual=hashlib.sha256(f.read_bytes()).hexdigest().upper() if f.is_file() else None
    stored=row.get('sha256')
    wvt=row.get('winVerifyTrust','NOT_TESTED')
    match=actual is not None and actual==stored
    evidence=[]
    if name in ('Chat.dll','GameData.dll','NdSafeDll.dll','RoleView.dll'):
        ok=(match and wvt=='0x800B0101' and rby[name]['stageEqualsRAR'] and
             ex['approvedSHA256'][name]==actual and
             'ApprovedLegacyExpiredCertificateFile' in policy)
        evidence=['expired intact certificate qualified by exact original 5987 RAR bytes' if ok else 'expired-chain pin proof failed']
    elif name=='DataThread.dll':
        imports=json.loads((repo/'docs/inventory/cp03-client-trust-batch-20261222.json').read_text(encoding='utf-8'))['files']
        dt=next(x for x in imports if x['file']=='DataThread.dll')
        forbidden=['OpenProcess','CreateToolhelp32Snapshot','WriteProcessMemory','CreateRemoteThread','SetWindowsHookExA','SetWindowsHookExW']
        clean=not any(i in dt.get('sensitiveImports',[]) for i in forbidden)
        ok=(match and wvt=='0x800B0100' and un['Pinned'].get(name)==actual and clean)
        evidence=['official6090 SHA, direct imports clean; dynamic imports UNVERIFIED']
    elif name=='msvcp60.dll':
        ok=False;evidence=['folder copy unsigned; signed Microsoft SysWOW64 alternative exists, loader resolution UNVERIFIED']
    elif name=='Microsoft.VC90.MFC\\mfcm90.dll':
        ok=False;evidence=['SxS manifest requires mfcm90.dll; signed compatible replacement not qualified']
    elif name in ('ndist.dll','NDSound.dll'):
        ok=False;evidence=['revoked; removal requires static/dynamic dependency qualification']
    elif name=='Net.dll':
        ok=False;evidence=['identical official 6090; hook APIs present; owner decision pending, NOT pinned']
    elif name=='Assist.dll':
        ok=False;evidence=['V9-only until owner VirusTotal report']
    else:
        raise RuntimeError('unhandled name '+name)
    checks.append({'file':name,'sha256':actual,'winVerifyTrust':wvt,
       'pinStatus':'PASS' if ok else 'FAIL','reason':'; '.join(evidence)})
main=by.get('STAGED_5987')
bootstrap=re.search(r'BootstrapHash="([A-F0-9]{64})"',pins)
conquer_ok=(bool(main) and main['winVerifyTrust']=='0x800B0101'
            and bootstrap and bootstrap.group(1)==main['sha256']
            and rby['Conquer.exe']['stageEqualsSelectedReference']
            and ex['approvedSHA256']['Conquer.exe']==main['sha256'])
engine_names=['C3_CORE_DLL.dll','graphic.dll','GraphicData.dll','Role3D.dll','TqPackage.dll','TqPackageWdf.dll']
engines=all(by['STAGED_'+n]['winVerifyTrust']=='0x800B0100'
       and un['Pinned'][n]==by['STAGED_'+n]['sha256'] for n in engine_names)
result={'unit':'Gate2 one-batch per-file policy','ConquerPinnedExpiredCodePASS':bool(conquer_ok),
        'SixEnginePinsPASS':engines,'v10OriginalEleven':checks,
        'qualifiedCount':sum(c['pinStatus']=='PASS' for c in checks),
        'unqualifiedCount':sum(c['pinStatus']=='FAIL' for c in checks),
        'allVerifyFilesPASS':False,'clientExecuted':False}
outfile=repo/'docs/inventory/gate2-eleven-file-status-20261222.json'
outfile.write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
for c in checks:
    print(c['file']+': '+c['pinStatus']+' '+c['winVerifyTrust'])
print('CONQUER_PIN='+('PASS' if conquer_ok else 'FAIL')+' ENGINE_6='+('PASS' if engines else 'FAIL')+' ELEVEN='+str(result['qualifiedCount'])+'/11')
if not conquer_ok or not engines or result['qualifiedCount']<5:
    sys.exit(2)
