using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using Albetros.Compatibility;
internal static class LiveBootstrapReadOnlyFixture {
 static int Main(string[] args) {
  try {
   var seed=Regex.Match(File.ReadAllText(args[0]),"DefaultSeed\\s*=\\s*\"([^\"]+)\"").Groups[1].Value;
   if(seed.Length!=16)throw new InvalidDataException("reference seed");
   var cipher=new ManagedCastCfb64();cipher.SetKey(Encoding.ASCII.GetBytes(seed));
   using(var client=new TcpClient()){
    client.ReceiveTimeout=3000;client.SendTimeout=3000;client.Connect("169.254.68.168",5816);
    using(var stream=client.GetStream()){
     var head=Read(stream,15);var plain=cipher.Decrypt(head);int n=BitConverter.ToInt32(plain,11);
     if(n<12||n>1024){Console.WriteLine("LIVE_HEADER_FAIL");return 2;}
     var tail=cipher.Decrypt(Read(stream,n-4));var b=plain.Concat(tail).ToArray();
     bool footer=Encoding.ASCII.GetString(b,b.Length-8,8)=="TQServer";
     int pos=15;int[] lengths=new int[6];
     for(int i=0;i<6;i++){if(pos+4>b.Length-8)throw new InvalidDataException("chunk header");int len=BitConverter.ToInt32(b,pos);pos+=4;if(len<=0||len>b.Length-8-pos)throw new InvalidDataException("chunk bounds");lengths[i]=len;pos+=len;}
     bool valid=footer&&pos==b.Length-8&&lengths[1]==8&&lengths[2]==8;
     Console.WriteLine("LIVE_WIRE bytes="+b.Length+" header="+n+" footer="+footer+" chunk_lengths="+string.Join(",",lengths)+" valid="+valid);
     Console.WriteLine("PROBE_READ_ONLY no client response or credentials sent");return valid?0:3;
    }
   }
  }catch(Exception e){Console.WriteLine("PROBE_FAIL "+e.GetType().Name);return 1;}
 }
 static byte[] Read(NetworkStream s,int count){var a=new byte[count];int p=0;while(p<count){int n=s.Read(a,p,count-p);if(n==0)throw new EndOfStreamException();p+=n;}return a;}
}
