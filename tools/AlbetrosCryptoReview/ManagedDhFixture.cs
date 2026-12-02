using System;
using Albetros.Compatibility;
using Org.BouncyCastle.Math;

internal static class ManagedDhFixture
{
    static int passed;
    static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);Console.WriteLine("PASS "+label);passed++;}
    static string H(byte[] x){return BitConverter.ToString(x).Replace("-","");}
    static bool Reject(ManagedAlbetrosDh dh,string peer){try{dh.ComputeKey(peer);return false;}catch(ArgumentException){return true;}}
    static int Main()
    {
        var a=new ManagedAlbetrosDh(); var b=new ManagedAlbetrosDh();
        Check(Reject(a,"05"),"uninitialized rejected");
        a.GenerateKeys();b.GenerateKeys();
        Check(a.PublicKeyHex.Length>0 && a.PublicKeyHex.Length<=128 && a.PublicKeyHex.Length%2==0,"public hex shape");
        var ab=a.ComputeKey(b.PublicKeyHex);var ba=b.ComputeKey(a.PublicKeyHex);
        Check(ab.Length==64 && ba.Length==64 && H(ab)==H(ba),"peer agreement 64-byte buffer");
        Check(H(ManagedAlbetrosDh.FormatSecret(new BigInteger("010203",16),64))=="010203"+new string('0',122),"minimal secret at offset zero, zero tail");
        Check(Reject(a,"00")&&Reject(a,"01"),"trivial peer rejected");
        Check(Reject(a,"ZZ")&&Reject(a,new string('F',129)),"invalid hex and oversize rejected");
        Check(Reject(a,new string('F',128)),"peer outside group rejected");
        Console.WriteLine("PASS_COUNT="+passed);return 0;
    }
}
