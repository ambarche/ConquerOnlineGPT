using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Collections.Generic;

internal static class V10Fixture {
    static int passed=0,failed=0;
    static Assembly assembly;
    static MethodInfo accept,verify,checkTree;
    static void Assert(string label,bool ok) {
        if(ok) passed++; else {failed++;Console.WriteLine("FAIL "+label);}
    }
    static string Sha(string path){
        using(var file=File.OpenRead(path))
        using(var sha=SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
    }
    static bool Accept(int status,string path,string relative) {
        return (bool)accept.Invoke(null,new object[]{status,path,relative});
    }
    static bool RejectViaWinTrust(string path,string relative) {
        try {verify.Invoke(null,new object[]{path,relative});return false;}
        catch(TargetInvocationException){return true;}
    }
    static int Main(string[] args){
        if(args.Length!=3) throw new ArgumentException("build, client, synthetic fixture dir required");
        string build=args[0], client=args[1], fixture=args[2];
        assembly=Assembly.LoadFrom(Path.Combine(build,"ClassicEvolution.IntegratedLauncher.exe"));
        Type launcher=assembly.GetType("Launcher",true);
        BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
        accept=launcher.GetMethod("AcceptOriginalTrustResult",flags);
        verify=launcher.GetMethod("VerifyOriginalExecutableTrust",flags);
        checkTree=launcher.GetMethod("CheckOriginalTree",flags);
        if(accept==null||verify==null||checkTree==null)throw new Exception("Security methods absent");
        const int NotSigned=unchecked((int)0x800B0100);
        string[] approved={"C3_CORE_DLL.dll","graphic.dll","GraphicData.dll","Role3D.dll","TqPackage.dll","TqPackageWdf.dll"};
        foreach(string name in approved)
            Assert("pin_"+name,Accept(NotSigned,Path.Combine(client,name),name));
        Directory.CreateDirectory(fixture);
        string modified=Path.Combine(fixture,"C3_CORE_DLL.dll");
        File.Copy(Path.Combine(client,"C3_CORE_DLL.dll"),modified,true);
        byte[] bytes=File.ReadAllBytes(modified);
        bytes[bytes.Length-19]^=0x01;
        File.WriteAllBytes(modified,bytes);
        Assert("modified_pinned_rejected",
            Sha(modified)!=Sha(Path.Combine(client,"C3_CORE_DLL.dll")) &&
            !Accept(NotSigned,modified,"C3_CORE_DLL.dll") &&
            RejectViaWinTrust(modified,"C3_CORE_DLL.dll"));
        bool other=true;
        foreach(string name in new[]{"DataThread.dll","msvcp60.dll","Microsoft.VC90.MFC\\mfcm90.dll","Net.dll","Assist.dll"})
            other &= !Accept(NotSigned,Path.Combine(client,name),name);
        Assert("other_unsigned_still_rejected",other);
        bool banned=true;
        foreach(string name in new[]{"CSV1Hook.dll","CSV3Hook.dll","-NewGeneration-.exe"})
            banned &= !Accept(0,Path.Combine(client,"Assist.dll"),name);
        Assert("banned_names_rejected_even_if_signed",banned);
        var manifest=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(string name in new[]{"Assist.dll","DataThread.dll","version.dat","Server.dat"}){
            string source=Path.Combine(client,name);
            string target=Path.Combine(fixture,name);
            File.Copy(source,target,true);
            manifest.Add(name,Sha(source));
        }
        manifest.Add("C3_CORE_DLL.dll",Sha(Path.Combine(client,"C3_CORE_DLL.dll")));
        string detail="";
        try {
            checkTree.Invoke(null,new object[]{fixture,manifest,new HashSet<string>(StringComparer.OrdinalIgnoreCase)});
        }catch(TargetInvocationException ex){detail=ex.InnerException!=null?ex.InnerException.ToString():ex.ToString();}
        string diagnostics=Path.Combine(build,"verify-all-failures.txt");
        string report=File.Exists(diagnostics)?File.ReadAllText(diagnostics):"";
        bool aggregated=detail.Contains("Verify files found") &&
           report.Contains("C3_CORE_DLL.dll") &&
           report.Contains("Assist.dll") &&
           report.Contains("DataThread.dll");
        if(!aggregated){
            Console.WriteLine("AGGREGATE_EXCEPTION="+detail.Substring(0,Math.Min(460,detail.Length)).Replace("\r"," ").Replace("\n"," "));
            Console.WriteLine("AGGREGATE_REPORT="+report.Substring(0,Math.Min(460,report.Length)).Replace("\r"," ").Replace("\n"," "));
        }
        Assert("aggregate_integrity_and_multiple_unsigned",aggregated);
        Console.WriteLine("V10_ASSERTIONS="+passed+"/"+(passed+failed));
        Console.WriteLine("V10_NO_CLIENT_OR_DATABASE_EXECUTION");
        return failed==0?0:1;
    }
}
