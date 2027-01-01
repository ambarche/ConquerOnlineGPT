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
        public uint DisplayType;


        public static GroundItem Create(Albetros.Game.GroundItem item, ushort droptype)
        {
            var packet = new GroundItem();
            packet.UID = item.UID;
            packet.ID = item.TrapLook != 0 ? item.TrapLook : item.Information.StaticID;
            if (item.TrapLook == 0 && droptype == 1 && item.MoneyValue == 0)
                packet.DisplayType = item.Information.GroundSoul;
            packet.X = item.X;
            packet.Y = item.Y;
            packet.Unknown1 = (ushort)(item.TrapLook != 0 ? 0 : 3);
            packet.DropType = item.TrapLook != 0 ? (ushort)(droptype == 2 ? 12 : 11) : droptype;
            return packet;
        }
        // Traps (Canyon MsgMapItem SynchroTrap 11, DropTrap 12): the receiver at 0x7B54D9 has 11 at 0x7B5866, which takes the uid
        // at 8, the look at 12 and the place at 16 and 18, and 12 at 0x7B582B, which removes the uid.
        // 5987 layout (client receiver 0x7B54D9, builder 0x7B52BA): the legacy fields moved by a 4-byte tick,
        // and an 8-bit action at 22. The remaining bytes stay zero.
        internal static byte[] EncodeNative(byte[] legacy, uint tick)
        {
            if (legacy == null || legacy.Length != 32 || BitConverter.ToUInt16(legacy, 0) != 24 ||
                BitConverter.ToUInt16(legacy, 2) != 1101 || BitConverter.ToUInt32(legacy, 4) == 0 ||
                (legacy[18] < 1 || legacy[18] > 3) && legacy[18] != 11 && legacy[18] != 12 || legacy[19] != 0) return null;
            var frame = new byte[40];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)32), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(tick), 0, frame, 4, 4);
            Buffer.BlockCopy(legacy, 4, frame, 8, 14);
            frame[22] = legacy[18];
            // Show at 0x7B55C3 passes +12 and +23 separately. At 0x814193
            // the client uses the latter for +2C (name), falling back to +12.
            if (frame[22] == 1) Buffer.BlockCopy(legacy, 20, frame, 23, 4);
            return frame;
        }

        // The client sends action 3 to pick up. The value at 12 is its own check, not an item type.
        internal static bool TryDecodeNativePickup(byte[] frame, out uint uid)
        {
            uid = 0;
            if (frame == null || frame.Length != 40 || BitConverter.ToUInt16(frame, 0) != 32 ||
                BitConverter.ToUInt16(frame, 2) != 1101 || frame[22] != 3) return false;
            uid = BitConverter.ToUInt32(frame, 8);
            return uid != 0;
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
            packet.DisplayType = *((uint*)(ptr + 20));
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
                *((uint*)(ptr + 20)) = packet.DisplayType;
            }
            return buffer;
        }
    }
}
