using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe struct RequestNpc
    {
        public uint NpcID;
        public uint Unknown1;
        public uint Unknown2;
        // Pinned 5987 normal click constructor 0x79E7C1 and caller 0x792BE2.
        internal static bool TryDecodeNativeOpen(byte[] frame, out uint uid)
        {
            uid = 0;
            if (frame == null || frame.Length != 28 ||
                BitConverter.ToUInt16(frame, 0) != 20 || BitConverter.ToUInt16(frame, 2) != 2031 ||
                BitConverter.ToUInt32(frame, 12) != 0 || BitConverter.ToUInt16(frame, 16) != 0 ||
                BitConverter.ToUInt16(frame, 18) != 0) return false;
            uid = BitConverter.ToUInt32(frame, 8);
            return uid != 0;
        }


        public static implicit operator RequestNpc(byte* ptr)
        {
            var packet = new RequestNpc();
            packet.NpcID = *((uint*)(ptr + 4));
            packet.Unknown1 = *((uint*)(ptr + 8));
            packet.Unknown2 = *((uint*)(ptr + 12));
            return packet;
        }        
    }
}
