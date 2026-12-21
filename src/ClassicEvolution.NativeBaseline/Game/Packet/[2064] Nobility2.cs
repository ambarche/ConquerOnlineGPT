using System.Collections.Generic;
using Albetros.Core;
using Albetros.Core.Database.Domain;
using Albetros.Core.Enum;
using Albetros.Game.Managers;

namespace Albetros.Game.Packet
{
    public struct NobilityInfoString
    {
        public uint UserId;
        public long Donation;
        public NobilityType Nobility;
        public int Rank;

        public NobilityInfoString(Player user)
        {
            UserId = user.UID;
            Donation = 0;
            Nobility = NobilityType.Serf;
            Rank = -1;
        }

        public NobilityInfoString(Structures.NobilityRecord record)
        {
            UserId = record.UserId;
            Donation = record.Value;
            Nobility = NobilityManager.GetRankType(record.Value);
            Rank = NobilityManager.GetRank(record.Value);
        }

        //public static bool TryParse(string data, out NobilityInfoString info)
        //{
        //    info = new NobilityInfoString();
        //    var pieces = data.Split(' ');
        //    if (pieces.Length != 4) return false;

        //    if (!uint.TryParse(pieces[0], out info.UserId)) return false;
        //    if (!long.TryParse(pieces[1], out info.Donation)) return false;
        //    if (!byte.TryParse(pieces[2], out info.Nobility)) return false;
        //    if (!sbyte.TryParse(pieces[3], out info.Rank)) return false;

        //    return true;
        //}

        public override string ToString()
        {
            // return string.Format("{0} {1} {2} {3} {4} {5} {6}", UserId, IsOnline, Lookface, Name, Donation, Nobility, Rank);
            return string.Format("{0} {1} {2:d} {3}", UserId, Donation, Nobility, Rank);
        }
    }

    public struct NobilityInfoStruct
    {
        public const int SIZE = 48;

        public uint Id;
        public bool IsOnline;
        public uint Lookface;
        public string Name;
        public uint Unknown;
        public long Donation;
        public NobilityType NobilityType;
        public int Rank;

        public NobilityInfoStruct(DbNobilityRecord record)
        {
            Id = record.Id;
            IsOnline = false;
            Lookface = 0;

            Player user;
            if (Kernel.Clients.TryGetValue(record.Id, out user))
            {
                IsOnline = true;
                Lookface = user.Mesh;
            }

            Name = record.UserName;
            Unknown = 0;
            Donation = record.Value;
            NobilityType = NobilityManager.GetRankType(record.Value);
            Rank = NobilityManager.GetRank(record.Value);
        }

        public NobilityInfoStruct(Structures.NobilityRecord record)
        {
            Id = record.Id;
            IsOnline = false;
            Lookface = 0;

            Player user;
            if (Kernel.Clients.TryGetValue(record.Id, out user))
            {
                IsOnline = true;
                Lookface = user.Mesh;
            }

            Name = record.UserName;
            Unknown = 0;
            Donation = record.Value;
            NobilityType = NobilityManager.GetRankType(record.Value);
            Rank = NobilityManager.GetRank(record.Value);
        }

        public unsafe void Append(byte* ptr)
        {
            *((uint*) (ptr + 0)) = Id;
            *((bool*) (ptr + 4)) = IsOnline;
            *((uint*) (ptr + 8)) = Lookface;
            Name.CopyTo(ptr + 12);
            *((uint*) (ptr + 28)) = Unknown;
            *((long*) (ptr + 32)) = Donation;
            *((NobilityType*) (ptr + 40)) = NobilityType;
            *((int*) (ptr + 44)) = Rank;
        }
    }

    public unsafe struct Nobility2Packet
    {
        public NobilityAction Action;
        private long _data;
        public uint Unknown16;
        public uint Unknown20;
        public int Unknown24;
        public uint Unknown28;

        public NetStringPacker Strings;
        public IList<NobilityInfoStruct> Info;

        #region Data1

        /// <summary>
        /// Offset [8/0x08]
        /// </summary>
        public long Data1
        {
            get { return _data; }
            set { _data = value; }
        }

        /// <summary>
        /// Offset [8/0x08]
        /// </summary>
        public uint Data1Low
        {
            get { return (uint)_data; }
            set { _data = (Data1High << 32) | value; }
        }

        /// <summary>
        /// Offset [12/0x0c]
        /// </summary>
        public uint Data1High
        {
            get { return (uint)(_data >> 32); }
            set { _data = (((long)value << 32) | Data1Low); }
        }

        /// <summary>
        /// Offset [8/0x08]
        /// </summary>
        public ushort Data1LowLow
        {
            get { return (ushort)Data1Low; }
            set { Data1Low = (uint)((Data1LowHigh << 16) | value); }
        }

        /// <summary>
        /// Offset [10/0x0a]
        /// </summary>
        public ushort Data1LowHigh
        {
            get { return (ushort)(Data1Low >> 16); }
            set { Data1Low = (uint)((value << 16) | Data1LowLow); }
        }

        /// <summary>
        /// Offset [12/0x0c]
        /// </summary>
        public ushort Data1HighLow
        {
            get { return (ushort)Data1High; }
            set { Data1High = (uint)((Data1HighHigh << 16) | value); }
        }

        /// <summary>
        /// Offset [14/0x0e]
        /// </summary>
        public ushort Data1HighHigh
        {
            get { return (ushort)(Data1High >> 16); }
            set { Data1High = (uint)((value << 16) | Data1HighLow); }
        }

        #endregion

        public static Nobility2Packet CreateList(ushort page, ushort pageMax)
        {
            var packet = new Nobility2Packet();
            packet.Action = NobilityAction.List;
            packet.Data1LowLow = page;
            packet.Data1LowHigh = pageMax;
            //packet.Data1HighLow = pageCount;
            packet.Info = new List<NobilityInfoStruct>();

            return packet;
        }

        public static Nobility2Packet CreateInfo(NobilityInfoString info)
        {
            var packet = new Nobility2Packet();
            packet.Action = NobilityAction.Info;
            packet.Data1Low = info.UserId;
            packet.Strings = new NetStringPacker();
            packet.Strings.AddString(info.ToString());

            return packet;
        }

        public static Nobility2Packet CreateRemaining(NobilityType type, long donation)
        {
            var packet = new Nobility2Packet();
            packet.Action = NobilityAction.QueryRemainingSilver;
            packet.Data1 = NobilityManager.GetSilverRemaining(type, donation);
            packet.Unknown20 = 60;
            packet.Unknown24 = NobilityManager.GetRank(donation);

            return packet;
        }

        public bool AddInfo(NobilityInfoStruct info)
        {
            if (Action != NobilityAction.List) return false;
            if (Info == null) return false;

            Info.Add(info);
            Data1HighLow++;

            return true;
        }

        private int Size
        {
            get
            {
                switch (Action)
                {
                    case NobilityAction.List:
                        {
                            return 32 + Data1HighLow * NobilityInfoStruct.SIZE + 8;
                        }
                    case NobilityAction.Info:
                        {
                            return 32 + Strings.Length + 47 + 8;
                        }
                }

                return 80;
            }
        }

        public static implicit operator Nobility2Packet(byte* ptr)
        {
            var packet = new Nobility2Packet();
            packet.Action = *((NobilityAction*) (ptr + 4));
            packet._data = *((long*) (ptr + 8));
            packet.Unknown16 = *((uint*)(ptr + 16));
            packet.Unknown20 = *((uint*)(ptr + 20));
            packet.Unknown24 = *((int*)(ptr + 24));
            packet.Unknown28 = *((uint*)(ptr + 28));

            return packet;
        }

        public static implicit operator byte[](Nobility2Packet packet)
        {
            var buffer = new byte[packet.Size];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2064);
                *((NobilityAction*) (ptr + 4)) = packet.Action;
                *((long*) (ptr + 8)) = packet._data;
                *((uint*) (ptr + 16)) = packet.Unknown16;
                *((uint*) (ptr + 20)) = packet.Unknown20;
                *((int*) (ptr + 24)) = packet.Unknown24;
                *((uint*) (ptr + 28)) = packet.Unknown28;

                switch (packet.Action)
                {
                    case NobilityAction.List:
                        {
                            for (var i = 0; i < packet.Data1HighLow; i++)
                            {
                                packet.Info[i].Append(ptr + 32 + i * NobilityInfoStruct.SIZE);
                            }
                            break;
                        }
                    case NobilityAction.Info:
                        {
                            PacketBuilder.AppendNetStringPacker(ptr + 32, packet.Strings);
                            break;
                        }
                }
            }
            return buffer;
        }
    }
}
