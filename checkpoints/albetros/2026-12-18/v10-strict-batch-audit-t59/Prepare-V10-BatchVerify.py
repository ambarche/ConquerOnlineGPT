from pathlib import Path
import shutil,re,json
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
base=Path(r'D:\CQ GPT\ClientCandidates\5987-ArchiveReference\StaticEvidence-20261218')
stage=Path(r'D:\CQ GPT\ClientCandidates\5987-PEQualifiedStage-20261218')
old=cp/'Source-v8-OptionalLoopback-20261218'
oldbuild=cp/'Build-v8-OptionalLoopback-20261218'
new=cp/'Source-v10-BatchVerify-20261218'
newbuild=cp/'Build-v10-BatchVerify-20261218'
rows=json.loads((base/'V10-ApprovedPins.json').read_text(encoding='utf-8'))
if new.exists() or newbuild.exists():raise RuntimeError('Existing v10 output: no overwrite')
if rows:raise RuntimeError('New approved pins detected; audit them individually before creating generated strict no-pin baseline')
shutil.copytree(old,new)
newbuild.mkdir()
for src in oldbuild.iterdir():
 if not src.is_file(): continue
 if src.name.lower() in {'classicevolution.integratedlauncher.exe','launcher.lock','launcher-result.log','launch-native5987.log','new-generation-local.txt','original-client-manifest.txt'}:continue
 shutil.copy2(src,newbuild/src.name)
src=new/'OriginalBaseline.cs'
orig=src.read_text(encoding='utf-8-sig')
start=orig.index('    static void CheckOriginalTree(')
end=orig.index('    static string OriginalClientDirectory()',start)
method=r'''    // One-pass diagnostic aggregation. All security preconditions remain enforced.
    static void CheckOriginalTree(string root,Dictionary<string,string> manifest,HashSet<string> repairable)
    {
        Ordinary(root);
        var expected=new Dictionary<string,string>(manifest,StringComparer.OrdinalIgnoreCase);
        var failures=new List<string>();
        var pending=new Stack<string>();pending.Push(root);
        while(pending.Count>0){
            string dir=pending.Pop();Ordinary(dir);
            foreach(string item in Directory.GetFileSystemEntries(dir)){
                Ordinary(item);
                string relative=item.Substring(root.Length+1);
#if ORIGINAL_NEW_GENERATION_PORTABLE
                if(NewGenerationInstallation.IsLauncherPath(relative))continue;
#endif
                if(Directory.Exists(item)){pending.Push(item);continue;}
                string hash;
                if(!expected.TryGetValue(relative,out hash)){
                    failures.Add("Unexpected original client file: "+relative);
                    continue;
                }
                bool integrity=repairable.Contains(relative)||Matches(item,hash);
                if(!integrity) failures.Add("Original client integrity check failed: "+relative);
                // Never approve a modified PE because its Authenticode result happens to pass.
                if(integrity && (IsOriginalEntry(relative)
#if ORIGINAL_NEW_GENERATION
                    || IsNewGenerationDependency(relative)
#endif
                    )){
                    try {VerifyOriginalExecutableTrust(item,relative);}
                    catch(InvalidDataException ex){failures.Add(ex.Message);}
                }
                expected.Remove(relative);
            }
        }
        foreach(string relative in expected.Keys)
            if(!repairable.Contains(relative)) failures.Add("Original client file missing: "+relative);
        string version=Path.Combine(root,"version.dat");
#if ORIGINAL_NEW_GENERATION
        try {VerifyNewGenerationVersion(version);}
        catch(InvalidDataException ex){failures.Add(ex.Message);}
        try {VerifyNewGenerationEndpoint(root,manifest);}
        catch(InvalidDataException ex){failures.Add(ex.Message);}
#else
        try {
            if(File.ReadAllText(version).Trim()!=OriginalClientPin.Version)
                failures.Add("Original client version mismatch.");
        } catch(IOException ex) {failures.Add("Original client version unreadable: "+ex.Message);}
#endif
        string diagnostics=Path.Combine(Root,"verify-all-failures.txt");
        if(failures.Count>0){
            File.WriteAllLines(diagnostics,failures.ToArray());
            throw new InvalidDataException("Verify files found "+failures.Count+
                " independent failures. Complete report: "+diagnostics+Environment.NewLine+
                String.Join(Environment.NewLine,failures.ToArray()));
        }
        if(File.Exists(diagnostics)) File.Delete(diagnostics);
    }

'''
if 'return result==0;' not in orig:raise RuntimeError('Trust policy drift')
if 'QualifiedUnsignedDependencyPins' in orig or 'Assist.dll' in orig[orig.index('static bool AcceptOriginalTrustResult'):orig.index('static void VerifyOriginalExecutableTrust')]:raise RuntimeError('V8 unexpectedly permits unsigned pins')
newcode=orig[:start]+method+orig[end:]
src.write_text(newcode,encoding='utf-8')
pins=new/'BlockedInstallationPins.cs'
original=pins.read_text(encoding='utf-8-sig')
manifest=stage/'original-client-manifest.txt'
hashlib=__import__('hashlib')
mh=hashlib.sha256(manifest.read_bytes()).hexdigest().upper()
pattern=r'ManifestHash="[0-9A-F]{64}"'
assert len(re.findall(pattern,original))==2,'Pin source must have 2 copies of manifest constant'
updated=re.sub(pattern,'ManifestHash="'+mh+'"',original,count=1)
pins.write_text(updated,encoding='utf-8')
shutil.copyfile(manifest,newbuild/'original-client-manifest.txt')
(newbuild/'new-generation-local.txt').write_text(str(stage/'Client')+'\r\n',encoding='utf-8')
rsp=new/'Launcher.rsp'
text=rsp.read_text(encoding='utf-8-sig')
if str(old) not in text or str(oldbuild) not in text:raise RuntimeError('Build RSP old path mismatch')
rsp.write_text(text.replace(str(old),str(new)).replace(str(oldbuild),str(newbuild)),encoding='utf-8')
print('SOURCE_READY='+str(new))
print('MANIFEST_SHA256='+mh)
print('NEW_PINS=0 / ASSIST_PIN=V9_ONLY')
