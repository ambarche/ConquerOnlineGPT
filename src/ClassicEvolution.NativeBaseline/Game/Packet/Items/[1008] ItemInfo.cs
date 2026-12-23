using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe struct ItemInfoPacket
    {
        public uint UniqueID;//4
        public uint StaticID;//8
        public ushort CurrentDura;//12
        public ushort MaximumDura;//14
        public ushort CreationType;//16
        public ushort Location;//18
        /// <summary>
        /// 20-24
        /// </summary>
        public uint SocketProgress;//Tali Sockets and Steed Colors
        public byte Gem1;//24
        public byte Gem2;//25
        public ushort Unknown2;//26
        /// <summary>
        /// 28
        /// </summary>    
        public ushort RebornEffect;//not tested
        public ushort Unknown3;//30
        public byte Unknown4;//32
        public byte Plus;//33
        public byte Bless;//34
        public byte Free;//35
        public byte Enchant;//36
        public ushort Unknown5;//37
        public byte Unknown6;//39
        public uint GreenText;//40
        public bool Suspicious;//44
        public byte Locked;//46
       // private byte unknown7;//47
        public byte Color;//48//is color actually stored as uint?... cause sick of writing 3 bytes
       // private byte unknown8;//49
        //private ushort unknown9;//50
        public uint Composition;//52
        public uint INS;//56
        public uint LockedTime;//60
        public ushort Amount;//64 

        public static ItemInfoPacket Create(Structures.ItemInfo item, ushort createType)
        {
            var packet = new ItemInfoPacket();
            packet.UniqueID = item.UniqueID;
            packet.StaticID = item.StaticID;
            packet.CurrentDura = item.CurrentDura;
            packet.MaximumDura = item.MaximumDura;
            packet.CreationType = createType;
            packet.Location = item.Location;
            packet.SocketProgress = item.SocketProgress;
            packet.Gem1 = item.Gem1;
            packet.Gem2 = item.Gem2;
            packet.Unknown2 = 0;
            packet.RebornEffect = item.RebornEffect;
            packet.Plus = item.Plus;
            packet.Bless = item.Bless;
            packet.Free = (byte) (item.Free ? 1 : 0);
            packet.Enchant = item.Enchant;
            packet.GreenText = item.GreenText;
            packet.Suspicious = item.Suspicious;
            packet.Locked = (byte) (item.Locked ? 1 : 0);
            packet.Color = item.Color;
            packet.Composition = item.Composition;
            packet.INS = item.INS;
            packet.LockedTime = item.LockedTime;
            packet.Amount = item.Amount;
            return packet;
        }

        // 5987 receives the existing prefix, two 32-bit values at +60/+64,
        // stack quantity at +68 and an optional notification selector at +70.
        // The unsupported second value and notification selector remain zero.
        // Kind 9 (0x7D6443 in the table at 0x7D6C83) only shows the details; it is the answer to 1009 action 52, as in Canyon.
        internal const ushort Details = 9;
        internal static byte[] EncodeNativeItem(byte[] legacy)
        {
            if (legacy == null || legacy.Length != 76 ||
                BitConverter.ToUInt16(legacy, 0) != 68 ||
                BitConverter.ToUInt16(legacy, 2) != 1008 ||
                BitConverter.ToUInt32(legacy, 4) == 0 ||
                BitConverter.ToUInt32(legacy, 8) == 0 ||
                BitConverter.ToUInt16(legacy, 16) < 1 ||
                BitConverter.ToUInt16(legacy, 16) > 3 && BitConverter.ToUInt16(legacy, 16) != Details ||
                BitConverter.ToUInt16(legacy, 18) > byte.MaxValue) return null;
            var frame = new byte[80];
            Buffer.BlockCopy(legacy, 0, frame, 0, 64);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)72), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, 64, frame, 68, 2);
            return frame;
        }


        public static implicit operator byte[](ItemInfoPacket packet)
        {
            var buffer = new byte[68 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1008);
                *((uint*) (ptr + 4)) = packet.UniqueID;
                *((uint*) (ptr + 8)) = packet.StaticID;
                *((ushort*) (ptr + 12)) = packet.CurrentDura;
                *((ushort*) (ptr + 14)) = packet.MaximumDura;
                *((ushort*) (ptr + 16)) = packet.CreationType;
                *((ushort*) (ptr + 18)) = packet.Location;
                *((uint*) (ptr + 20)) = packet.SocketProgress;
                *((byte*) (ptr + 24)) = packet.Gem1;
                *((byte*) (ptr + 25)) = packet.Gem2;
                *((ushort*) (ptr + 26)) = packet.Unknown2;
                *((ushort*) (ptr + 28)) = packet.RebornEffect;
                *((byte*) (ptr + 33)) = packet.Plus;
                *((byte*) (ptr + 34)) = packet.Bless;
                *((byte*) (ptr + 35)) = packet.Free;
                *((byte*) (ptr + 36)) = packet.Enchant;
                *((uint*) (ptr + 40)) = packet.GreenText;
                if(packet.Suspicious)
                    *((ushort*) (ptr + 44)) = 1;
                *((byte*) (ptr + 46)) = packet.Locked;
                *((byte*) (ptr + 48)) = packet.Color;
                *((uint*) (ptr + 52)) = packet.Composition;
                *((uint*) (ptr + 56)) = packet.INS;
                *((uint*) (ptr + 60)) = packet.LockedTime;
                *((ushort*) (ptr + 64)) = packet.Amount;
            }
            return buffer;
        }
    }
}
