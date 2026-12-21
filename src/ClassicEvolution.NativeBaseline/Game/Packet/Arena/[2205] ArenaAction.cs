using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public struct PlayerStatistic
    {
        public uint EntityID;
        public uint Class;
        public int ArenaPoints;
        public uint Level;
        public uint Rank;
        public string Name;
        public uint Unknown1;
        public static implicit operator PlayerStatistic(Player user)
        {
            var packet = new PlayerStatistic();
            packet.EntityID = user.UID;
            packet.Class = user.Profession;
            packet.ArenaPoints = user.ArenaStats.ArenaPoints;
            packet.Level = user.Level;
            packet.Rank = user.ArenaStats.Rank;
            packet.Name = user.Name;
            packet.Unknown1 = 1;
            return packet;
        }
    }
    public unsafe class ArenaAction
    {      
        
            public const uint ArenaIconOn = 0,
                                ArenaIconOff = 1,
                                StartCountDown = 2,
                                OpponentGaveUp = 4,
                                Match = 6,
                                YouAreKicked = 7,
                                StartTheFight = 8,
                                Dialog = 9;
        
            public const uint Lose = 0,
                                Win = 1,
                                MatchOff = 0,
                                MatchOn = 5;
        
        //VARIABLES
        public uint DialogID;
        public uint OptionID;
        public PlayerStatistic Stat;
        public static ArenaAction Create(uint Dialog, uint Option, Player user)
        {
            var packet = new ArenaAction();
            packet.DialogID = Dialog;
            packet.OptionID = Option;
            packet.Stat = user;
            return packet;
        }
        public static implicit operator ArenaAction(byte[] data)
        {
            var packet = new ArenaAction();
            packet.Stat = new PlayerStatistic();
            packet.DialogID = Packets.ReadUInt32(data, 4);
            packet.OptionID = Packets.ReadUInt32(data, 8);
            packet.Stat.EntityID = Packets.ReadUInt32(data, 12);
            packet.Stat.Name = Packets.ReadString(data, 16, 16);
            packet.Stat.Rank = Packets.ReadUInt32(data, 32);
            packet.Stat.Class = Packets.ReadUInt32(data, 36);
            packet.Stat.ArenaPoints = BitConverter.ToInt32(data, 44);
            packet.Stat.Level = Packets.ReadUInt32(data, 48);
            return packet;
        }
        public static implicit operator byte[](ArenaAction packet)
        {
            var buffer = new byte[56 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2205);
                *((uint*)(ptr + 4)) = packet.DialogID;
                *((uint*)(ptr + 8)) = packet.OptionID;
                *((uint*)(ptr + 12)) = packet.Stat.EntityID;
                if (packet.Stat.Name != null)
                    Packets.WriteString(packet.Stat.Name, 16, buffer);
                *((uint*)(ptr + 32)) = packet.Stat.Rank;
                *((uint*)(ptr + 36)) = packet.Stat.Class;
                *((uint*)(ptr + 40)) = packet.Stat.Unknown1;
                *((int*)(ptr + 44)) = packet.Stat.ArenaPoints;
                *((uint*)(ptr + 48)) = packet.Stat.Level;

            }
            return buffer;
        }

    }
}
