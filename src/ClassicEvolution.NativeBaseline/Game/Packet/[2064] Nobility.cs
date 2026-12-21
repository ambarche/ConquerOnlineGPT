using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;

namespace Albetros.Game.Packet
{
    public class NobilityRankingInfo
    {
        public uint NobilityKey;
        public uint UserID;
        public byte Online;
        public uint UserMesh;
        public string Name;
        public long Donation;
        public byte NobilityType;
        public sbyte Rank;

        public static NobilityRankingInfo Initialize(Player role)
        {
            NobilityRankingInfo pack = new NobilityRankingInfo();
            pack.UserID = role.UID;
            pack.UserMesh = role.Mesh;
            pack.Online = 1;
            pack.Name = role.Name;
            return pack;
        }
        public string DonationString()
        {
            return string.Format("{0} {1} {2} {3} {4} {5} {6}",
                                  UserID, Online, UserMesh, Name, Donation, NobilityType, Rank);
        }
        public override string ToString()
        {
            return string.Format("{0} {1} {2} {3}",
                                 UserID, Donation, NobilityType, Rank);
        }
    }
    public unsafe struct Nobility
    {
        public const uint
            Donate = 1,
            List = 2,
            Icon = 3,
            NextRank = 4;
        public uint Type;
        public long Donation;
        public byte[] DonationList;
        public uint Data1
        {
            get { return (uint)Donation; }
            set { Donation = (Data2 << 32) | value; }
        }
        public ushort Data1Low
        {
            get { return (ushort)Data1; }
            set { Data1 = (uint)((Data1High << 16) | value); }
        }
        public ushort Data1High
        {
            get { return (ushort)(Data1 >> 16); }
            set { Data1 = (uint)((value << 16) | Data1Low); }
        }
        public uint Data2
        {
            get { return (uint)(Donation >> 32); }
            set { Donation = (value << 32) | Data1; }
        }
        public ushort Data2Low
        {
            get { return (ushort)Data2; }
            set { Data2 = (uint)((Data2High << 16) | value); }
        }
        public ushort Data2High
        {
            get { return (ushort)(Data2 >> 16); }
            set { Data2 = (uint)((value << 16) | Data2Low); }
        }
        public uint Data3;
        public uint Data4;
        public uint Data5;
        public NetStringPacker Strings;

        public static Nobility CreateIcon(Player user)
        {
            Nobility packet = new Nobility();
            packet.Type = Icon;
            packet.Data1 = user.UID;
            packet.Strings =  new Packet.NetStringPacker();
           // string buildString = user.UID + " " + 100000000 + " " + (byte)12 + " " + 1;
            packet.Strings.AddString(user.NobilityInformation.ToString());
            return packet;
        }
        public static implicit operator Nobility(byte* ptr)
        {
            var packet = new Nobility();
            packet.Type = *((uint*)(ptr + 4));
            packet.Data1 = *((uint*)(ptr + 8));
            packet.Data2 = *((uint*)(ptr + 12));
            packet.Data3 = *((uint*)(ptr + 16));
            packet.Data4 = *((uint*)(ptr + 20));
            packet.Data5 = *((uint*)(ptr + 24));
            packet.Strings = new NetStringPacker(ptr + 32);
            return packet;
        }
        public static implicit operator byte[](Nobility packet)
        {
            var buffer = new byte[33 + packet.Strings.Length  + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2064);
                *((uint*)(ptr + 4)) = packet.Type;
                *((uint*)(ptr + 8)) = packet.Data1;
                *((uint*)(ptr + 12)) = packet.Data2;
                *((uint*)(ptr + 16)) = packet.Data3;
                *((uint*)(ptr + 20)) = packet.Data4;
                *((uint*)(ptr + 24)) = packet.Data5;
                PacketBuilder.AppendNetStringPacker(ptr + 32, packet.Strings);
            }
            return buffer;
        }
        public byte[] RankingsList(Nobility packet, NobilityRankingInfo[] Ranks)
        {
            MemoryStream strm = new MemoryStream();
            BinaryWriter wtr = new BinaryWriter(strm);
            wtr.Write((ushort)0);
            wtr.Write((ushort)2064);
            wtr.Write((uint)4);
            wtr.Write((ushort)packet.Data1Low);
            wtr.Write((ushort)5);
            wtr.Write((uint)0);
            wtr.Write((uint)0);
            wtr.Write((uint)0);
            wtr.Write((uint)0);
            wtr.Write((uint)0);
            byte Count = 0;
            for (int i = 0; i < 10; i++)
            {
                if (Ranks.Count() > i)
                {
                    Count++;
                    wtr.Write((uint)Ranks[i].UserID);
                    wtr.Write((uint)Ranks[i].Online);
                    wtr.Write((uint)Ranks[i].UserMesh);
                    for (int c = 0; c < 16; c++)
                    {
                        if (Ranks[i].Name.Length > c)
                            wtr.Write((byte)(Ranks[i].Name[c]));
                        else
                            wtr.Write((byte)(0));
                    }
                    wtr.Write((ulong)0);
                    wtr.Write((ulong)Ranks[i].Donation);
                    wtr.Write((uint)Ranks[i].NobilityType);
                    wtr.Write((uint)Ranks[i].Rank);
                }
            } 
            int packetlength = (int)strm.Length;
            strm.Position = 0;
            wtr.Write((ushort)packetlength);
            strm.Position = strm.Length;
            wtr.Write(System.Text.Encoding.ASCII.GetBytes("TQServer"));
            strm.Position = 0;
            byte[] buf = new byte[strm.Length];
            strm.Read(buf, 0, buf.Length);
            buf[12] = Count;
            Packets.WriteUInt32(Count, 12, buf);
             return buf;
        }
    }
}
