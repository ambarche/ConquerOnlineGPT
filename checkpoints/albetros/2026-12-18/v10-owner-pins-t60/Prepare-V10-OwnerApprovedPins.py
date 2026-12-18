from pathlib import Path
import json,re,hashlib
root=Path(r'D:\CQ GPT\ClientCandidates\5987-ArchiveReference\StaticEvidence-20261218')
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
stage=Path(r'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218')
source=cp/'Source-v10-BatchVerify-20261218'
build=cp/'Build-v10-BatchVerify-20261218'
report=json.loads((root/'V10-Unsigned-Audit.json').read_text(encoding='utf-8-sig'))
byname={e['relative'].lower():e for e in report}
allowed=[
 'C3_CORE_DLL.dll','DataThread.dll','graphic.dll','GraphicData.dll',
 'msvcp60.dll','Role3D.dll','TqPackage.dll','TqPackageWdf.dll',
 'Microsoft.VC90.MFC\\mfcm90.dll']
expected_provenance='6090'
approved=[]
blocked=[]
for name in allowed:
 e=byname.get(name.lower())
 if not e:raise RuntimeError('Owner candidate absent: '+name)
 qualified=expected_provenance in e['qualified_refs']
 if not qualified:
  blocked.append((name,'no 6090 exact hash with intact-digest 0x800B0101 Conquer.exe'))
  continue
 if e['hook'] or e['injection'] or e['process']:
  blocked.append((name,'hook/injection/process imports: '+str(e['hook'] or e['injection'] or e['process'])))
  continue
 approved.append(e)
assert len(approved)==6 and len(blocked)==3, (len(approved),blocked)
assert {p['relative'].lower() for p in approved}=={x.lower() for x in [
 'C3_CORE_DLL.dll','graphic.dll','GraphicData.dll','Role3D.dll','TqPackage.dll','TqPackageWdf.dll']}
rows=[
 'using System;',
 'using System.Collections.Generic;',
 'internal static class QualifiedUnsignedDependencyPins {',
 '    private static readonly Dictionary<string,string> Pins = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {']
for item in approved:
    rows.append('        { @"'+item['relative']+'", "'+item['sha256']+'" },')
rows += [
 '    };',
 '    internal static bool TryGetHash(string relative,out string hash){return Pins.TryGetValue(relative,out hash);}',
 '}']
pinfile=source/'QualifiedUnsignedDependencyPins.cs'
if pinfile.exists():raise RuntimeError('Pins already written: reconcile; no overwrite')
pinfile.write_text('\n'.join(rows)+'\n',encoding='utf-8')
p=source/'OriginalBaseline.cs'
body=p.read_text(encoding='utf-8-sig')
needle='        return result==0;'
assert body.count(needle)==1,'Unexpected trust policy code'
replacement='''        string approvedHash;
        if(QualifiedUnsignedDependencyPins.TryGetHash(relative,out approvedHash))
            return result==unchecked((int)0x800B0100) && Matches(path,approvedHash);
''' + needle
body=body.replace(needle,replacement)
old='''                if(integrity && (IsOriginalEntry(relative)
#if ORIGINAL_NEW_GENERATION
                    || IsNewGenerationDependency(relative)
#endif
                    )){
                    try {VerifyOriginalExecutableTrust(item,relative);}
                    catch(InvalidDataException ex){failures.Add(ex.Message);}
                }'''
new='''                if(integrity){
                    try {
                        if(IsOriginalEntry(relative)
#if ORIGINAL_NEW_GENERATION
                           || IsNewGenerationDependency(relative)
#endif
                           ) VerifyOriginalExecutableTrust(item,relative);
                    } catch(InvalidDataException ex){failures.Add(ex.Message);}
                }'''
assert body.count(old)==1,'Aggregation source shape changed'
body=body.replace(old,new)
assert 'typeof(Launcher).Assembly.Location' in body, 'Assembly-owned aggregate log must be resolved'
p.write_text(body,encoding='utf-8')
rsp=source/'Launcher.rsp'
rs=rsp.read_text(encoding='utf-8-sig')
assert str(pinfile) not in rs
rsp.write_text(rs.rstrip('\n')+'\n"'+str(pinfile)+'"\n',encoding='utf-8')
# manifest is unchanged. Assert stage source and compiled pin agree.
manifest=stage/'original-client-manifest.txt'
mh=hashlib.sha256(manifest.read_bytes()).hexdigest().upper()
constants=(source/'BlockedInstallationPins.cs').read_text(encoding='utf-8-sig')
assert 'ManifestHash="'+mh+'"' in constants
assert all((stage/'Client'/e['relative']).is_file() for e in approved)
(root/'V10-OwnerApprovedPins.json').write_text(json.dumps({
 'pins':approved,
 'blocked_owner_candidates':[{'name':x,'reason':reason} for x,reason in blocked],
 'assist_v9_only':True,'expected_verify_pass':False},indent=2),encoding='utf-8')
print('OWNER_APPROVED_CANDIDATES='+str(len(allowed)))
print('QUALIFIED_PINS='+str(len(approved)))
print('BLOCKED_APPROVED='+str(len(blocked)))
print('PIN_NAMES='+','.join(e['relative'] for e in approved))
print('MANIFEST_SHA256='+mh)
print('BATCH_VERIFY_SOURCE_READY=YES')
