using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Albetros.Game;
using Albetros.Encryption;
using Albetros.Compatibility;
internal static class Native5987BootstrapFixture {
 static int passed;
 static void Check(bool ok,string label){if(!ok)throw new InvalidDataException(label);Console.WriteLine("PASS "+label);passed++;}
 static byte[] Slice(byte[] b,int off,int n){var x=new byte[n];Buffer.BlockCopy(b,off,x,0,n);return x;}
 static bool Parse(byte[] b){
  try {
   if(b.Length<15)return false;
   int declared=BitConverter.ToInt32(b,11);
   if(declared<12||declared>1024||declared+11!=b.Length)return false;
   if(Encoding.ASCII.GetString(b,b.Length-8,8)!="TQServer")return false;
   int pos=15;
   for(int i=0;i<6;i++){if(pos+4>b.Length-8)return false;int n=BitConverter.ToInt32(b,pos);pos+=4;if(n<=0||n>b.Length-8-pos)return false;if((i==1||i==2)&&n!=8)return false;pos+=n;}
   return pos==b.Length-8;
  }catch(ArgumentException){return false;}
 }
 static byte[] Encode(MethodInfo m,bool native,byte[] plain){var c=(GameCryptography)m.Invoke(null,new object[]{native});var b=(byte[])plain.Clone();c.Encrypt(b);return b;}
 static byte[] Decode(byte[] key,byte[] cipher,int split){var c=new ManagedCastCfb64();c.SetKey(key);return c.Decrypt(Slice(cipher,0,split)).Concat(c.Decrypt(Slice(cipher,split,cipher.Length-split))).ToArray();}
 static int Main(string[] args){try{
  var seed=Regex.Match(File.ReadAllText(args[0]),"DefaultSeed\\s*=\\s*\"([^\"]+)\"").Groups[1].Value;
  var key=Encoding.ASCII.GetBytes(seed);Check(key.Length==16,"reference seed length");
  var legacy=Encoding.ASCII.GetBytes(Albetros.Core.Common.GameKey);Check(!key.SequenceEqual(legacy),"native and legacy seeds differ");
  var m=typeof(Player).GetMethod("CreateBootstrapCryptographer",BindingFlags.NonPublic|BindingFlags.Static);Check(m!=null,"compiled production selector");
  var plain=new DHKeyExchange.ServerKeyExchange().CreateServerKeyPacket();
  Check(Parse(plain),"generated envelope satisfies native static header trailer IV checks");
  var old=Encode(m,false,plain);var current=Encode(m,true,plain);
  Check(!old.SequenceEqual(current),"native mode changes bootstrap ciphertext");
  Check(Parse(Decode(legacy,old,15)),"legacy mode preserved");
  Check(!Parse(Decode(key,old,15)),"old seed fails native header trailer checks");
  Check(Decode(key,current,15).SequenceEqual(plain),"native seed independent decode");
  Check(Parse(Decode(key,current,15)),"native static parser model accepts candidate");
  for(int i=0;i<=current.Length;i++)if(!Decode(key,current,i).SequenceEqual(plain))throw new InvalidDataException("fragment");
  Check(true,"all fragmentation boundaries");
  var bad=(byte[])plain.Clone();bad[bad.Length-1]^=1;Check(!Parse(bad),"bad trailer rejected");
  bad=(byte[])plain.Clone();bad[11]^=1;Check(!Parse(bad),"bad declared length rejected");
  Check(!Parse(Slice(plain,0,plain.Length-1)),"truncated frame rejected");
  Console.WriteLine("FIXTURE_PASS "+passed+"; static native parser model, actual client runtime pending");return 0;
 }catch(Exception e){Console.WriteLine("FIXTURE_FAIL "+e.GetType().Name+" "+e.Message);return 1;}}
}
