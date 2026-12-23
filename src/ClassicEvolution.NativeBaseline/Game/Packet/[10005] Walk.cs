using System;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct WalkPacket
    {
        public uint Direction;
        public uint Id;
        public MoveMode Mode;
        public uint Timestamp;
        public uint Unknown1;

        public static WalkPacket Create(uint id, uint direction, MoveMode mode)
        {
            var packet = new WalkPacket();
            packet.Direction = direction;
            packet.Id = id;
            packet.Mode = mode;
            packet.Timestamp = (uint)Environment.TickCount;
            return packet;
        }

        // Pinned 5987 constructors 0x7B5936 / 0x7B5984: body 24,
        // direction and mode are bytes, identity is at +8.
        internal static bool TryDecodeNativeWalk(byte[] frame, uint uid, out WalkPacket result)
        {
            result = new WalkPacket();
            if (uid == 0 || frame == null || frame.Length != 32 ||
                BitConverter.ToUInt16(frame, 0) != 24 ||
                BitConverter.ToUInt16(frame, 2) != 10005 ||
                BitConverter.ToUInt32(frame, 8) != uid ||
                frame[12] > 1 && frame[12] != (byte)MoveMode.Mount) return false;
            // Pinned 5987 receiver 0x7B5A6B and 0x7B5B52 normalize unsigned direction modulo 8, and modulo 24 on a horse
            // (mode 9, 0x7B5B4C and 0x7B5B9A); the sender adds a random multiple (0x693C63, 0x693D73).
            result = Create(uid, (uint)(frame[12] == (byte)MoveMode.Mount ? frame[4] % 24 : frame[4] & 7), (MoveMode)frame[12]);
            return true;
        }

        // The 24 double steps of a horse in the 5987 client, 0x958D18 and 0x958CB8. From the eighth on they are not those of 2011.
        internal static readonly sbyte[] MountX = { 0, -2, -2, -2, 0, 2, 2, 2, -1, -2, -2, -1, 1, 2, 2, 1, -1, -2, -2, -1, 1, 2, 2, 1 };
        internal static readonly sbyte[] MountY = { 2, 2, 0, -2, -2, -2, 0, 2, 2, 1, -1, -2, -2, -1, 1, 2, 2, 1, -1, -2, -2, -1, 1, 2 };

        public static implicit operator WalkPacket(byte* ptr)
        {
            var packet = new WalkPacket();
            packet.Direction = *((uint*) (ptr + 4));
            packet.Id = *((uint*) (ptr + 8));
            packet.Mode = *((MoveMode*) (ptr + 12));
            packet.Timestamp = *((SystemTime*) (ptr + 16));
            packet.Unknown1 = *((uint*) (ptr + 20));
            return packet;
        }

        public static implicit operator byte[](WalkPacket packet)
        {
            var buffer = new byte[24 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 10005);
                *((uint*) (ptr + 4)) = packet.Direction;
                *((uint*) (ptr + 8)) = packet.Id;
                *((MoveMode*) (ptr + 12)) = packet.Mode;
                *((uint*) (ptr + 16)) = packet.Timestamp;
                *((uint*) (ptr + 20)) = packet.Unknown1;
            }
            return buffer;
        }
    }
}
