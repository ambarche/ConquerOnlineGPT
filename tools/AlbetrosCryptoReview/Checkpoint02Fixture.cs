using System;
using Albetros.Encryption;
using Albetros.Game;
using Canyon.Network.Security.BouncyCastle;

internal static class Checkpoint02Fixture
{
    private static int passed;
    private static byte[] Seq(int n, int start = 0) { var a = new byte[n]; for (int i=0;i<n;i++) a[i]=(byte)(i+start); return a; }
    private static byte[] Part(byte[] a, int i, int n) { var b=new byte[n]; Buffer.BlockCopy(a,i,b,0,n); return b; }
    private static string Hex(byte[] a) { return BitConverter.ToString(a).Replace("-","").ToLowerInvariant(); }
    private static void Eq(string name, string got, string expected) { if(got!=expected) throw new Exception(name+": "+got+" != "+expected); passed++; }
    private static void True(string name, bool ok) { if(!ok) throw new Exception(name); passed++; }
    private static void Throws<T>(string name, Action action) where T:Exception { try { action(); } catch(T) { passed++; return; } throw new Exception(name); }
    private static Blowfish New(BlowfishAlgorithm mode, int keyLen=16) { var b=new Blowfish(mode); b.SetKey(Seq(keyLen)); b.EncryptIV=Seq(8); b.DecryptIV=Seq(8); return b; }
    private static void Stream(BlowfishAlgorithm mode, string expected)
    {
        var plain=Seq(37);
        using(var b=New(mode)) {
            var cipher=b.Encrypt(plain); Eq(mode+" oracle",Hex(cipher),expected);
            Eq(mode+" decrypt",Hex(b.Decrypt(cipher)),Hex(plain));
            for(int i=0;i<=37;i++) using(var x=New(mode)) {
                Eq(mode+" split encrypt "+i,Hex(x.Encrypt(Part(plain,0,i)))+Hex(x.Encrypt(Part(plain,i,37-i))),expected);
                Eq(mode+" split decrypt "+i,Hex(x.Decrypt(Part(cipher,0,i)))+Hex(x.Decrypt(Part(cipher,i,37-i))),Hex(plain));
            }
        }
    }
    public static int Main()
    {
        using(var b=New(BlowfishAlgorithm.ECB)) {
            Eq("ECB first block plus untouched tail",Hex(b.Encrypt(Seq(16))),"20b42d77a79ebae50000000000000000");
            Eq("ECB decrypt",Hex(b.Decrypt(b.Encrypt(Seq(8)))),Hex(Seq(8)));
            Throws<ArgumentException>("ECB unsafe short",()=>b.Encrypt(Seq(7)));
        }
        using(var b=New(BlowfishAlgorithm.CBC)) {
            string want="98ed0a15f0337b1ba7f2cb50909a52c0f21d011713647db1b785dc2abbc938c5";
            var p=Seq(32); var c=b.Encrypt(p);
            Eq("CBC oracle",Hex(c),want); Eq("CBC decrypt",Hex(b.Decrypt(c)),Hex(p));
            Eq("CBC final IV",Hex(b.EncryptIV),want.Substring(want.Length-16));
            Eq("CBC decrypt final IV",Hex(b.DecryptIV),want.Substring(want.Length-16));
            for(int i=0;i<=32;i+=8) using(var x=New(BlowfishAlgorithm.CBC)) {
                Eq("CBC encrypt split "+i,Hex(x.Encrypt(Part(p,0,i)))+Hex(x.Encrypt(Part(p,i,32-i))),want);
                Eq("CBC decrypt split "+i,Hex(x.Decrypt(Part(c,0,i)))+Hex(x.Decrypt(Part(c,i,32-i))),Hex(p));
            }
            string iv=Hex(b.EncryptIV);
            Throws<ArgumentException>("CBC unsafe tail",()=>b.Encrypt(Seq(9))); Eq("CBC rejected without IV mutation",Hex(b.EncryptIV),iv);
            Throws<ArgumentException>("CBC unsafe decrypt",()=>b.Decrypt(Seq(9)));
        }
        Stream(BlowfishAlgorithm.OFB64,"20b52f74a39bbce255a6fec50ed045cd5d9ab34ee88bec4d403333c5c94c316e50cda31520");
        using(var b=New(BlowfishAlgorithm.CFB64)) {
            b.Encrypt(Seq(3)); var old=b.EncryptIV; b.EncryptIV=Seq(12,8);
            True("IV live array",Object.ReferenceEquals(old,b.EncryptIV));
            Eq("IV setter copies eight",Hex(old),"08090a0b0c0d0e0f");
            Eq("IV replacement at nonzero offset",Hex(b.Encrypt(Seq(16,3))),"0808080808edd23cc1aa5f1186b62165");
        }
        using(var b=New(BlowfishAlgorithm.CFB64)) {
            b.Encrypt(Seq(3)); b.SetKey(Seq(11));
            Eq("rekey preserves evolved IV",Hex(b.EncryptIV),"20b52f77a79ebae5");
            Eq("rekey resets offset",Hex(b.Encrypt(Seq(17))),"008c012bc1e711c78477c18106c3f4d9c5");
        }
        int[] lengths={0,1,4,10,11,17};
        string[] expected={"4a1aed33df711902c4fdafc8e86dbb7d4e","4a1aed33df711902c4fdafc8e86dbb7d4e","d3a3bdebfc7657aa9132ea7c1de9cf2672","95837eb600b845c0c8d5aeb4ec9b878db6","7539bb4af81734aa8e43da647f7c84832e","20b52f74a39bbce25026a235eb6f9a5ae4"};
        var engine=new Cast5Engine(Cast5Profile.Standard);
        for(int i=0;i<lengths.Length;i++) {
            engine.SetKey(Seq(lengths[i])); var a=Seq(17); var o=new byte[17]; var iv=Seq(8); int n=0;
            engine.TransformCfb64(a,o,iv,ref n,true); Eq("shared sequential rekey "+lengths[i],Hex(o),expected[i]);
        }
        engine.Clear(); Throws<InvalidOperationException>("cleared engine",()=>engine.EncryptBlock(Seq(8),0,new byte[8],0));
        engine.SetKey(Seq(16)); Throws<ArgumentOutOfRangeException>("block offset",()=>engine.EncryptBlock(Seq(8),1,new byte[8],0));
        using(var b=New(BlowfishAlgorithm.CFB64)) {
            b.Dispose(); b.Dispose(); Throws<ObjectDisposedException>("disposed owner",()=>b.Encrypt(Seq(8)));
        }
        var nativePrimitive=new Cast5Engine(Cast5Profile.Native5987);
        nativePrimitive.SetKey(Seq(16)); var nativeBlock=new byte[8]; nativePrimitive.EncryptBlock(Seq(8),0,nativeBlock,0);
        Eq("native original table ECB baseline",Hex(nativeBlock),"f99029b4eed78d28");
        var native=new Native5987CastCipher(Seq(16)); native.Rekey(Seq(16),Seq(8),Seq(8));
        using(var legacy=New(BlowfishAlgorithm.CFB64)) {
            var p=Seq(19); var copy=(byte[])p.Clone(); native.Encrypt(copy);
            var baseline=new byte[p.Length]; var iv=Seq(8); int offset=0;
            nativePrimitive.TransformCfb64(p,baseline,iv,ref offset,true);
            Eq("native shared path",Hex(copy),Hex(baseline));
            True("standard and native profiles distinct",Hex(copy)!=Hex(legacy.Encrypt(p)));
            native.Decrypt(copy); Eq("native independent directions",Hex(copy),Hex(p));
        }
        var game=new GameCryptography(Seq(16));game.SetIvs(Seq(8),Seq(8));
        var packet=Seq(17);game.Encrypt(packet);Eq("legacy owner in-place",Hex(packet),expected[5]);game.Decrypt(packet);Eq("legacy owner roundtrip",Hex(packet),Hex(Seq(17)));
        True("single assembly primitive",typeof(Cast5Engine).Assembly==typeof(Blowfish).Assembly);
        Console.WriteLine("CHECKPOINT02_PASS_COUNT="+passed);return 0;
    }
}
