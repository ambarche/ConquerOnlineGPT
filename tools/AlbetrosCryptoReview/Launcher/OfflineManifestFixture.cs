using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Web.Script.Serialization;
internal static class OfflineManifestFixture
{
    static int count;
    static void Check(bool ok){if(!ok)throw new Exception("assert "+(count+1));count++;}
    static void Reject(Action action){try{action();}catch(InvalidDataException){count++;return;}catch(FileNotFoundException){count++;return;}throw new Exception("expected rejection");}
    static void Main()
    {
        string root=Path.Combine(Path.GetTempPath(),"CCE-offline-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{
            string artifacts=Path.Combine(root,"artifacts");Directory.CreateDirectory(artifacts);
            string file=Path.Combine(root,"candidate.json");
            string[] names={"Albetros.Game.exe","Albetros.Login.exe","Albetros.Core.dll"};
            var entries=names.Select(n=>{byte[] data=Encoding.UTF8.GetBytes(n);File.WriteAllBytes(Path.Combine(artifacts,n),data);return new OfflineCandidateManifest.Entry{name=n,sha256=OfflineCandidateManifest.Hash(data)};}).ToArray();
            var manifest=new OfflineCandidateManifest.Manifest{state="COMPILE_ONLY_ARTIFACT_SET_NOT_ACTIVATED",runtimeAllowed=false,native5987LiveEnabled=false,artifacts=entries};
            Func<string> write=()=>{byte[] data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(manifest));File.WriteAllBytes(file,data);return OfflineCandidateManifest.Hash(data);};
            string pin=write();Check(OfflineCandidateManifest.Verify(file,artifacts,pin,3)==3);
            Reject(()=>OfflineCandidateManifest.Verify(file,artifacts,new string('0',64),3));
            File.WriteAllText(Path.Combine(artifacts,names[0]),"changed");Reject(()=>OfflineCandidateManifest.Verify(file,artifacts,pin,3));File.WriteAllText(Path.Combine(artifacts,names[0]),names[0],new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(artifacts,"extra.dll"),"x");Reject(()=>OfflineCandidateManifest.Verify(file,artifacts,pin,3));File.Delete(Path.Combine(artifacts,"extra.dll"));
            manifest.runtimeAllowed=true;pin=write();Reject(()=>OfflineCandidateManifest.Verify(file,artifacts,pin,3));manifest.runtimeAllowed=false;
            manifest.native5987LiveEnabled=null;pin=write();Reject(()=>OfflineCandidateManifest.Verify(file,artifacts,pin,3));manifest.native5987LiveEnabled=false;
            entries[0].name="..\\Albetros.Game.exe";pin=write();Reject(()=>OfflineCandidateManifest.Verify(file,artifacts,pin,3));entries[0].name=names[0];
            entries[1].name=names[0];entries[1].sha256=entries[0].sha256;pin=write();Reject(()=>OfflineCandidateManifest.Verify(file,artifacts,pin,3));
            entries[1].name=names[1];entries[1].sha256=OfflineCandidateManifest.Hash(Encoding.UTF8.GetBytes(names[1]));pin=write();File.Delete(Path.Combine(artifacts,names[1]));Reject(()=>OfflineCandidateManifest.Verify(file,artifacts,pin,3));
            Console.WriteLine("PASS_COUNT="+count);
        }finally{Directory.Delete(root,true);}
    }
}