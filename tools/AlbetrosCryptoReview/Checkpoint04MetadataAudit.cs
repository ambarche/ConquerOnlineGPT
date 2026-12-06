using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

internal static class MetadataAudit {
    private sealed class Identity {
        public string name {get;set;} public string version {get;set;} public string token {get;set;} public string culture {get;set;}
    }
    private sealed class Image {
        public string path {get;set;} public string sha256 {get;set;} public Identity identity {get;set;}
        public string machine {get;set;} public string corFlags {get;set;}
        public List<Identity> references {get;set;} = new List<Identity>();
        public List<string> modules {get;set;} = new List<string>();
        public List<string> peImports {get;set;} = new List<string>();
        public List<string> delayImports {get;set;} = new List<string>();
        public List<string> cryptoMemberRefs {get;set;} = new List<string>();
        public List<string> cryptoTypes {get;set;} = new List<string>();
        public List<string> dynamicLoadRefs {get;set;} = new List<string>();
    }
    private static string Hex(byte[] b) {return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
    private static string Token(byte[] k,bool full) {if(k.Length==0)return ""; if(full)using(var sha=SHA1.Create()){k=sha.ComputeHash(k).Reverse().Take(8).ToArray();} return Hex(k);}
    private static string Hash(string p){using(var s=File.OpenRead(p))using(var sha=SHA256.Create())return Hex(sha.ComputeHash(s));}
    private static Identity Id(MetadataReader m,AssemblyDefinition d){return new Identity{name=m.GetString(d.Name),version=d.Version.ToString(),token=Token(m.GetBlobBytes(d.PublicKey),true),culture=m.GetString(d.Culture)};}
    private static Identity Id(MetadataReader m,AssemblyReference d){return new Identity{name=m.GetString(d.Name),version=d.Version.ToString(),token=Token(m.GetBlobBytes(d.PublicKeyOrToken),(d.Flags&AssemblyFlags.PublicKey)!=0),culture=m.GetString(d.Culture)};}
    private static string NameAt(PEReader pe,int rva){var a=pe.GetSectionData(rva).GetContent();int n=0;while(n<a.Length && n<4096 && a[n]!=0)n++;if(n==0||n>=4096||n==a.Length)throw new InvalidDataException("Invalid native import name");return Encoding.ASCII.GetString(a.Take(n).ToArray());}
    private static List<string> Imports(PEReader pe,DirectoryEntry dir,bool delay){
        var names=new List<string>(); if(dir.RelativeVirtualAddress==0||dir.Size==0)return names;
        var a=pe.GetSectionData(dir.RelativeVirtualAddress).GetContent().ToArray();int size=delay?32:20;
        for(int i=0;i+size<=a.Length && i<dir.Size;i+=size){
            if(Enumerable.Range(0,size).All(j=>a[i+j]==0))break;
            int rva=BitConverter.ToInt32(a,i+(delay?4:12));if(rva==0)throw new InvalidDataException("Missing import name");
            if(delay && (BitConverter.ToUInt32(a,i)&1)==0)rva=checked((int)((ulong)(uint)rva-pe.PEHeaders.PEHeader.ImageBase));
            names.Add(NameAt(pe,rva));
        }return names;
    }
    private static Image Read(string p){
        using(var f=File.OpenRead(p))using(var pe=new PEReader(f)){
            if(!pe.HasMetadata)throw new InvalidDataException("No CLR metadata: "+p);
            var m=pe.GetMetadataReader(); if(!m.IsAssembly)throw new InvalidDataException("Not assembly");
            var x=new Image{path=p,sha256=Hash(p),identity=Id(m,m.GetAssemblyDefinition()),machine=pe.PEHeaders.CoffHeader.Machine.ToString(),corFlags=pe.PEHeaders.CorHeader.Flags.ToString()};
            foreach(var h in m.AssemblyReferences)x.references.Add(Id(m,m.GetAssemblyReference(h)));
            for(int i=1;i<=m.GetTableRowCount(TableIndex.ModuleRef);i++)x.modules.Add(m.GetString(m.GetModuleReference(MetadataTokens.ModuleReferenceHandle(i)).Name));
            x.peImports=Imports(pe,pe.PEHeaders.PEHeader.ImportTableDirectory,false);
            x.delayImports=Imports(pe,pe.PEHeaders.PEHeader.DelayImportTableDirectory,true);
            foreach(var h in m.MemberReferences){var v=m.GetMemberReference(h);if(v.Parent.Kind!=HandleKind.TypeReference)continue;var t=m.GetTypeReference((TypeReferenceHandle)v.Parent);var n=m.GetString(t.Namespace)+"."+m.GetString(t.Name);var member=m.GetString(v.Name);
                if(t.ResolutionScope.Kind==HandleKind.AssemblyReference && m.GetString(m.GetAssemblyReference((AssemblyReferenceHandle)t.ResolutionScope).Name)=="Albetros.Encryption")x.cryptoMemberRefs.Add(n+"::"+member);
                if((n=="System.Reflection.Assembly" && member.StartsWith("Load")) || member=="LoadLibrary" || member=="GetProcAddress" || (n=="System.Activator"&&member=="CreateInstance"))x.dynamicLoadRefs.Add(n+"::"+member);
            }
            foreach(var h in m.TypeDefinitions){var t=m.GetTypeDefinition(h);var n=m.GetString(t.Namespace)+"."+m.GetString(t.Name);if(n.Contains("Cast5Engine")||n.Contains("Cast5Profile")||n.EndsWith(".LegacyRandom")||n.EndsWith(".GameCryptography")||n.EndsWith(".ConquerPasswordCryptographer")||n.EndsWith(".RC5"))x.cryptoTypes.Add(n);}
            x.cryptoMemberRefs=x.cryptoMemberRefs.Distinct().OrderBy(z=>z).ToList();x.dynamicLoadRefs=x.dynamicLoadRefs.Distinct().ToList();
            return x;
        }
    }
    private static readonly Dictionary<string,Image> cache=new Dictionary<string,Image>(StringComparer.OrdinalIgnoreCase);
    private static Image Cached(string p){if(!cache.ContainsKey(p))cache[p]=Read(p);return cache[p];}
    private static string Norm(string s){return s??"";}
    private static bool SameId(Identity a,Identity b){return String.Equals(a.name,b.name,StringComparison.OrdinalIgnoreCase)&&a.token==b.token&&Norm(a.culture)==Norm(b.culture);}
    private static bool InRange(string v,string range){var r=range.Split('-');var a=new Version(v);return r.Length==2?a>=new Version(r[0])&&a<=new Version(r[1]):a==new Version(r[0]);}
    public static int Main(string[] args){
        string candidate=args[0], source=args[1], framework=args[2], output=args[3];var graphs=new List<object>();
        foreach(string role in new[]{"Game","Login"}){
            string installed=Path.Combine(source,"Albetros."+role,"bin","Debug");
            string config=Path.Combine(installed,"Albetros."+role+".exe.config");
            var redirects=XDocument.Load(config).Descendants().Where(e=>e.Name.LocalName=="dependentAssembly").Select(e=>new {id=e.Elements().FirstOrDefault(v=>v.Name.LocalName=="assemblyIdentity"),rule=e.Elements().FirstOrDefault(v=>v.Name.LocalName=="bindingRedirect")}).Where(v=>v.id!=null&&v.rule!=null).Select(v=>new {name=(string)v.id.Attribute("name"),token=(string)v.id.Attribute("publicKeyToken")??"",oldVersion=(string)v.rule.Attribute("oldVersion"),newVersion=(string)v.rule.Attribute("newVersion")}).ToList();
            var queue=new Queue<string>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var edges=new List<object>();
            queue.Enqueue(Path.Combine(candidate,"Albetros."+role+".exe"));
            while(queue.Count>0){
                var file=queue.Dequeue();if(!seen.Add(file))continue;var img=Cached(file);
                foreach(var ar in img.references){
                    string target=null,kind=null,expected=ar.version;
                    var redirect=redirects.FirstOrDefault(z=>String.Equals(z.name,ar.name,StringComparison.OrdinalIgnoreCase)&&z.token==ar.token&&InRange(ar.version,z.oldVersion));if(redirect!=null)expected=redirect.newVersion;
                    foreach(var pair in new[]{new{dir=candidate,kind="candidate"},new{dir=installed,kind="installed_metadata"},new{dir=framework,kind="framework_reference"},new{dir=Path.Combine(framework,"Facades"),kind="framework_reference"}}){
                        foreach(var ext in new[]{".dll",".exe"}){var p=Path.Combine(pair.dir,ar.name+ext);if(File.Exists(p)){target=p;kind=pair.kind;break;}}
                        if(target!=null)break;
                    }
                    string state="MISSING";Identity actual=null;
                    if(target!=null){var dst=Cached(target);actual=dst.identity;if(!SameId(ar,actual))state="IDENTITY_MISMATCH";else if(expected!=actual.version)state=kind=="framework_reference"?"FRAMEWORK_VERSION_POLICY_UNVERIFIED":"VERSION_MISMATCH";else state=redirect!=null&&expected!=ar.version?"STATIC_REDIRECT_MATCH":"EXACT_IDENTITY_MATCH";if(kind!="framework_reference")queue.Enqueue(target);}
                    edges.Add(new{from=img.identity.name,requested=ar,expectedVersion=expected,target,kind,actual,state});
                }
            }
            graphs.Add(new{role,configSha256=Hash(config),redirects,images=seen.Select(p=>Cached(p)).ToArray(),edges});
        }
        var own=Directory.GetFiles(candidate).Where(p=>p.EndsWith(".dll")||p.EndsWith(".exe")).Select(Cached).ToArray();
        File.WriteAllText(output,JsonSerializer.Serialize(new{candidateImages=own,graphs},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("METADATA_AUDIT_PASS images="+cache.Count);
        return 0;
    }
}
