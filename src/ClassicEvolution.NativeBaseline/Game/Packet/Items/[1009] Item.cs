using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct ItemPacket
    {
        public uint Id;
        private uint _data1;
        public ItemAction Action;
        public uint Timestamp;
        private uint _data2;//20      
        // I've never seen any values being written 24-32 but I could be wrong.         
        //private uint _unknown1;//24
       // private uint _unknown2;//28
       // private uint _unknown3;//32
        //gear goes from 32-76
        public uint Gear1;
        public uint Gear2;
        public uint Gear3;
        public uint Gear4;
        public uint Gear5;
        public uint Gear6;
        public uint Gear7;
        public uint Gear8;
        public uint Gear9;
        public uint Gear15;
        public uint Gear16;
        public uint Gear17;
        public uint Gear18;

        #region Data1

        /// <summary>
        /// Offset [8/0x08]
        /// </summary>
        public uint Data1
        {
            get { return _data1; }
            set { _data1 = value; }
        }

        /// <summary>
        /// Offset [8/0x08]
        /// </summary>
        public ushort Data1Low
        {
            get { return (ushort)Data1; }
            set { Data1 = (uint)((Data1High << 16) | value); }
        }

        /// <summary>
        /// Offset [10/0x0a]
        /// </summary>
        public ushort Data1High
        {
            get { return (ushort)(Data1 >> 16); }
            set { Data1 = (uint)((value << 16) | Data1Low); }
        }

        #endregion

        #region Data2

        public uint Data2
        {
            get { return _data2; }
            set { _data2 = value; }
        }

        public uint TargetId
        {
            get { return Data2; }
            set { Data2 = value; }
        }

        #endregion

        public static bool Create(out ItemPacket packet)
        {
            packet = new ItemPacket();
            packet.Timestamp = (uint)Environment.TickCount;
            return true;
        }

        public static bool Create(uint id, ItemAction action, out ItemPacket packet)
        {
            return Create(id, action, 255, out packet); // should be ITEMPOSITION_NONE = 255
        }

        public static bool Create(uint id, ItemAction action, uint position, out ItemPacket packet)
        {
            packet = new ItemPacket();
            packet.Id = id;
            packet.Data1 = position;
            packet.Action = action;
            packet.Timestamp = (uint)Environment.TickCount;

            return true;
        }

        // Native 5987 ping call 0x6833D4 -> constructor 0x75A011.
        // Only the verified fixed ping shape is supported; no item mutations.
        internal static bool TryCreateNativePingReply(byte[] frame, uint uid, out byte[] reply)
        {
            reply = null;
            if (uid == 0 || frame == null || frame.Length != 100 ||
                BitConverter.ToUInt16(frame, 0) != 92 ||
                BitConverter.ToUInt16(frame, 2) != 1009 ||
                BitConverter.ToUInt32(frame, 8) != uid ||
                BitConverter.ToUInt32(frame, 12) != 0 ||
                BitConverter.ToUInt16(frame, 16) != 27) return false;
            reply = new byte[100];
            Buffer.BlockCopy(frame, 0, reply, 0, 24);
            return true;
        }

        // Only receive-side confirmed, fixed server replies. Ping is already native.
        internal static byte[] EncodeNativeItemReply(byte[] legacy, uint tick)
        {
            if (legacy == null || legacy.Length != 92 ||
                BitConverter.ToUInt16(legacy, 0) != 84 ||
                BitConverter.ToUInt16(legacy, 2) != 1009) return null;
            uint action = BitConverter.ToUInt32(legacy, 12);
            if (action != (uint)ItemAction.Remove && action != (uint)ItemAction.Equip &&
                action != (uint)ItemAction.Unequip && action != (uint)ItemAction.QueryMoneySaved &&
                action != (uint)ItemAction.Durability && action != (uint)ItemAction.DisplayGears &&
                // Booths, receiver 0x75AB4B: item at 8; at 12 the price (22, 29) or the booth (23, 24).
                action != (uint)ItemAction.BoothAdd && action != (uint)ItemAction.BoothAddCP &&
                action != (uint)ItemAction.BoothDelete && action != (uint)ItemAction.BoothBuy &&
                // Forging, receiver 0x75AEAD: at 12 the result, 1 or 0; for Enchant the item at 8 and the HP that came out at 12.
                action != (uint)ItemAction.Improve && action != (uint)ItemAction.Uplev &&
                action != (uint)ItemAction.Enchant && action != (uint)ItemAction.SocketEquipment &&
                // The Confiscator: his number at 8, at 12 the uid of the one who did it, for the hunter the CPs at 28.
                action != RedeemDetained && action != ClaimDetained &&
                action != GemCompose && action != BlessItem) return null;
            bool display = action == (uint)ItemAction.DisplayGears;
            if (display && (BitConverter.ToUInt32(legacy, 4) == 0 || BitConverter.ToUInt32(legacy, 8) > 1)) return null;
            var frame = new byte[100];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)92), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(tick), 0, frame, 4, 4);
            Buffer.BlockCopy(legacy, 4, frame, 8, 8);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)action), 0, frame, 16, 2);
            if (action == RedeemDetained) Buffer.BlockCopy(legacy, 20, frame, 28, 4);
            if (display)
            {
                // Pinned 5987 receiver action 46; legacy accessory order is reversed.
                Buffer.BlockCopy(legacy, 32, frame, 36, 36);
                Buffer.BlockCopy(legacy, 72, frame, 72, 4);
                Buffer.BlockCopy(legacy, 68, frame, 76, 4);
                Buffer.BlockCopy(legacy, 76, frame, 80, 8);
            }
            return frame;
        }

        internal static bool TryDecodeNativeWarehouseMoneyQuery(byte[] frame, out uint npc)
        {
            npc = 0;
            if (frame == null || frame.Length != 100 ||
                BitConverter.ToUInt16(frame, 0) != 92 || BitConverter.ToUInt16(frame, 2) != 1009 ||
                BitConverter.ToUInt32(frame, 12) != 0 ||
                BitConverter.ToUInt32(frame, 16) != (uint)ItemAction.QueryMoneySaved) return false;
            npc = BitConverter.ToUInt32(frame, 8);
            return npc != 0;
        }

        // Requests built by the 5987 client: constructor 0x75A011, and 0x75A08F for the value at 24.
        // Tick 4, id 8, data1 12, 16-bit action 16, zero 18, data2 24: the legacy fields moved by the tick.
        // The Forging window adds the chosen materials (0x759F8B, 0x75A1AE): their number at 24, the items from 88 on.
        internal const uint ForgeBuy = 55;
        internal const uint GemCompose = 39, BlessItem = 40; // not in the original ItemAction list
        internal const uint RedeemDetained = 32, ClaimDetained = 33; // MsgItem.cs 176 of Canyon
        internal static bool TryDecodeNativeRequest(byte[] frame, out ItemPacket request)
        {
            request = new ItemPacket();
            if (frame == null || frame.Length < 100 || (frame.Length & 3) != 0 ||
                BitConverter.ToUInt16(frame, 0) != frame.Length - 8 || BitConverter.ToUInt16(frame, 2) != 1009 ||
                BitConverter.ToUInt16(frame, 18) != 0) return false;
            int extra = (frame.Length - 100) / 4; ushort action = BitConverter.ToUInt16(frame, 16);
            if (extra != 0 && (extra > 40 || BitConverter.ToUInt32(frame, 24) != extra ||
                action != (ushort)ItemAction.SocketEquipment && action != BlessItem)) return false;
            request.Timestamp = BitConverter.ToUInt32(frame, 4);
            request.Id = BitConverter.ToUInt32(frame, 8);
            request.Data1 = BitConverter.ToUInt32(frame, 12);
            request.Action = (ItemAction)BitConverter.ToUInt16(frame, 16);
            request.Data2 = BitConverter.ToUInt32(frame, 24);
            return true;
        }

        internal static uint[] NativeMaterials(byte[] frame)
        {
            var items = new uint[(frame.Length - 100) / 4];
            Buffer.BlockCopy(frame, 88, items, 0, 4 * items.Length);
            return items;
        }


        public static implicit operator ItemPacket(byte* ptr)
        {
            ItemPacket packet = new ItemPacket();
            packet.Id = *((uint*)(ptr + 4));
            packet.Data1 = *((uint*)(ptr + 8));
            packet.Action = *((ItemAction*)(ptr + 12));
            packet.Timestamp = *((SystemTime*)(ptr + 16));
            packet.Data2 = *((uint*)(ptr + 20));
            packet.Gear1 = *((uint*)(ptr + 32));
            packet.Gear2 = *((uint*)(ptr + 36));
            packet.Gear3 = *((uint*)(ptr + 40));
            packet.Gear4 = *((uint*)(ptr + 44));
            packet.Gear5 = *((uint*)(ptr + 48));
            packet.Gear6 = *((uint*)(ptr + 52));
            packet.Gear7 = *((uint*)(ptr + 56));
            packet.Gear8 = *((uint*)(ptr + 60));
            packet.Gear9 = *((uint*)(ptr + 64));            
            packet.Gear16 = *((uint*)(ptr + 68));
            packet.Gear15 = *((uint*)(ptr + 72));
            packet.Gear17 = *((uint*)(ptr + 76));
            packet.Gear18 = *((uint*)(ptr + 80)); 
            return packet;
        }

        public static implicit operator byte[](ItemPacket packet)
        {
            var buffer = new byte[92];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1009);
                *((uint*) (ptr + 4)) = packet.Id;
                *((uint*) (ptr + 8)) = packet.Data1;
                *((ItemAction*) (ptr + 12)) = packet.Action;
                *((uint*) (ptr + 16)) = packet.Timestamp;
                *((uint*) (ptr + 20)) = packet.Data2;//ammount in shops generally
                *((uint*)(ptr + 32)) = packet.Gear1;
                *((uint*)(ptr + 36)) = packet.Gear2;
                *((uint*)(ptr + 40)) = packet.Gear3;
                *((uint*)(ptr + 44)) = packet.Gear4;
                *((uint*)(ptr + 48)) = packet.Gear5;
                *((uint*)(ptr + 52)) = packet.Gear6;
                *((uint*)(ptr + 56)) = packet.Gear7;
                *((uint*)(ptr + 60)) = packet.Gear8;
                *((uint*)(ptr + 64)) = packet.Gear9;
                *((uint*)(ptr + 68)) = packet.Gear16;
                *((uint*)(ptr + 72)) = packet.Gear15;
                *((uint*)(ptr + 76)) = packet.Gear17;
                *((uint*)(ptr + 80)) = packet.Gear18;
            }
            return buffer;
        }
    }
}
