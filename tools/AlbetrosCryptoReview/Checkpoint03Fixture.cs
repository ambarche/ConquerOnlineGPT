extern alias baseline;
using System;
using System.Text;
using System.Threading.Tasks;
using Encryption = Albetros.Encryption;
using Original = baseline::Albetros.Encryption;
internal static class Checkpoint03Fixture
{
    private static int passed;
    private static void Eq(string tag, byte[] actual, byte[] expected) {
        if (actual.Length!=expected.Length) throw new Exception(tag+" length");
        for(int i=0;i<actual.Length;i++) if(actual[i]!=expected[i]) throw new Exception(tag+" mismatch at "+i);
        passed++;
    }
    private static void Check(string tag,bool ok) { if(!ok)throw new Exception(tag);passed++; }
    private static byte[] Pad(string s) { var b=new byte[16]; var a=Encoding.ASCII.GetBytes(s); Buffer.BlockCopy(a,0,b,0,a.Length);return b; }
    private static byte[] Bytes(int a,int n) { var b=new byte[n];for(int i=0;i<n;i++)b[i]=(byte)(a+i);return b; }
    internal sealed class SyntheticUser { internal string Username; internal int PasswordSeed; }
    private static string OriginalLogin(SyntheticUser user, byte[] passwordArray) {
                        baseline::msvcrt.msvcrt.srand(user.PasswordSeed);
                        var rc5Key = new byte[16];
                        for (var i = 0; i < 16; i++) rc5Key[i] = (byte)baseline::msvcrt.msvcrt.rand();
                        var password = Encoding.ASCII.GetString((new Original.ConquerPasswordCryptographer(user.Username).Decrypt(new Original.RC5(rc5Key).Decrypt(passwordArray), 16))).TrimEnd('\0');
        return password;
    }
    private static string MigratedLogin(SyntheticUser user, byte[] passwordArray) {
                        var legacyRandom = new Encryption.LegacyRandom(user.PasswordSeed);
                        var rc5Key = new byte[16];
                        for (var i = 0; i < 16; i++) rc5Key[i] = (byte)legacyRandom.Next();
                        var password = Encoding.ASCII.GetString((new Encryption.ConquerPasswordCryptographer(user.Username).Decrypt(new Encryption.RC5(rc5Key).Decrypt(passwordArray), 16))).TrimEnd('\0');
        return password;
    }
    private static void Cases(string name) {
        var old=new Original.ConquerPasswordCryptographer(name);
        var current=new Encryption.ConquerPasswordCryptographer(name);
        for(int i=0;i<256;i++) {
            var input=new byte[]{(byte)i};
            Eq("synthetic single-byte decrypt",current.Decrypt(input,1),old.Decrypt(input,1));
        }
        foreach(string sample in new[]{"aAzZ09","ABCxyz123","Test_42","", "0123456789ABCDEF"}) {
            var a=Pad(sample);var b=(byte[])a.Clone();
            var x=old.Encrypt(a,16);var y=current.Encrypt(b,16);
            Eq("password encoding",y,x);Eq("legacy input mutation",b,a);
            Eq("password decoding",current.Decrypt(y,16),old.Decrypt(x,16));
        }
        var stops=Bytes(1,16);stops[4]=0;
        Eq("zero termination",current.Decrypt(stops,16),old.Decrypt(stops,16));
        Eq("zero length",current.Decrypt(new byte[0],0),old.Decrypt(new byte[0],0));
    }
    public static int Main() {
        string[] names={"","fixtureA","FixtureA","fixture09","fixture_16chars","caf\u00e9","sameAB","sameBA"};
        foreach(string name in names) Cases(name);
        int[] seeds={100000,89999999,31415926,0,-1,int.MinValue,int.MaxValue};
        foreach(string name in names) foreach(int seed in seeds) {
            var user=new SyntheticUser{Username=name,PasswordSeed=seed};
            var raw=Bytes(seed,16);
            Check("exact legacy LoginServer crypto fragment",MigratedLogin(user,raw)==OriginalLogin(user,raw));
        }
        var expected=new string[64];
        for(int i=0;i<expected.Length;i++) {
            var user=new SyntheticUser{Username="fixture"+i,PasswordSeed=100000+i*37};
            expected[i]=OriginalLogin(user,Bytes(i,16));
        }
        Parallel.For(0,64,i=>{
            var user=new SyntheticUser{Username="fixture"+i,PasswordSeed=100000+i*37};
            if(MigratedLogin(user,Bytes(i,16))!=expected[i])throw new Exception("parallel login crypto regression");
        });
        Check("64 concurrent synthetic caller instances",true);
        Check("same assembly primitive",typeof(Encryption.LegacyRandom).Assembly==typeof(Encryption.ConquerPasswordCryptographer).Assembly);
        foreach(var ar in typeof(Encryption.LegacyRandom).Assembly.GetReferencedAssemblies())
            Check("no managed wrapper reference",!String.Equals(ar.Name,"msvcrt",StringComparison.OrdinalIgnoreCase));
        Console.WriteLine("CHECKPOINT03_PASS_COUNT="+passed);
        return 0;
    }
}
