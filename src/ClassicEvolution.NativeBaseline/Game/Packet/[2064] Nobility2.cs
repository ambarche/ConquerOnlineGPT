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
            Donation = user.NobilityDonation;
            Rank = NobilityManager.GetRank(user);
            Nobility = NobilityManager.TitleFor(Donation, Rank);
        }

        public NobilityInfoString(Structures.NobilityRecord record)
        {
            UserId = record.UserId;
            Donation = record.Value;
            Rank = Database.NobilityRank(record.Value, record.Id);
            Nobility = NobilityManager.TitleFor(record.Value, Rank);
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
            : this(record, Database.NobilityRank(record.Value, record.Id)) { }

        internal NobilityInfoStruct(DbNobilityRecord record, int rank)
        {
            Id = record.UserId;
            IsOnline = false;
            Lookface = 0;

            Player user;
            if (Kernel.Clients.TryGetValue(record.UserId, out user))
            {
                IsOnline = true;
                Lookface = user.Mesh;
            }

            Name = record.UserName;
            Unknown = 0;
            Donation = record.Value;
            Rank = rank;
            NobilityType = NobilityManager.TitleFor(record.Value, Rank);
        }

        public NobilityInfoStruct(Structures.NobilityRecord record)
        {
            Id = record.UserId;
            IsOnline = false;
            Lookface = 0;

            Player user;
            if (Kernel.Clients.TryGetValue(record.UserId, out user))
            {
                IsOnline = true;
                Lookface = user.Mesh;
            }

            Name = record.UserName;
            Unknown = 0;
            Donation = record.Value;
            Rank = Database.NobilityRank(record.Value, record.Id);
            NobilityType = NobilityManager.TitleFor(record.Value, Rank);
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

        // 5987 action 4 (0x7A5E65) reads +8 and +20 per row. Legacy +24 starts row two.
        // Action 3 (0x7A5EAF, vtable +0x11C) parses "%u %I64d %u %d" at 0x676B21.
        internal static byte[][] CreateTrial(NobilityInfoString ownInfo, uint silver, uint days, int rank)
        {
            ownInfo.Rank = rank;
            var remaining = new Nobility2Packet { Action = NobilityAction.QueryRemainingSilver, Data1 = silver, Unknown20 = days };
            return new byte[][] { CreateInfo(ownInfo), remaining };
        }

        public static Nobility2Packet CreateRemaining(NobilityType type, Player user)
        {
            var packet = new Nobility2Packet();
            packet.Action = NobilityAction.QueryRemainingSilver;
            packet.Data1 = NobilityManager.GetSilverRemaining(type, user.NobilityDonation);
            packet.Unknown20 = 60;
            packet.Unknown24 = NobilityManager.GetRank(user);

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

        // What the client sends: action at 4, amount (64 bits) or page at 8. A donation says at 104 whether it is paid in CPs (0 is silver); the
        // builder in Conquer.exe writes 8, 12 and 104 and nothing at 16, where the original read it. The same places as in MsgPeerage of Canyon.
        internal static bool TryDecodeNative(byte[] frame, out Nobility2Packet packet)
        {
            packet = new Nobility2Packet();
            if (frame == null || frame.Length < 20 || System.BitConverter.ToUInt16(frame, 0) + 8 != frame.Length ||
                System.BitConverter.ToUInt16(frame, 2) != 2064) return false;
            packet.Action = (NobilityAction)System.BitConverter.ToUInt16(frame, 4);
            switch (packet.Action)
            {
                case NobilityAction.Donate:
                    if (frame.Length < 116 || System.BitConverter.ToInt64(frame, 8) <= 0) return false;
                    packet._data = System.BitConverter.ToInt64(frame, 8);
                    packet.Unknown16 = System.BitConverter.ToUInt32(frame, 104);
                    return true;
                case NobilityAction.List:
                case NobilityAction.QueryRemainingSilver:
                    packet._data = System.BitConverter.ToUInt32(frame, 8);
                    return true;
            }
            return false;
        }

        // 5987 reader 0x7A5E1D: the name list and the first of the 48-byte rows are at 120 instead of 32.
        // Action 4 is one message for all six ranks, see NativeRemaining.
        internal static byte[] EncodeNative(byte[] legacy)
        {
            if (legacy == null || legacy.Length < 40 || System.BitConverter.ToUInt16(legacy, 2) != 2064) return null;
            var action = (NobilityAction)System.BitConverter.ToInt32(legacy, 4);
            if (action == NobilityAction.QueryRemainingSilver)
            {
                if (legacy.Length == 112) return legacy;
                // The /nobility command sends one entry: it becomes the first of the six.
                var single = new byte[112];
                single[0] = 104;
                System.Buffer.BlockCopy(legacy, 2, single, 2, 22);
                return single;
            }
            if (action != NobilityAction.List && action != NobilityAction.Info) return null;
            var frame = new byte[legacy.Length + 88];
            System.Buffer.BlockCopy(System.BitConverter.GetBytes((ushort)(frame.Length - 8)), 0, frame, 0, 2);
            System.Buffer.BlockCopy(legacy, 2, frame, 2, 30);
            System.Buffer.BlockCopy(legacy, 32, frame, 120, legacy.Length - 40);
            // MsgPeerage sends the character mesh in both appearance fields.
            if (action == NobilityAction.List)
                for (int row = 120; row + NobilityInfoStruct.SIZE <= frame.Length - 8; row += NobilityInfoStruct.SIZE)
                    System.Buffer.BlockCopy(frame, row + 8, frame, row + 4, 4);
            return frame;
        }

        // 0x7A5E65: six entries of 16 bytes from 8. Canyon MsgPeerage writes remaining silver, uint.MaxValue and Position.
        // The order knight to king is the order of the ranks; not seen in the game yet.
        internal static byte[] NativeRemaining(long donation)
        {
            return RemainingFrame(donation, NobilityManager.LeaderTotals());
        }

        internal static byte[] RemainingFrame(long donation, long[] leaders)
        {
            var ranks = new[] { NobilityType.Knight, NobilityType.Baron, NobilityType.Earl, NobilityType.Duke, NobilityType.Prince, NobilityType.King };
            var frame = new byte[112];
            fixed (byte* ptr = frame)
            {
                PacketBuilder.AppendHeader(ptr, frame.Length, 2064);
                *((int*)(ptr + 4)) = (int)NobilityAction.QueryRemainingSilver;
                for (var i = 0; i < ranks.Length; i++)
                {
                    *((long*)(ptr + 8 + 16 * i)) = NobilityManager.Remaining(ranks[i], donation, leaders);
                    *((uint*)(ptr + 16 + 16 * i)) = uint.MaxValue;
                    *((uint*)(ptr + 20 + 16 * i)) = (uint)ranks[i];
                }
            }
            return frame;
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
