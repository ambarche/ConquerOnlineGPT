using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Web.Script.Serialization;
using Albetros.Game;
using Albetros.Encryption;
using Albetros.Compatibility;
class CastProductionFixture {
 static int count;
 static byte[] Hex(string s){return Enumerable.Range(0,s.Length/2).Select(i=>Convert.ToByte(s.Substring(i*2,2),16)).ToArray();}
 static void Check(bool ok,string name){if(!ok)throw new InvalidDataException(name);Console.WriteLine("PASS "+name);count++;}
 static Type T=typeof(Player).Assembly.GetType("Albetros.Game.Native5987CastCipher",true);
 const BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;
 static object New(byte[] k){return Activator.CreateInstance(T,F,null,new object[]{k},null);}
 static void Rekey(object c,byte[] key,byte[] e,byte[] d){T.GetMethod("Rekey",F).Invoke(c,new object[]{key,e,d});}
 static byte[] Transform(object c,string method,byte[] b,int[] parts){var r=new List<byte>();int pos=0;foreach(int n in parts){var part=b.Skip(pos).Take(n).ToArray();T.GetMethod(method,F).Invoke(c,new object[]{part});r.AddRange(part);pos+=n;}if(pos!=b.Length)throw new InvalidDataException("partition");return r.ToArray();}
 static int Main(string[] args){try{
  var js=new JavaScriptSerializer();var vectors=js.Deserialize<List<Dictionary<string,string>>>(File.ReadAllText(args[0]));
  var c=New(new byte[16]);int i=0;
  foreach(var v in vectors){i++;var k=Hex(v["key"]);var iv=Hex(v["iv"]);var plain=Hex(v["plain"]);var cipher=Hex(v["cipher"]);
   Rekey(c,k,iv,iv);
   Check(Transform(c,"Encrypt",plain,new[]{1,7,8,21}).SequenceEqual(cipher),"production rekey/fragmented encrypt "+i);
   Check(Transform(c,"Decrypt",cipher,new[]{15,22}).SequenceEqual(plain),"production independent decrypt state "+i);
  }
  var first=vectors[0];var key=Hex(first["key"]);var iv0=Hex(first["iv"]);var raw=Hex(first["plain"]);
  var a=New(key);var b=New(key);Rekey(a,key,iv0,iv0);Rekey(b,key,iv0,iv0);
  Transform(a,"Encrypt",raw,new[]{37});Check(Transform(b,"Encrypt",raw,new[]{37}).SequenceEqual(Hex(first["cipher"])),"per-connection state isolated");
  var vboot=js.Deserialize<Dictionary<string,string>>(File.ReadAllText(args[1]));
  var factory=typeof(Player).GetMethod("CreateNative5987Cryptographer",BindingFlags.NonPublic|BindingFlags.Static);
  var boot=factory.Invoke(null,null);var bootPlain=Hex(vboot["plain"]);var bootCipher=Hex(vboot["cipher"]);
  Check(Transform(boot,"Encrypt",bootPlain,new[]{333}).SequenceEqual(bootCipher),"production bootstrap matches exact native oracle");
  var decoded=Transform(boot,"Decrypt",bootCipher,new[]{15,318});
  Check(decoded.SequenceEqual(bootPlain)&&BitConverter.ToInt32(decoded,11)==322&&System.Text.Encoding.ASCII.GetString(decoded,325,8)=="TQServer","native parser header/trailer synthetic contract");
  var legacy=new GameCryptography(key);var standard=new ManagedCastCfb64();standard.SetKey(key);var buf=(byte[])raw.Clone();legacy.Encrypt(buf);
  Check(buf.SequenceEqual(standard.Encrypt(raw)),"unchanged legacy CAST path");
  Console.WriteLine("PRODUCTION_KAT_PASS "+count);return 0;
 }catch(Exception e){Console.Error.WriteLine("FAIL "+e.GetType().Name+" "+e.Message);return 1;}}
}
