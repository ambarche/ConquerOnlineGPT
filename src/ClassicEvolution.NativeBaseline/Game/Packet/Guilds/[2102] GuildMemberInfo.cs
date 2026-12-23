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

        // The 5987 client reads members of 60 bytes from 16 (0x7CBFF5, 0x76EDD9): name, nobility, sex, level, rank, end of the rank, donation, online,
        // unknown, profession, seconds since the last login, unknown. Those who are here come first, then the rank decides. 12 on a page.
        internal static byte[] EncodeNative(int start, IEnumerable<GuildMemberInfo> members)
        {
            var sorted = members.OrderByDescending(m => m.IsOnline).ThenByDescending(m => (int)m.Rank).ThenByDescending(m => m.Level).ThenBy(m => m.Name, StringComparer.Ordinal).ToArray();
            if (start < 0 || start >= sorted.Length) return null;
            int count = Math.Min(12, sorted.Length - start);
            var frame = new byte[16 + count * 60 + 8];
            BitConverter.GetBytes((ushort)(frame.Length - 8)).CopyTo(frame, 0);
            BitConverter.GetBytes((ushort)2102).CopyTo(frame, 2);
            BitConverter.GetBytes(start).CopyTo(frame, 8);
            BitConverter.GetBytes(count).CopyTo(frame, 12);
            for (int i = 0; i < count; i++)
            {
                var m = sorted[start + i]; int at = 16 + i * 60;
                byte[] name = Encoding.Default.GetBytes(m.Name ?? "");
                Buffer.BlockCopy(name, 0, frame, at, Math.Min(15, name.Length));
                BitConverter.GetBytes(m.Unknown16).CopyTo(frame, at + 16);
                BitConverter.GetBytes(m.Unknown20).CopyTo(frame, at + 20);
                BitConverter.GetBytes(m.Level).CopyTo(frame, at + 24);
                BitConverter.GetBytes((uint)m.Rank).CopyTo(frame, at + 28);
                BitConverter.GetBytes(m.Donation).CopyTo(frame, at + 36);
                frame[at + 40] = (byte)(m.IsOnline ? 1 : 0);
                BitConverter.GetBytes(m.Unknown44).CopyTo(frame, at + 48);
            }
            return frame;
        }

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
