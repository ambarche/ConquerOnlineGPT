using System;
using Albetros.Compatibility;
using Org.BouncyCastle.Crypto.Engines;
using Org.BouncyCastle.Crypto.Parameters;

internal static class ManagedCastFixture
{
    private static int passed;
    private static byte[] Hex(string s) { var a=new byte[s.Length/2]; for(int i=0;i<a.Length;i++) a[i]=Convert.ToByte(s.Substring(i*2,2),16); return a; }
    private static string H(byte[] a) { return BitConverter.ToString(a).Replace("-",""); }
    private static byte[] Seq(int n) { var a=new byte[n]; for(int i=0;i<n;i++) a[i]=(byte)i; return a; }
    private static byte[] Part(byte[] a,int start,int count) { var b=new byte[count]; Buffer.BlockCopy(a,start,b,0,count);return b; }
    private static void Check(bool ok,string label) { if(!ok)throw new Exception("FAIL "+label); Console.WriteLine("PASS "+label);passed++; }
    private static ManagedCastCfb64 New(byte[] key) { var x=new ManagedCastCfb64();x.SetKey(key);x.EncryptIV=Seq(8);x.DecryptIV=Seq(8);return x; }
    private static void Rfc(string key,string expected) {var e=new Cast5Engine();e.Init(true,new KeyParameter(Hex(key)));var b=new byte[8];e.ProcessBlock(Hex("0123456789ABCDEF"),0,b,0);Check(H(b)==expected,"RFC2144 "+key.Length*4);}
    private static void Vector(int len,string expected)
    {
        var key=Seq(len);var plain=Seq(37);var x=New(key);
        var cipher=x.Encrypt(plain);Check(H(cipher)==expected,"OpenSSL CFB64 key="+len);
        Check(H(x.Decrypt(cipher))==H(plain),"independent decrypt state "+len);
        for(int split=0;split<=plain.Length;split++)
        {
            var y=New(key);var a=y.Encrypt(Part(plain,0,split));var b=y.Encrypt(Part(plain,split,plain.Length-split));
            if(H(a)+H(b)!=expected)throw new Exception("split "+split);
        }
        Check(true,"all 38 encrypt split positions "+len);
        var z=New(key);z.Encrypt(Part(plain,0,3));z.SetKey(key);z.EncryptIV=Seq(8);
        Check(H(z.Encrypt(plain))==expected,"rekey resets offset "+len);
    }
    private static int Main()
    {
        Rfc("0123456712345678234567893456789A","238B4FE5847E44B2");
        Rfc("01234567123456782345","EB6A711A2C02271B");
        Rfc("0123456712","7AC816D16E9B302E");
        Vector(5,"9B33ED7557DFB2E1A744516EFBEDA6E476F590482320617B3B4374433807A362ED11DE22BF");
        Vector(10,"95837EB600B845C0C8D5AEB4EC9B878DB675A94641161E764C37791B4C44E7F2A8A48F3930");
        Vector(16,"20B52F74A39BBCE25026A235EB6F9A5AE4C7610D26B75B9A644E4BA64D546C02DB64DCDA03");
        Vector(64,"20B52F74A39BBCE25026A235EB6F9A5AE4C7610D26B75B9A644E4BA64D546C02DB64DCDA03");
        bool invalid=false;try{new ManagedCastCfb64().SetKey(new byte[4]);}catch(ArgumentException){invalid=true;}Check(invalid,"reject short key");
        Console.WriteLine("PASS_COUNT="+passed);return 0;
    }
}
