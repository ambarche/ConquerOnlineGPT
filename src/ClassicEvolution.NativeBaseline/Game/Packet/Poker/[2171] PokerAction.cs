using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public enum PokerActionType : uint
    {
        JoinTable = 0,
        LeaveTable = 1,
        Watch = 4,
    }
    public unsafe struct PokerAction
    {
        public PokerActionType ActionType;
        public uint TargetID;
        public uint Sender;
        public uint SeatID;

        public static PokerAction Create()
        {
            var packet = new PokerAction();
            return packet;
        }
        public static implicit operator PokerAction(byte* ptr)
        {
            var packet = new PokerAction();
            packet.ActionType = (PokerActionType)(*((uint*)(ptr + 4)));
            packet.TargetID = *((uint*)(ptr + 8));
            packet.Sender = *((uint*)(ptr + 12));
            packet.SeatID = *((uint*)(ptr + 16));
            return packet;
        }
        public static implicit operator byte[](PokerAction packet)
        {
            var buffer = new byte[20 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2171);
                *((uint*)(ptr + 4)) = (uint)packet.ActionType;
                *((uint*)(ptr + 8)) = packet.TargetID;
                *((uint*)(ptr + 12)) = packet.Sender;
                *((uint*)(ptr + 16)) = packet.SeatID;
            }
            return buffer;
        }

    }
}
