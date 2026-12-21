using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe struct ViewItem
    {
        public uint TargetID;
        public uint Price;
        public uint Unknown2;
        public uint Unknown3;
        public ushort Unknown4;
        public byte Unknown5;
        public ushort ViewType;
        public Structures.ItemInfo Item;

        public static ViewItem Create(uint owner, Structures.ItemInfo item)
        {
            var packet = new ViewItem();
            packet.TargetID = owner;
            packet.Item = item;
            packet.Price = packet.Unknown2 = packet.Unknown3 = 0;
            packet.Unknown4 = 0;
            packet.Unknown5 = 0;
            packet.ViewType = 4;//I assume this is a subtype
            return packet;
        }
        public static implicit operator byte[](ViewItem packet)
        {
            var buffer = new byte[84 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1108);
                *((uint*)(ptr + 4)) = packet.Item.UniqueID;
                *((uint*)(ptr + 8)) = packet.TargetID;
                *((uint*)(ptr + 12)) = packet.Price;
                *((uint*)(ptr + 16)) = packet.Item.StaticID;
                *((ushort*)(ptr + 20)) = packet.Item.CurrentDura;
                *((ushort*)(ptr + 22)) = packet.Item.MaximumDura;
                *((ushort*)(ptr + 24)) = packet.ViewType;
                *((ushort*)(ptr + 26)) = packet.Item.Location;
                *((uint*)(ptr + 28)) = packet.Unknown2;
                *((byte*)(ptr + 32)) = packet.Item.Gem1;
                *((byte*)(ptr + 33)) = packet.Item.Gem2;
                *((uint*)(ptr + 34)) = packet.Unknown3;
                *((ushort*)(ptr + 38)) = packet.Unknown4;
                *((byte*)(ptr + 40)) = packet.Unknown5;
                *((byte*)(ptr + 41)) = packet.Item.Plus;
                *((byte*)(ptr + 42)) = packet.Item.Bless;
                if (packet.Item.Free)
                    *((byte*)(ptr + 43)) = 1;
                *((byte*)(ptr + 44)) = packet.Item.Enchant;
                if (packet.Item.Suspicious)
                    *((byte*)(ptr + 53)) = 1;
                *((byte*)(ptr + 56)) = packet.Item.Color;
                *((uint*)(ptr + 60)) = packet.Item.Composition;
            }
            return buffer;
        }
    }
}
