using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct TradePacket
    {
        /// <summary>
        /// 4
        /// </summary>
        public uint Target;
        /// <summary>
        /// 8
        /// </summary>
        public TradeType Subtype;
        // client5987-packets.md: the action is 16 bits. The footer starts at 12.
        internal static int NativeAction(byte[] frame)
        {
            if (frame == null || frame.Length != 20 || BitConverter.ToUInt16(frame, 0) != 12 ||
                BitConverter.ToUInt16(frame, 2) != 1056) return -1;
            return BitConverter.ToUInt16(frame, 8);
        }
        /// <summary>
        /// 12
        /// </summary>
        public uint Unknown1;
        public ushort Unknown1Low
        {
            get { return (ushort)Unknown1; }
            set { Unknown1 = (uint)((Unknown1High << 16) | value); }
        }

        public ushort Unknown1High
        {
            get { return (ushort)(Unknown1 >> 16); }
            set { Unknown1 = (uint)((value << 16) | Unknown1Low); }
        }

        public static implicit operator TradePacket(byte* ptr)
        {
            TradePacket packet = new TradePacket();
            packet.Target = *((uint*)(ptr + 4));
            packet.Subtype = (TradeType)(*((uint*)(ptr + 8)));
            packet.Unknown1 = *((uint*)(ptr + 12));
            return packet;
        }

        public static implicit operator byte[](TradePacket packet)
        {
            var buffer = new byte[20];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1056);
                *((uint*)(ptr + 4)) = packet.Target;
                *((uint*)(ptr + 8)) = (uint)packet.Subtype;
                *((uint*)(ptr + 12)) = packet.Unknown1;                 
            }
            return buffer;
        }
    }
}
