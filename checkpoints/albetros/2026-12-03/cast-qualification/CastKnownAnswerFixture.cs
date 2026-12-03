using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Org.BouncyCastle.Crypto.Parameters;
using NativeEngine=Canyon.Network.Security.BouncyCastle.Cast5Engine;
using StandardEngine=Org.BouncyCastle.Crypto.Engines.Cast5Engine;
class CastKnownAnswerFixture {
 static byte[] Hex(string s){return Enumerable.Range(0,s.Length/2).Select(i=>Convert.ToByte(s.Substring(i*2,2),16)).ToArray();}
 static void Check(bool ok,string name){if(!ok)throw new InvalidDataException(name);Console.WriteLine("PASS "+name);}
 static byte[] Cfb(byte[] key,byte[] iv,byte[] data,bool encrypt,int[] chunks){
  var e=new NativeEngine();e.Init(true,new KeyParameter(key.Take(16).ToArray()));
  iv=(byte[])iv.Clone();var output=new byte[data.Length];int pos=0,n=0;
  foreach(var size in chunks)for(int j=0;j<size;j++){if(n==0)e.ProcessBlock(iv,0,iv,0);byte v=data[pos];output[pos]=(byte)(v^iv[n]);iv[n]=encrypt?output[pos]:v;n=(n+1)&7;pos++;}
  Check(pos==data.Length,"stream boundary");return output;
 }
 static void Main(string[] args){
  string[] keys={"0123456712345678234567893456789A","01234567123456782345","0123456712"};
  string[] expected={"238B4FE5847E44B2","EB6A711A2C02271B","7AC816D16E9B302E"};
  for(int i=0;i<3;i++){var e=new StandardEngine();e.Init(true,new KeyParameter(Hex(keys[i])));var output=new byte[8];e.ProcessBlock(Hex("0123456789ABCDEF"),0,output,0);Check(output.SequenceEqual(Hex(expected[i])),"standard RFC2144 vector "+(i+1));}
  var vectors=new JavaScriptSerializer().Deserialize<List<Dictionary<string,string>>>(File.ReadAllText(args[0]));int id=0;
  foreach(var v in vectors){id++;var key=Hex(v["key"]);var iv=Hex(v["iv"]);var plain=Hex(v["plain"]);var cipher=Hex(v["cipher"]);
   Check(Cfb(key,iv,plain,true,new[]{plain.Length}).SequenceEqual(cipher),"Canyon vs native oracle "+id);
   Check(Cfb(key,iv,cipher,false,new[]{15,plain.Length-15}).SequenceEqual(plain),"Canyon native decryption "+id);
   Check(Cfb(key,iv,plain,true,new[]{1,7,8,plain.Length-16}).SequenceEqual(cipher),"Canyon fragmentation "+id);
  }
  Console.WriteLine("CAST_KAT_PASS");
 }
}
