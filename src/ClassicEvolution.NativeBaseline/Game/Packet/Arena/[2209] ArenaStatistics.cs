using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe class ArenaStatistics
    {
        public Player Opponent = null;
        public bool AcceptBox = false;
        public const uint NotSignedUp = 0,
                            WaitingForOpponent = 1,
                            WaitingInactive = 2;
        public uint Rank;
        public uint Unknown1;
        public uint Status;
        public uint ActivityPoints;
        public byte WinsToday;
        public byte LossesToday;
        public uint WinsTotal;
        public uint LossesTotal;
        public uint WinsSeason;
        public uint LossesSeason;
        public uint TotalHonor;
        public uint CurrentHonor;
        public int ArenaPoints;
        public static implicit operator byte[](ArenaStatistics packet)
        {
            var buffer = new byte[52 + 8];
            fixed (byte* ptr = buffer)
            {
                 PacketBuilder.AppendHeader(ptr, buffer.Length, 2209);
                  *((uint*)(ptr + 4)) = packet.Rank;
                  *((uint*)(ptr + 8)) = packet.Unknown1;
                  *((uint*)(ptr + 12)) = packet.Status;
                  *((uint*)(ptr + 16)) = packet.WinsTotal;
                  *((uint*)(ptr + 20)) = packet.LossesTotal;
                  *((uint*)(ptr + 24)) = packet.WinsToday;
                  *((uint*)(ptr + 28)) = packet.LossesToday;
                  *((uint*)(ptr + 32)) = packet.TotalHonor;
                  *((uint*)(ptr + 36)) = packet.CurrentHonor;
                  *((int*)(ptr + 40)) = packet.ArenaPoints;
                  *((uint*)(ptr + 44)) = packet.WinsSeason;
                  *((uint*)(ptr + 48)) = packet.LossesSeason;
                  
            }
            return buffer;
        }
    }
}
