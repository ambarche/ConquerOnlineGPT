using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe class SteedVigor
    {
        public uint Type;
        public uint Amount;
        public uint Unknown1;
        public uint Unknown2;
        public uint Unknown3;
        public uint Unknown4;
        public uint Unknown5;
        public uint Unknown6;
        public uint Unknown7;

        public static SteedVigor Create(uint amount)
        {
            var packet = new SteedVigor();
            packet.Type = 2;
            packet.Amount = amount;
            return packet;
        }
        public static implicit operator SteedVigor(byte* ptr)
        {
            var packet = new SteedVigor();
            packet.Type = *((uint*)(ptr + 4));
            packet.Amount = *((uint*)(ptr + 8));
            packet.Unknown1 = *((uint*)(ptr + 12));
            packet.Unknown2 = *((uint*)(ptr + 16));
            packet.Unknown3 = *((uint*)(ptr + 20));
            packet.Unknown4 = *((uint*)(ptr + 24));
            packet.Unknown5 = *((uint*)(ptr + 28));
            packet.Unknown6 = *((uint*)(ptr + 32));
            packet.Unknown7 = *((uint*)(ptr + 36));
            return packet;
        }
        public static implicit operator byte[](SteedVigor packet)
        {
            var buffer = new byte[36 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1033);
                *((uint*)(ptr + 4)) = packet.Type;
                *((uint*)(ptr + 8)) = packet.Amount;
                *((uint*)(ptr + 12)) = packet.Unknown1;
                *((uint*)(ptr + 16)) = packet.Unknown2;
                *((uint*)(ptr + 20)) = packet.Unknown3;
                *((uint*)(ptr + 24)) = packet.Unknown4;
                *((uint*)(ptr + 28)) = packet.Unknown5;
                *((uint*)(ptr + 32)) = packet.Unknown6;
                *((uint*)(ptr + 36)) = packet.Unknown7;

            }
            return buffer;
        }

    }
}
