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
        // 5987 MsgNpcInfoEx, file offsets in Conquer.exe (SHA256 2108607E): 0x3D043D..0x3D0452 gives the string list
        // packet + 36; 0x3D062A..0x3D0DD8 reads identity +4, owner +8, most health +12, health +16, X/Y +20/+22,
        // look +24, type +26. Only the list moved, the old one stood at +30.
        internal static byte[] EncodeNative(byte[] legacy)
        {
            const int oldList = 30, newList = 36;
            if (legacy == null || legacy.Length < oldList + 1 + 8 ||
                BitConverter.ToUInt16(legacy, 0) != legacy.Length - 8 ||
                BitConverter.ToUInt16(legacy, 2) != 1109 || legacy[oldList] > 1) return null;
            int list = 1;
            if (legacy[oldList] == 1)
            {
                list = 2 + legacy[oldList + 1];
                if (oldList + list > legacy.Length - 8) return null;
            }
            var frame = new byte[newList + list + 8];
            Buffer.BlockCopy(legacy, 0, frame, 0, oldList);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)(frame.Length - 8)), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, oldList, frame, newList, list);
            return frame;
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
