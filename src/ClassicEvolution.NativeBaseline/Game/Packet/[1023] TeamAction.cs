using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct TeamAction
    {
        /// <summary>
        /// 4
        /// </summary>
        public uint Target;
        /// <summary>
        /// 8
        /// </summary>
        public TeamActionID Subtype;
        public static implicit operator TeamAction(byte* ptr)
        {
            TeamAction packet = new TeamAction();
            packet.Subtype = (TeamActionID)(*((ushort*)(ptr + 4))); // the 5987 client writes only these two bytes (0x7945D5)
            packet.Target = *((uint*)(ptr + 8));
            return packet;
        }

        public static implicit operator byte[](TeamAction packet)
        {
            var buffer = new byte[20];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1023);
                *((uint*)(ptr + 4)) = (uint)packet.Subtype;     
                *((uint*)(ptr + 8)) = packet.Target;          
            }
            return buffer;
        }
    }
}
