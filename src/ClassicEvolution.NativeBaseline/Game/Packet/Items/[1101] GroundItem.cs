using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct GroundItem
    {
        public uint UID;
        public uint ID;
        public ushort X;
        public ushort Y;
        public ushort Unknown1;
        public ushort DropType;


        public static GroundItem Create(Albetros.Game.GroundItem item, ushort droptype)
        {
            var packet = new GroundItem();
            packet.UID = item.UID;
            packet.ID = item.Information.StaticID;
            packet.X = item.X;
            packet.Y = item.Y;
            packet.Unknown1 = 3;
            packet.DropType = droptype;
            return packet;
        }
        public static implicit operator GroundItem(byte* ptr)
        {
            GroundItem packet = new GroundItem();
            packet.UID = *((uint*)(ptr + 4));
            packet.ID = *((uint*)(ptr + 8));
            packet.X = *((ushort*)(ptr + 12));
            packet.Y = *((ushort*)(ptr + 14));
            packet.Unknown1 = *((ushort*)(ptr + 16));
            packet.DropType = *((ushort*)(ptr + 18));
            return packet;
        }


        public static implicit operator byte[](GroundItem packet)
        {
            var buffer = new byte[32];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1101);
                *((uint*)(ptr + 4)) = packet.UID;
                *((uint*)(ptr + 8)) = packet.ID;
                *((ushort*)(ptr + 12)) = packet.X;
                *((ushort*)(ptr + 14)) = packet.Y;
                *((ushort*)(ptr + 16)) = packet.Unknown1;
                *((ushort*)(ptr + 18)) = packet.DropType;
            }
            return buffer;
        }
    }
}
