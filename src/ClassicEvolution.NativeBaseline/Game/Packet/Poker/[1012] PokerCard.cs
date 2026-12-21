using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;
namespace Albetros.Game.Packet
{

    public unsafe struct PokerCard
    {
        //vars
        public static implicit operator PokerCard(byte* ptr)
        {
            var packet = new PokerCard();
            return packet;
        }
        public static implicit operator byte[](PokerCard packet)
        {
            var buffer = new byte[32 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1012);
            }
            return buffer;
        }

    }
}
