using System;
using System.Linq;
using System.Text;
using System.IO;
using Albetros.Game;
using Albetros.Core;
using Albetros.Encryption;
using Albetros.Compatibility;
internal static class GameDhEnvelopeFixture {
 static int passed;
 static void Check(bool ok,string name){if(!ok)throw new InvalidDataException(name);Console.WriteLine("PASS "+name);passed++;}
 static byte[] Chunk(BinaryReader r,int expected){int n=r.ReadInt32();if(n!=expected)throw new InvalidDataException("chunk length");var b=r.ReadBytes(n);if(b.Length!=n)throw new EndOfStreamException();return b;}
 static byte[] Part(byte[] b,int start,int len){var x=new byte[len];Buffer.BlockCopy(b,start,x,0,len);return x;}
 static int Main(){try{
  var dh=new DHKeyExchange.ServerKeyExchange();
  var frame=dh.CreateServerKeyPacket();
  Check(frame.Length>=206&&frame.Length<=333,"legacy envelope length range");
  using(var r=new BinaryReader(new MemoryStream(frame))){
    r.ReadBytes(11);Check(r.ReadInt32()==frame.Length-11,"declared length matches");
    Chunk(r,12);var outIv=Chunk(r,8);var inIv=Chunk(r,8);
    Check(outIv.All(x=>x==0)&&inIv.All(x=>x==0),"advertised IVs initialized to zero");
    var prime=Chunk(r,128);var generator=Chunk(r,2);
    Check(prime.All(x=>Uri.IsHexDigit((char)x))&&Encoding.ASCII.GetString(generator)=="05","legacy group fields");
    int n=r.ReadInt32();Check(n>0&&n<=128,"public length bounded");
    var pub=r.ReadBytes(n);Check(pub.Length==n&&pub.All(x=>Uri.IsHexDigit((char)x)),"public encoding hex");
    Check(Encoding.ASCII.GetString(r.ReadBytes(8))=="TQServer"&&r.BaseStream.Position==frame.Length,"trailer and exact boundary");
  }
  var key=Encoding.ASCII.GetBytes(Common.GameKey);
  var actual=new GameCryptography(key);var ciphertext=(byte[])frame.Clone();actual.Encrypt(ciphertext);
  var independent=new ManagedCastCfb64();independent.SetKey(key);independent.EncryptIV=new byte[8];independent.DecryptIV=new byte[8];
  Check(independent.Encrypt(frame).SequenceEqual(ciphertext),"active native CAST matches managed reference");
  Check(independent.Decrypt(ciphertext).SequenceEqual(frame),"independent decrypt matches generated envelope");
  for(int split=1;split<frame.Length;split++){
    var c=new ManagedCastCfb64();c.SetKey(key);
    if(!c.Decrypt(Part(ciphertext,0,split)).Concat(c.Decrypt(Part(ciphertext,split,frame.Length-split))).SequenceEqual(frame))throw new InvalidDataException("fragment split");
  }
  Check(true,"all ciphertext split positions");
  Array.Clear(key,0,key.Length);Array.Clear(frame,0,frame.Length);Array.Clear(ciphertext,0,ciphertext.Length);
  Console.WriteLine("FIXTURE_PASS "+passed+"; server/reference only; native 5987 compatibility UNVERIFIED");return 0;
 }catch(Exception e){Console.WriteLine("FIXTURE_FAIL "+e.GetType().Name+" "+e.Message);return 1;}}
}
