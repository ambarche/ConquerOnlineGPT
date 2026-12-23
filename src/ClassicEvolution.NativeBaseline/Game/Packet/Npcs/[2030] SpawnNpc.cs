using System;
using Albetros.Core;

namespace Albetros.Game.Packet
{
    public unsafe struct SpawnNpc
    {
        public uint UID;
        public uint ID;
        public ushort X;
        public ushort Y;
        public ushort Mesh;
        public uint Flag;
        public NetStringPacker Name;


        public static SpawnNpc Create(Npc who)
        {
            var packet = new SpawnNpc
            {UID = who.UID,
                ID = who.ID,
                X = (ushort)who.X,
             Y = (ushort)who.Y,
                Mesh = who.Mesh,
                Flag = who.Flag,                
            };
           
                packet.Name = new NetStringPacker();
                if (who.Name != null)
                {
                    packet.Name.AddString(who.Name);
                }
            return packet;
        }

        // 5987 MsgNpcInfo: 0x7B3EAD/0x7B3EB8 string start +26;
        // 0x7B410F..0x7B4206 identity +8, secondary ID +12,
        // X/Y +16/+18, mesh +20, NPC type +22.
        // Legacy Flag is a byte on Npc; its upper word (native sort) is zero.
        internal static byte[] EncodeNative(byte[] legacy)
        {
            if (legacy == null || legacy.Length < 33 || legacy.Length > 1020 ||
                BitConverter.ToUInt16(legacy, 0) != legacy.Length - 8 ||
                BitConverter.ToUInt16(legacy, 2) != 2030 ||
                BitConverter.ToUInt32(legacy, 4) == 0 ||
                BitConverter.ToUInt32(legacy, 18) > byte.MaxValue)
                return null;
            int limit = legacy.Length - 8;
            int position = 22;
            int count = legacy[position++];
            if (count > 1) return null;
            for (int i = 0; i < count; i++)
            {
                if (position >= limit) return null;
                int length = legacy[position++];
                if (length > limit - position) return null;
                position += length;
            }
            var frame = new byte[legacy.Length + 4];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)(frame.Length - 8)), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(Environment.TickCount), 0, frame, 4, 4);
            Buffer.BlockCopy(legacy, 4, frame, 8, position - 4);
            // Types 6 (forge) and 7 (gems) opened a window of the old client itself; this client ignores a click on them (0x61B0DE).
            if (frame[22] == 6 || frame[22] == 7) frame[22] = 2;
            return frame;
        }

        public static implicit operator byte[](SpawnNpc packet)
        {
            var buffer = new byte[24 + packet.Name.Length + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2030);
                *((uint*)(ptr + 4)) = packet.UID;
                *((uint*)(ptr + 8)) = packet.ID;
                *((ushort*)(ptr + 12)) = packet.X;
                *((ushort*)(ptr + 14)) = packet.Y;
                *((ushort*)(ptr + 16)) = packet.Mesh;
                *((uint*)(ptr + 18)) = packet.Flag;
                PacketBuilder.AppendNetStringPacker(ptr + 22, packet.Name);
            }
            return buffer;
        }
    }
}
