import json,csv,os
base=r'D:\CQ GPT\ClientCandidates\5987-FullPlayStage-20261217'
records=json.load(open(os.path.join(base,'unsigned-pe-audit.json'),encoding='utf-8'))
pins=['C3_CORE_DLL.dll','DataThread.dll','graphic.dll','GraphicData.dll','msvcp60.dll','Role3D.dll','TqPackage.dll','TqPackageWdf.dll','Microsoft.VC90.MFC\\mfcm90.dll']
remove=['-NewGeneration-.exe','CSV1Hook.dll','CSV3Hook.dll','Flash.ocx','AutoPatch.exe','AutoPatchRestart.exe','TimeDelay.exe','Help\\credit.exe','ini\\DatCryptor.exe','GameInput.dll','GameRole.dll','ndCompress.dll','Microsoft.VC90.CRT\\msvcm90.dll','Microsoft.VC90.MFC\\mfcm90u.dll','mfc42.dll','tqwea.dll']
by_name={r['Relative'].lower():r for r in records}
for relative in pins:
 x=by_name[relative.lower()]
 assert x['EligibleUnsignedPin'] and x['SourceCount']>=2 and not x['HookImports'] and not x['InjectionImports'] and x['PEImportParse']=='ok',relative
assert len(pins)==9
safe=lambda x:str(x or '-').replace('|','/')
lines=['# Native5987 NotSigned static PE audit — 2026-12-18','',
 'Scope: 26 unsigned PE files from isolated 51,542-file Native5987 stage; no binaries executed. Static import parser only: dynamic APIs/call sites remain [UNVERIFIED].',
 'Policy: hash pin only when exact hash is present in >=2 independent release-client roots, no PE import classified as hook or injection, and static Conquer.exe dependency/reference established. The absence of strings alone does not prove runtime nonuse.',
 'Conquer.exe directly imports Assist.dll; 5987 Assist.dll exports 16 names vs 2 in 5517/5615. Cross-version binary compatibility is [UNVERIFIED]; no substitution authorized.',
 '',
 '| Relative | SHA256 | Company / FileVersion | Conquer: import / strings | hook / injection imports | process APIs | network APIs | identical independent roots | Decision |',
 '|---|---|---|---|---|---|---|---|---|']
for x in records:
 rel=x['Relative'];refs=('I' if x['ConquerImport'] else '-')+('/S' if x['ConquerString'] else '/-')
 net=';'.join(z for z in (x['NetworkImports'] or '').split(';') if z and z.split('!')[0].lower() in ('ws2_32.dll','wsock32.dll','wininet.dll','winhttp.dll','urlmon.dll','iphlpapi.dll','dnsapi.dll'))
 if rel.lower() in [r.lower() for r in pins]:dec='PIN-CANDIDATE'
 elif rel.lower() in [r.lower() for r in remove]:dec='EXCLUDE'
 else:dec='RETAIN; BLOCKED'
 lines.append('| '+ ' | '.join(safe(z) for z in [rel,x['SHA256'],safe(x['Company'])+' / '+safe(x['Version']),refs,'H:'+safe(x['HookImports'])+' I:'+safe(x['InjectionImports']),safe(x['ProcessImports']),safe(net),x['Sources'] or '-',dec])+' |')
lines += ['','Results: '+str(len(records))+' NotSigned files; '+str(len(pins))+' proposed specific hashed dependency exceptions, but no active launcher promotion until full Verify passes.','The 5987 Assist.dll has one independent matching source (6090), and is required by the Conquer.exe PE import table; it must remain rejected by trust gate.','CSV1Hook/CSV3Hook import WriteProcessMemory; banned. -NewGeneration-.exe was already absent from previous stage; never copied into new stage.','Direct native endpoint mapping, signed UnknownError dependencies, and complete startup compatibility remain [UNVERIFIED].']
p=os.path.join(base,'unsigned-pe-qualification.md')
open(p,'w',encoding='utf-8').write('\n'.join(lines)+'\n')
lines=['using System;','using System.Collections.Generic;','internal static class QualifiedUnsignedDependencyPins {','    static readonly Dictionary<string,string> Approved = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {']
for rel in pins:
 h=by_name[rel.lower()]['SHA256'].upper()
 lines.append('        { @"'+rel+'", "'+h+'" },')
lines+=['    };','    internal static bool TryGetHash(string relative,out string hash) { return Approved.TryGetValue(relative,out hash); }','}']
out=os.path.join(base,'QualifiedUnsignedDependencyPins.cs')
open(out,'w',encoding='utf-8').write('\n'.join(lines)+'\n')
print('REPORT',p,'ROWS',len(records))
print('PINS',len(pins),'EXCLUSIONS',len(remove))
print('PINNED_FILES',','.join(pins))
