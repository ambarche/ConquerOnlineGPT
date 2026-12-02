using System;
using System.IO;
using System.Linq;
using DMapLoader;
internal static class SMapFixture
{
    static int checks;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
    static byte[] Synthetic(){
        using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){
            w.Write(7);w.Write(3);w.Write(4);w.Write(4);
            w.Write(new byte[]{0x12,0x80,0});w.Write(new byte[4]);
            w.Write(new byte[]{0xe4,0x1b,0x55});w.Write(new byte[5]);w.Write(0);return m.ToArray();}
    }
    static bool Reject(byte[] b,int id){try{using(var s=new MemoryStream(b))DMap.Read(s,id);return false;}catch(InvalidDataException){return true;}catch(IOException){return true;}}
    static int Main(string[] args){
        var b=Synthetic();DMap map;using(var m=new MemoryStream(b))map=DMap.Read(m,7);
        Check(map.Check(1,0)&&map.Check(0,1)&&map.Check(3,3)&&!map.Check(0,0),"asymmetric collision and bit order");
        Check(!map.Check(-1,0)&&!map.Check(4,0),"invalid collision coordinates blocked");
        Check(Enumerable.Range(0,4).All(x=>map.GetHeight(x,0)==0),"legacy initial zero group");
        Check(map.GetHeight(0,1)==0&&map.GetHeight(1,1)==1&&map.GetHeight(2,1)==0&&map.GetHeight(3,1)==2,"height code 0/1/2/3 mapping");
        Check(map.GetHeight(0,2)==2&&map.GetHeight(1,2)==0&&map.GetHeight(2,2)==1&&map.GetHeight(3,2)==0,"next packed group");
        Check(Reject(b,8),"wrong map ID");Check(Reject(b.Take(b.Length-1).ToArray(),7),"truncated map");
        Check(Reject(b.Concat(new byte[]{0}).ToArray(),7),"trailing data");
        var server=new DMapServer{ConquerPath=args[0]};server.Load(true);
        Check(server.Maps.Count==168,"indexed resources count");
        Check(Enumerable.Range(1712,9).All(id=>!server.Maps.ContainsKey(id)),"missing maps not substituted");
        Check(server.Maps.ContainsKey(unchecked((ushort)900000)),"legacy index ID conversion");
        long cells=0;int mapCount=0;
        foreach(var pair in server.Maps){
            var bytes=File.ReadAllBytes(Path.Combine(args[0],"map","smap",pair.Key+".smap"));
            int count=BitConverter.ToInt32(bytes,4),w=BitConverter.ToInt32(bytes,8),h=BitConverter.ToInt32(bytes,12);
            int pos=16,bit=0,group=0,shift=0;byte heightByte=0;int heightPos=16+count+4;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                bool expected=(bytes[pos]&(1<<bit))!=0;
                int lo=1<<shift,hi=lo<<1;
                int level=(heightByte&lo)==0?0:(heightByte&hi)==0?1:2;
                if(pair.Value.Check(x,y)!=expected||pair.Value.GetHeight(x,y)!=level)throw new Exception("map cell mismatch "+pair.Key);
                if(++bit==8){bit=0;pos++;}
                shift+=2;
                if(shift==8){shift=0;if(++group<w*h/4)heightByte=bytes[heightPos++];}
                cells++;
            }mapCount++;
        }
        Check(mapCount==168&&cells==56765608,"all real resource collision/height cells");
        Console.WriteLine("CELLS="+cells+" PASS_COUNT="+checks);return 0;
    }
}
