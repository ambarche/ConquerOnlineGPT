from pathlib import Path
R=Path('D:/CQ GPT/ConquerOnlineGPT-CP03')
builder=R/'scripts/Build-ClassicEvolutionBaseline.py'
pin=R/'src/ClassicEvolution.NativeBaseline/Launcher/BlockedInstallationPins.cs'
b=builder.read_text(encoding='utf-8-sig')
p=pin.read_text(encoding='utf-8-sig')
old='public const string ManifestHash="0A78EC63D968DE55D2F870B6C9E38C666FAFE40DF41DE9CDD0F33C3A4F67D263", BootstrapHash='
new='public static readonly string ManifestHash=RuntimePins.ApprovedClientManifest; public const string BootstrapHash='
if p.count(old)!=1:raise SystemExit('Expected exact old approved manifest pin')
p=p.replace(old,new,1)
old="""for source in (v10_manifest,v10_locator):
    dest=out/source.name
    if dest.exists() and sha(dest)!=sha(source):
        raise RuntimeError('Owner manifest/locator drift in ONE build folder')
    if not dest.exists():shutil.copy2(source,dest)

"""
new="""# The owner authorized deletion of EXACTLY these five staged files.
# Derive from the existing SHA-qualified V10 manifest, never from an untrusted
# file walk. Deny any additional removal or file-list disagreement at Verify.
approved_absent={
    'msvcp60.dll','microsoft.vc90.mfc\\\\mfcm90.dll',
    'ndist.dll','ndsound.dll','net.dll'
}
original_lines=v10_manifest.read_bytes().splitlines(keepends=True)
kept=[]
removed=set()
for line in original_lines:
    fields=line.rstrip(b'\\r\\n').split(b'|',1)
    if len(fields)!=2 or len(fields[0])!=64:
        raise RuntimeError('V10 manifest record malformed')
    rel=fields[1].decode('utf-8-sig').lower()
    if rel in approved_absent:
        if rel in removed:raise RuntimeError('Duplicate approved deleted path')
        removed.add(rel)
        if (staged_client/fields[1].decode('utf-8-sig')).exists():
            raise RuntimeError('Owner-staged removal not yet done: '+rel)
    else:
        kept.append(line)
if removed!=approved_absent:
    raise RuntimeError('Approved staged-delete manifest set changed: '+str(approved_absent-removed))
derived=b''.join(kept)
manifest_out=out/'original-client-manifest.txt'
derived_sha=hashlib.sha256(derived).hexdigest().upper()
if manifest_out.exists() and sha(manifest_out) not in (verified_manifest_sha,derived_sha):
    raise RuntimeError('Existing output client manifest has unreviewed bytes')
manifest_out.write_bytes(derived)
locator_out=out/'new-generation-local.txt'
if locator_out.exists() and sha(locator_out)!=sha(v10_locator):
    raise RuntimeError('Owner V10 locator drift in ONE build folder')
if not locator_out.exists():shutil.copy2(v10_locator,locator_out)

"""
if b.count(old)!=1:raise SystemExit('Builder V10 manifest contract changed')
b=b.replace(old,new,1)
old="""# Verify existing copied launcher Program has no stale literal pins and all keys are resolved."""
new="""file_hashes['ApprovedClientManifest']=sha(out/'original-client-manifest.txt')
# Verify existing copied launcher Program has no stale literal pins and all keys are resolved."""
if b.count(old)!=1:raise SystemExit('Builder SHA pin map location changed')
b=b.replace(old,new,1)
if 'import hashlib,json,re,shutil,subprocess,os,sys,datetime' not in b:raise SystemExit('Builder hashlib import contract changed')
builder.write_text(b,encoding='utf-8')
pin.write_text(p,encoding='utf-8')
print('APPROVED_DERIVED_MANIFEST=V10_MINUS_5_OWNER_DELETIONS')
print('ACTIVE_MANIFEST_PIN=BUILDER_GENERATED_DIGEST')
