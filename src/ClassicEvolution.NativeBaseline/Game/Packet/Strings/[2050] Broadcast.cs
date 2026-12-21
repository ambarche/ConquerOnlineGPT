using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe struct Broadcast
    {
        public uint Subtype;
        public uint Unknown;
        public NetStringPacker StringPacker;
        public unsafe static implicit operator Broadcast(byte* ptr)
        {
            Broadcast packet = new Broadcast();
            packet.Subtype = *((uint*)(ptr + 4));
            packet.Unknown = *((uint*)(ptr + 8)); ;
            packet.StringPacker = new NetStringPacker(ptr + 12);
            return packet;
        }
    }
}
