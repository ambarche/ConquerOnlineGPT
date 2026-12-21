using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;
using Albetros.Core;

namespace Albetros.Game.Packet
{
    public struct GuildMemberInfo
    {
        public const int SIZE = 48;

        public string Name;
        public uint Unknown16;
        public uint Unknown20;
        public uint Level;
        public GuildRank Rank;
        public ushort Unknown30;
        public uint Unknown32;
        public int Donation;
        public bool IsOnline;
        public uint Unknown44;

        public unsafe GuildMemberInfo(byte* ptr)
        {
            Name = new string((sbyte*)ptr, 0, 16, Encoding.Default);
            Unknown16 = *((uint*)(ptr + 16));
            Unknown20 = *((uint*)(ptr + 20));
            Level = *((uint*)(ptr + 24));
            Rank = *((GuildRank*)(ptr + 28));
            Unknown30 = *((ushort*)(ptr + 30));
            Unknown32 = *((uint*)(ptr + 32));
            Donation = *((int*)(ptr + 36));
            IsOnline = *((bool*)(ptr + 40));
            Unknown44 = *((uint*)(ptr + 44));
        }

        public unsafe void Append(byte* ptr)
        {
            Native.memset(ptr, 0, 16);
            Name.CopyTo(ptr);

            *((uint*)(ptr + 16)) = Unknown16;
            *((uint*)(ptr + 20)) = Unknown20;
            *((uint*)(ptr + 24)) = Level;
            *((GuildRank*)(ptr + 28)) = Rank;
            *((ushort*)(ptr + 30)) = Unknown30;
            *((uint*)(ptr + 32)) = Unknown32;
            *((int*)(ptr + 36)) = Donation;
            *((bool*)(ptr + 40)) = IsOnline;
            *((uint*)(ptr + 44)) = Unknown44;
        }
    }

    public unsafe struct GuildMemberPacket
    {
        public uint Unknown4;
        public int StartIndex;
        public int Amount;
        private IList<GuildMemberInfo> _list;
        public uint UnknownEnd;

        public static bool Create(out GuildMemberPacket packet)
        {
            packet = new GuildMemberPacket();
            packet._list = new List<GuildMemberInfo>();

            return true;
        }

        public bool AddInfo(GuildMemberInfo info)
        {
            _list.Add(info);
            Amount++;

            return true;
        }

        public static implicit operator GuildMemberPacket(byte* ptr)
        {
            var packet = new GuildMemberPacket();
            packet.Unknown4 = *((uint*)(ptr + 4));
            packet.StartIndex = *((int*)(ptr + 8));
            packet.Amount = *((int*)(ptr + 12));
            packet._list = new List<GuildMemberInfo>();
            for (var i = 0; i < packet.Amount; i++)
            {
                packet._list.Add(new GuildMemberInfo(ptr + 16 + i * GuildMemberInfo.SIZE));
            }

            return packet;
        }

        public static implicit operator byte[](GuildMemberPacket packet)
        {
            var buffer = new byte[20 + packet.Amount * GuildMemberInfo.SIZE + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2102);
                *((uint*)(ptr + 4)) = packet.Unknown4;
                *((int*)(ptr + 8)) = packet.StartIndex;
                *((int*)(ptr + 12)) = packet.Amount;
                for (var i = 0; i < packet.Amount; i++)
                {
                    packet._list[i].Append(ptr + 16 + i * GuildMemberInfo.SIZE);
                }
            }
            return buffer;
        }
    }
}
