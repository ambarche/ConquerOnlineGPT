using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Security.Cryptography;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Crypto.Parameters;
using Albetros.Game;
using N = System.Numerics.BigInteger;
// Test-only doubles: no legacy encryption, server, socket, or DB assembly is loaded.
namespace Albetros.Encryption {
 public class GameCryptography {
  public byte[] Key, OutIv, InIv;
  public void SetKey(byte[] k){Key=(byte[])k.Clone();}
  public void SetIvs(byte[] a,byte[] b){OutIv=(byte[])a.Clone();InIv=(byte[])b.Clone();}
 }
}
namespace Albetros.Game { internal static class Kernel { internal static readonly Random RND=new Random(1234); } }
static class Fixture {
 static int n;
 static readonly Type T=typeof(DHKeyExchange.ServerKeyExchange);
 static readonly BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 static void C(bool ok,string name){if(!ok)throw new Exception(name);n++;Console.WriteLine("PASS "+name);}
 static string Format(BigInteger x){return (string)T.GetMethod("FormatLegacyPublic",Flags).Invoke(null,new object[]{x});}
 static byte[] Key(DHKeyExchange.ServerKeyExchange e,string peer){return (byte[])T.GetMethod("ComputeLegacyKey",Flags).Invoke(e,new object[]{peer});}
 static void Reject(DHKeyExchange.ServerKeyExchange e,string peer,string name){
  bool rejected=false;try{Key(e,peer);}catch(TargetInvocationException ex){rejected=ex.InnerException is ArgumentException || ex.InnerException is ArithmeticException;}
  C(rejected,name);
 }
 static byte[] Chunk(BinaryReader r,int exact){int len=r.ReadInt32();if(len!=exact)throw new Exception("chunk width");var a=r.ReadBytes(len);if(a.Length!=len)throw new EndOfStreamException();return a;}
 static string Parse(byte[] frame,out string p,out string g){
  using(var r=new BinaryReader(new MemoryStream(frame))){
   r.ReadBytes(11);if(r.ReadInt32()!=frame.Length-11)throw new Exception("envelope size");
   Chunk(r,12);if(Chunk(r,8).Any(x=>x!=0)||Chunk(r,8).Any(x=>x!=0))throw new Exception("IV order/size");
   p=Encoding.ASCII.GetString(Chunk(r,128));g=Encoding.ASCII.GetString(Chunk(r,2));
   int len=r.ReadInt32();if(len<=0||len>128||(len&1)!=0)throw new Exception("public width");
   string y=Encoding.ASCII.GetString(r.ReadBytes(len));if(y.Length!=len||y.Any(c=>!Uri.IsHexDigit(c)||char.IsLower(c)))throw new Exception("public format");
   if(Encoding.ASCII.GetString(r.ReadBytes(8))!="TQServer"||r.BaseStream.Position!=frame.Length)throw new Exception("envelope boundary");return y;
  }
 }
 static N ToN(BigInteger b){return new N(b.ToByteArrayUnsigned().Reverse().Concat(new byte[]{0}).ToArray());}
 static byte[] Unsigned(N v){var x=v.ToByteArray();return x.Reverse().SkipWhile(b=>b==0).ToArray();}
 static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
 static byte[] OracleKdf(byte[] a){using(var m=MD5.Create()){var prefix=a.TakeWhile(x=>x!=0).ToArray();var first=Hex(m.ComputeHash(prefix));return Encoding.ASCII.GetBytes(first+Hex(m.ComputeHash(Encoding.ASCII.GetBytes(first+first))));}}
 static void Main(){
  try{
   C(Format(new BigInteger("f",16))=="0F","byte-aligned public hex");
   C(Format(new BigInteger("80",16))=="80","unsigned high bit public hex");
   C(Format(new BigInteger("abcd",16))=="ABCD","uppercase public hex");
   var a=new DHKeyExchange.ServerKeyExchange();var b=new DHKeyExchange.ServerKeyExchange();string p,g,p2,g2;
   string ya=Parse(a.CreateServerKeyPacket(),out p,out g),yb=Parse(b.CreateServerKeyPacket(),out p2,out g2);
   C(p==p2&&g==g2&&g=="05","original envelope and group");
   var ka=Key(a,yb);var kb=Key(b,ya);C(ka.Length==64&&ka.SequenceEqual(kb),"two-party agreement width and equality");
   Reject(a,"0","reject zero peer");Reject(a,"1","reject one peer");Reject(a,new BigInteger(p,16).Subtract(BigInteger.One).ToString(16),"reject p-1 peer");Reject(a,p,"reject p peer");
   // Synthetic deterministic 160-bit test exponents, original group; no library validation overrides.
   var parameters=new DHParameters(new BigInteger(p,16),new BigInteger(g,16));
   var x=new BigInteger("d2719a87c350e21bb1904de82d1456f60c1490f1",16);
   var nx=ToN(x);var np=ToN(parameters.P);var ng=ToN(parameters.G);
   byte[] shortExpected=null;string shortPeer=null;
   for(int i=0;i<8192;i++){
    var peer=N.ModPow(ng,N.Pow(2,159)+i,np);
    var raw=Unsigned(N.ModPow(peer,nx,np));
    if(raw.Length>0&&raw.Length<64){shortExpected=raw.Concat(new byte[64-raw.Length]).ToArray();shortPeer=Hex(Unsigned(peer));break;}
   }
   C(shortExpected!=null,"independent short-result vector found");
   var d=new DHKeyExchange.ServerKeyExchange();
   T.GetField("_dhParameters",Flags).SetValue(d,parameters);
   T.GetField("_dhPrivate",Flags).SetValue(d,new DHPrivateKeyParameters(x,parameters));
   T.GetField("_clientIv",Flags).SetValue(d,new byte[8]);T.GetField("_serverIv",Flags).SetValue(d,new byte[8]);
   var actual=Key(d,shortPeer);C(actual.SequenceEqual(shortExpected),"short agreement right-zero-fill matches independent arithmetic");
   var kdf=Native5987CastCipher.DeriveSessionKey(actual);C(kdf.SequenceEqual(OracleKdf(shortExpected)),"short agreement KDF equivalence");
   var legacy=new Albetros.Encryption.GameCryptography();d.HandleClientKeyPacket(shortPeer,legacy);C(legacy.Key.SequenceEqual(shortExpected),"legacy caller receives original buffer convention");
   var ca=new Native5987CastCipher(new byte[]{1,2,3,4,5});var cb=new Native5987CastCipher(new byte[]{1,2,3,4,5});
   a.HandleNativeClientKeyPacket(yb,ca);b.HandleNativeClientKeyPacket(ya,cb);
   var data=Encoding.ASCII.GetBytes("isolated compatibility fixture");var orig=(byte[])data.Clone();ca.Encrypt(data);cb.Decrypt(data);C(data.SequenceEqual(orig),"actual native KDF and CAST rekey interoperability");
   Console.WriteLine("TOTAL="+n);
  }catch(Exception ex){Console.WriteLine("FAIL "+ex.GetType().Name+" "+ex.Message);Environment.ExitCode=1;}
 }
}
