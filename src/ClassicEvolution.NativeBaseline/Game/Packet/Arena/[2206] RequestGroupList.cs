using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe class GroupList
    {
        //VARIABLES
        public ushort PageID;
        public static GroupList Create()
        {
            var packet = new GroupList();
            return packet;
        }
        public static implicit operator GroupList(byte* ptr)
        {
            var packet = new GroupList();
            return packet;
        }
        public static implicit operator byte[](GroupList packet)
        {
            var buffer = new byte[56 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2206);
            }
            return buffer;
        }

    }
}
