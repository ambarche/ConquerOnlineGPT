from pathlib import Path
import json,hashlib,csv
base=Path(r'D:\CQ GPT\ClientCandidates\5987-ArchiveReference\StaticEvidence-20261218')
stage=Path(r'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218\Client')
old=Path(r'D:\CQ GPT\ClientCandidates\5987-FullPlayStage-20261217\unsigned-pe-audit.json')
rows=json.loads((base/'V10-StagedPE.json').read_text(encoding='utf-8-sig'))
risk={r['Relative'].lower():r for r in json.loads(old.read_text(encoding='utf-8-sig'))}
sources={
 '5087':(Path(r'D:\CQ GPT\conqer clients\5087 client'),'0x00000000'),
 '5517':(Path(r'D:\CQ GPT\conqer clients\5517'),'0x800B010C'),
 '5615':(Path(r'D:\CQ GPT\conqer clients\5615'),'0x800B010C'),
 '6090':(Path(r'D:\CQ GPT\conqer clients\6090'),'0x800B0101'),
}
shortstatus={'0x00000000':'VALID0','0x800B010C':'REVOKED','0x800B0101':'EXPIRED'}
patch_dir=base
patches={v:(patch_dir/(v+'.exe.UnRAR-list.txt')).read_text(encoding='utf-8-sig',errors='replace').splitlines() for v in ('5983','5985','5986','5987')}
expected_assist='11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568'
def digest(path):
    h=hashlib.sha256()
    with path.open('rb') as f:
        for chunk in iter(lambda:f.read(1024*1024),b''):h.update(chunk)
    return h.hexdigest().upper()
result=[]
not_signed=sorted([x for x in rows if x['Status']=='NotSigned'],key=lambda x:x['Relative'].lower())
for row in not_signed:
    rel=row['Relative']; entry=risk.get(rel.lower())
    if entry is None: raise RuntimeError('Missing old PE import audit for '+rel)
    if entry['SHA256'].upper()!=row['SHA256']:raise RuntimeError('Stage file SHA drift '+rel)
    matches=[]
    for name,(folder,trust) in sources.items():
        matches_found=[]
        for candidate in (folder/rel,folder/Path(rel).name):
            if candidate.is_file() and candidate not in matches_found:
                if candidate.stat().st_size==row['Size'] and digest(candidate)==row['SHA256']:
                    matches_found.append(candidate)
        if matches_found: matches.append((name,trust))
    chain_mentions=[]
    for v,lines in patches.items():
        for x in lines:
            if x.strip().replace('/','\\').lower().endswith('\\'+Path(rel).name.lower()):
                chain_mentions.append(v);break
    # The patch list has no names for this set; a match on name alone would NOT establish identical SHA256.
    if chain_mentions:
        raise RuntimeError('Patch member needs independent extracted byte-hash verification: '+rel+' '+str(chain_mentions))
    no_hook=not entry['HookImports'] and not entry['InjectionImports'] and not entry['ProcessImports']
    strict_refs=[x for x,t in matches if t=='0x800B0101']
    eligible=bool(chain_mentions or len(strict_refs)>=2) and no_hook
    if rel.lower()=='assist.dll':
        if row['SHA256']!=expected_assist:raise RuntimeError('Assist pin changed')
        eligibility='V9 ONLY'
        why='VT not reported; V10 exception disallowed'
    elif not no_hook:
        eligibility='BLOCKED'
        why='hook/injection/process imports'
    elif not (chain_mentions or len(strict_refs)>=2):
        eligibility='BLOCKED'
        why='only '+str(len(strict_refs))+' qualifying 0x800B0101 client; patch chain absent'
    else:
        eligibility='PIN'
        why='verified chain / >=2 intact clients; no risky imports'
    result.append(dict(relative=rel,sha256=row['SHA256'],status=row['Status'],decision=eligibility,why=why,
        source_matches=[{'folder':x,'winverifytrust':t} for x,t in matches],
        qualified_refs=strict_refs,chain=chain_mentions,hook=entry['HookImports'],injection=entry['InjectionImports'],
        process=entry['ProcessImports'],network=entry['NetworkImports']))
approved=[x for x in result if x['decision']=='PIN']
(base/'V10-Unsigned-Audit.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
(base/'V10-ApprovedPins.json').write_text(json.dumps(approved,indent=2),encoding='utf-8')
lines=['# V10 staged Native5987 NotSigned PE provenance — strict policy','',
 'Stage: PE status captured by Windows Authenticode; SHA256 recomputed; existing source PE import audit matched byte-for-byte.',
 'Trust status of comparator Conquer.exe: 5087=0x00000000 (VALID, but not requested 0x800B0101); 5517/5615=0x800B010C (revoked); 6090=0x800B0101 (expired, digest intact).',
 'Local patch 5983/5985/5986/5987 archives contain no member name from this NotSigned set; -NewGeneration-.rar has entries, but its official publisher provenance is [UNVERIFIED], therefore not counted as official patch chain.',
 'Requirement: >=2 independent folders returning EXACT 0x800B0101, or hash verified within the official patch chain, AND no hook/injection/process imports. V9 Assist exception explicitly not carried to V10.','','| NotSigned PE | SHA256 (12) | Pin status | Why | Same-SHA256 client folders (Conquer trust) |','|---|---|---|---|---|']
for x in result:
    proofs=', '.join(n+'('+shortstatus.get(t,t)+')' for n,t in [(r['folder'],r['winverifytrust']) for r in x['source_matches']]) or 'none'
    lines.append('| '+ ' | '.join([x['relative'],x['sha256'][:12],x['decision'],x['why'],proofs])+' |')
lines.extend(['','Result: '+str(len(result))+' NotSigned staged PE; '+str(len(approved))+' newly eligible pins; '+str(len([x for x in result if x['decision']=="BLOCKED"]))+' blocked plus Assist V9-only.',
 'Other signed but nonzero WinVerifyTrust files require separate trust handling; never treat an expired/revoked signature as a NotSigned hash-pinned exception.',
 'No client DLL, manifest or original source files modified by the audit.'])
(base/'V10-Unsigned-Report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
print('NOTSIGNED='+str(len(result)),'PINS='+str(len(approved)),'BLOCKED='+str(len(result)-len(approved)))
print('QUALIFYING_EXPIRED_SOURCE=6090_ONLY')
print('REPORT='+str(base/'V10-Unsigned-Report.md'))
