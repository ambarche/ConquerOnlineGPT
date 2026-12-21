using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet.Items
{
    public unsafe struct Warehouse
    {
        public const byte DisplayWH = 0, AddItem = 1, RemoveItem = 2;
        public uint WarehouseID;
        public byte Action;
        public byte WhTYPE;
        public uint MaxAmount;
        public uint Identifier;
        public List<Structures.ItemInfo> Items;
        public static Warehouse ShowItems(List<Structures.ItemInfo> items, Structures.Warehouse _warehouse, uint _npcID)
        {
            var wh = new Warehouse();
            wh.WarehouseID = _npcID;
            wh.Items = items;
            wh.Action = DisplayWH;
            wh.MaxAmount = 60;
            wh.WhTYPE = 10;
            wh.Items = items;
            return wh;
        }
        // Native warehouse request uses the original UID/action/type offsets,
        // but its fixed body is 80 bytes. Only the normal read-only view is enabled.
        internal static bool TryDecodeNativeView(byte[] frame, out uint npc)
        {
            npc = 0;
            if (frame == null || frame.Length != 88 ||
                BitConverter.ToUInt16(frame, 0) != 80 ||
                BitConverter.ToUInt16(frame, 2) != 1102 ||
                frame[8] != DisplayWH || frame[9] != 10 ||
                BitConverter.ToUInt32(frame, 16) != 0) return false;
            npc = BitConverter.ToUInt32(frame, 4);
            return npc != 0;
        }

        // Client display receiver 0x7BD8E9 uses ushort count at +20,
        // records at +24, stride 56. Shared item setters match MsgItemInfo.
        // Use the existing ItemInfo serializer as the source of domain values.
        internal static byte[] EncodeNativeList(uint npc, IList<byte[]> items)
        {
            if (npc == 0 || items == null || items.Count > 10) return null;
            int body = 24 + Math.Max(1, items.Count) * 56;
            var frame = new byte[body + 8];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)body), 0, frame, 0, 2);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)1102), 0, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(npc), 0, frame, 4, 4);
            frame[9] = 10;
            Buffer.BlockCopy(BitConverter.GetBytes(60u), 0, frame, 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)items.Count), 0, frame, 20, 2);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || item.Length != 76 ||
                    BitConverter.ToUInt16(item, 0) != 68 || BitConverter.ToUInt16(item, 2) != 1008 ||
                    BitConverter.ToUInt32(item, 4) == 0 || BitConverter.ToUInt32(item, 8) == 0 ||
                    BitConverter.ToUInt32(item, 40) > ushort.MaxValue) return null;
                int pos = 24 + i * 56;
                Buffer.BlockCopy(item, 4, frame, pos, 8);
                Buffer.BlockCopy(item, 17, frame, pos + 8, 1);
                Buffer.BlockCopy(item, 24, frame, pos + 9, 2);
                Buffer.BlockCopy(item, 28, frame, pos + 12, 4);
                Buffer.BlockCopy(item, 33, frame, pos + 17, 4);
                Buffer.BlockCopy(item, 40, frame, pos + 22, 2);
                Buffer.BlockCopy(item, 44, frame, pos + 24, 3);
                frame[pos + 27] = item[48];
                Buffer.BlockCopy(item, 20, frame, pos + 28, 4);
                Buffer.BlockCopy(item, 52, frame, pos + 32, 12);
                Buffer.BlockCopy(item, 64, frame, pos + 48, 2);
                Buffer.BlockCopy(item, 12, frame, pos + 50, 4);
            }
            return frame;
        }


        internal static byte[] EncodeNativeMutationAck(uint npc, uint uid, bool deposit, byte[] legacyItem)
        {
            if (npc == 0 || uid == 0) return null;
            byte[] frame;
            if (deposit)
            {
                if (legacyItem == null || legacyItem.Length != 76 ||
                    BitConverter.ToUInt32(legacyItem, 4) != uid) return null;
                frame = EncodeNativeList(npc, new[] { legacyItem });
            }
            else
            {
                if (legacyItem != null) return null;
                frame = EncodeNativeList(npc, new byte[0][]);
            }
            if (frame == null) return null;
            frame[8] = deposit ? AddItem : RemoveItem;
            Buffer.BlockCopy(BitConverter.GetBytes(uid), 0, frame, 16, 4);
            return frame;
        }


        internal static bool TryDecodeNativeMove(byte[] frame, out uint npc, out uint uid, out bool deposit)
        {
            npc = uid = 0;
            deposit = false;
            if (frame == null || frame.Length != 88 ||
                BitConverter.ToUInt16(frame, 0) != 80 || BitConverter.ToUInt16(frame, 2) != 1102 ||
                (frame[8] != AddItem && frame[8] != RemoveItem) || frame[9] != 10 ||
                BitConverter.ToUInt16(frame, 10) != 0) return false;
            npc = BitConverter.ToUInt32(frame, 4);
            uid = BitConverter.ToUInt32(frame, 16);
            deposit = frame[8] == AddItem;
            return npc != 0 && uid != 0;
        }


        public static implicit operator Warehouse(byte* ptr)
        {
            Warehouse packet = new Warehouse();
            packet.WarehouseID = *((uint*)(ptr + 4));
            packet.Action = *((byte*)(ptr + 8));
            packet.WhTYPE = *((byte*)(ptr + 9));
            packet.MaxAmount = *((byte*)(ptr + 12));
            packet.Identifier = *((uint*)(ptr + 16));
            return packet;
        }        
        public static implicit operator byte[](Warehouse packet)
        {
            var buffer = new byte[32 + (52 * packet.Items.Count) + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1102);
                *((uint*)(ptr + 4)) = packet.WarehouseID;
                *((byte*)(ptr + 8)) = packet.Action;
                *((byte*)(ptr + 9)) = packet.WhTYPE;
                *((uint*)(ptr + 12)) = 60;
                *((uint*)(ptr + 16)) = packet.Identifier;
                *((byte*)(ptr + 20)) = (byte)packet.Items.Count;
                int loop = 0;
                if (packet.Items.Count > 0 && packet.Items != null)
                    foreach (Structures.ItemInfo item in packet.Items)
                    {
                        if (loop >= 19)
                            break;
                        int offset = 24 + (loop * 52);
                        *((uint*)(ptr + offset)) = item.UniqueID; offset += 4;
                        *((uint*)(ptr + offset)) = item.StaticID; offset += 4;
                        offset++;
                        *((byte*)(ptr + offset)) = item.Gem1; offset++;
                        *((byte*)(ptr + offset)) = item.Gem2; offset++;
                        offset += 6;//unknown info... Dura?                        
                        *((byte*)(ptr + offset)) = item.Plus; offset++;
                        *((byte*)(ptr + offset)) = item.Bless; offset++;
                        if (item.Free)
                            *((byte*)(ptr + offset)) = 1;
                        offset++;
                        *((byte*)(ptr + offset)) = item.Enchant; offset++;
                        offset++;
                        offset += 2;
                        if (item.Suspicious)
                            *((byte*)(ptr + offset)) = 1;
                        offset += 2;
                        if (item.Locked)
                            *((byte*)(ptr + offset)) = 1;
                        offset++;
                        *((byte*)(ptr + offset)) = item.Color;
                        offset++;
                        *((uint*)(ptr + offset)) = item.SocketProgress;
                        offset += 4;
                        loop++;
                    }
            }
            return buffer;
        }   
    }
}
