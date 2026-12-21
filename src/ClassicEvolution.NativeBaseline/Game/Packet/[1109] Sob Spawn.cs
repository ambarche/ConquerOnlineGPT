using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe struct SpawnSob
    {
        public uint UID;
        public uint MaxHealth;
        public uint Health;
        public ushort X;
        public ushort Y;
        public ushort Mesh;
        public ushort Flag;
        public ushort Type;
        public string Name;

        public static SpawnSob Create(SOB who)
        {
            SpawnSob obj = new SpawnSob();
            obj.UID = who.UID;
            obj.MaxHealth = who.MaxHealth;
            obj.Health = who.Health;
            obj.X = who.X;
            obj.Y = who.Y;
            obj.Mesh = who.Mesh;
            obj.Flag = who.Flag;
            obj.Type = 17;
            obj.Name = who.Name;
            return obj;
        }
        public static implicit operator byte[](SpawnSob packet)
        {
            int len = 32 + 8;
            if (packet.Name != "NONE")
                len += packet.Name.Length;
            var buffer = new byte[len];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1109);
                *((uint*)(ptr + 4)) = packet.UID;
                *((uint*)(ptr + 12)) = packet.MaxHealth;
                *((uint*)(ptr + 16)) = packet.Health;
                *((ushort*)(ptr + 20)) = packet.X;
                *((ushort*)(ptr + 22)) = packet.Y;
                *((ushort*)(ptr + 24)) = packet.Mesh;
                *((ushort*)(ptr + 26)) = packet.Flag;
                *((ushort*)(ptr + 28)) = packet.Type;
                if (packet.Name != "NONE")
                {
                    *((byte*)(ptr + 30)) = 1;
                    Packets.WriteString(packet.Name, 32, buffer);
                    *((byte*)(ptr + 31)) = (byte)packet.Name.Length;
                }
            }
            return buffer;
        } 
    }
}
