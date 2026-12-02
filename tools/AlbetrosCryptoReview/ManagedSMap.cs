using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DMapLoader
{
    // Adaptation of Task08's packed collision reader, extended using Task07 IL.
    // Only the observed square SMap / Load(true) contract is supported.
    public sealed class DMap
    {
        public readonly ushort Width, Height;
        private readonly byte[] walk, heights;
        private DMap(ushort width, ushort height, byte[] collision, byte[] heightBytes)
        { Width=width; Height=height; walk=collision; heights=heightBytes; }

        internal static DMap Read(Stream stream, int expectedId)
        {
            using (var r = new BinaryReader(stream, Encoding.ASCII, true))
            {
                int id=r.ReadInt32(), count=r.ReadInt32(), w=r.ReadInt32(), h=r.ReadInt32();
                if(id!=expectedId || w!=h || w<=0 || w>4096 || (long)w*h>4000000)
                    throw new InvalidDataException("Unqualified SMap ID or geometry.");
                int cells=checked(w*h);
                if(cells%4!=0 || count!=cells/8+1)
                    throw new InvalidDataException("Unsupported SMap packed lengths.");
                byte[] collision=Exact(r,count);
                Exact(r,4);
                byte[] heightBytes=Exact(r,cells/4-1);
                Exact(r,5);
                int portals=r.ReadInt32();
                if(portals<0 || portals>65535) throw new InvalidDataException("Invalid portal count.");
                Exact(r,checked(portals*4));
                if(r.BaseStream.ReadByte()!=-1) throw new InvalidDataException("Unexpected trailing SMap data.");
                return new DMap((ushort)w,(ushort)h,collision,heightBytes);
            }
        }
        internal static byte[] Exact(BinaryReader r,int n)
        {
            byte[] data=r.ReadBytes(n);
            if(data.Length!=n)throw new EndOfStreamException("Truncated SMap data.");
            return data;
        }
        private bool InBounds(int x,int y){return x>=0&&y>=0&&x<Width&&y<Height;}
        public bool Check(int x,int y)
        {
            if(!InBounds(x,y))return false;
            int i=y*Width+x;
            return (walk[i/8] & (1<<(i%8)))!=0;
        }
        public ushort GetHeight(int x,int y)
        {
            if(!InBounds(x,y))throw new ArgumentOutOfRangeException("x/y");
            int i=y*Width+x;
            // Legacy PopulateCustomDmaps initializes group zero to zero,
            // reads the first stored height byte only for group one.
            int group=i/4;
            if(group==0)return 0;
            int bits=(heights[group-1]>>(2*(i%4)))&3;
            return (ushort)(bits==1?1:bits==3?2:0);
        }
    }
    public sealed class DMapServer
    {
        public string ConquerPath { get; set; }
        public Dictionary<int,DMap> Maps { get; private set; } = new Dictionary<int,DMap>();
        public void Load(bool height)
        {
            if(!height)throw new NotSupportedException("Only reviewed Load(true) supported.");
            if(string.IsNullOrWhiteSpace(ConquerPath))throw new InvalidOperationException("Map root missing.");
            var next=new Dictionary<int,DMap>();
            var ids=new HashSet<int>();
            var names=new HashSet<string>(StringComparer.Ordinal);
            using(var file=File.OpenRead(Path.Combine(ConquerPath,"ini","GameMap.Dat")))
            using(var r=new BinaryReader(file))
            {
                int count=r.ReadInt32();
                if(count<0 || count>65535)throw new InvalidDataException("Invalid map index count.");
                for(int i=0;i<count;i++)
                {
                    int id=unchecked((ushort)r.ReadUInt32()); // legacy conv.u2
                    uint length=r.ReadUInt32();
                    if(length<8 || length>4096)throw new InvalidDataException("Invalid map index path length.");
                    string name=Encoding.ASCII.GetString(DMap.Exact(r,(int)length)).Substring(8);
                    r.ReadUInt32();
                    if(ids.Contains(id)||names.Contains(name))continue;
                    ids.Add(id);names.Add(name);
                    string path=Path.Combine(ConquerPath,"map","smap",id+".smap");
                    try { using(var input=File.OpenRead(path))next.Add(id,DMap.Read(input,id)); }
                    catch(FileNotFoundException){Console.WriteLine("SMap missing: "+id);}
                }
                if(file.ReadByte()!=-1)throw new InvalidDataException("Unexpected trailing map index data.");
            }
            Maps=next;
        }
    }
}
