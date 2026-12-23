using System.Text;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct PlayerInfoPacket
    {
        public uint Id;
        public uint Lookface;
        public ushort Hair;
        public uint Money;
        public uint EMoney;
        public ulong Experience;
        public uint Unknown1;
        public uint Unknown2;
        public uint Unknown3;
        public uint Unknown4;
        public uint Unknown5;
        public ushort Strength;
        public ushort Agility;
        public ushort Vitality;
        public ushort Spirit;
        public ushort AdditionalPoint;
        public ushort Life;
        public ushort Mana;
        public short Pk;
        public byte Level;
        public byte Profession;
        public byte Metempsychosis;
        public byte Unknown6;
        public byte Unknown7;
        public byte Unknown8;
        public byte NamesDisplayed;
        public byte Unknown18;
        public byte Unknown19;
        public uint Unknown9;
        public uint Unknown10;
        public uint Unknown11;
        public ushort Unknown87;
        public PlayerTitle Title;
        public byte FirstProfession, PreviousProfession;
        public byte Unknown90;
        public uint Unknown91;
        public uint Unknown95;
        public uint Unknown99;
        public uint Unknown103;
        public byte Unknown107;
        public NetStringPacker StringPacker;

        public static PlayerInfoPacket Create(Player player)
        {
            var packet = new PlayerInfoPacket();

            packet.Id = player.UID;
            packet.Lookface = player.Mesh;
            packet.Hair = player.Hair;
            packet.Money = player.Money ;
            packet.EMoney = player.CP;
            packet.Experience = player.Experience;
            packet.Strength = player.Strength;
            packet.Agility = player.Agility;
            packet.Vitality = player.Vitality;
            packet.Spirit = player.Spirit;
            packet.AdditionalPoint = player.StatPoint;
            packet.Life = (ushort) player.Health;
            packet.Mana = (ushort) player.Mana;
            packet.Pk = 0;
            packet.Level = player.Level;
            packet.Profession = player.Profession;
            packet.NamesDisplayed = 1;
            packet.Title = player.Title;
            packet.StringPacker = new NetStringPacker();
            packet.StringPacker.AddString(player.Name);
            packet.StringPacker.AddString(string.Empty);
            packet.StringPacker.AddString(player.Spouse);

            return packet;
        }

        internal static byte[] CreateForClient(Player player)
        {
            var info = Create(player);
            if (!player.UsesNative5987Game) return (byte[])info;
            info.Metempsychosis = player.Reborn;
            info.FirstProfession = player.FirstProfession;
            info.PreviousProfession = player.PreviousProfession;
            info.Pk = player.PkPoints;
            return EncodeNative(info, (uint)System.Math.Max(0, player.Health));
        }

        // Native 5987 MsgUserInfo parser: 0x7D7011, string list starts at 0x7A.
        // Only verified base character fields are populated. Optional fields
        // without a confirmed mapping remain zero, never invented privileges.
        internal static byte[] EncodeNative(PlayerInfoPacket p, uint health)
        {
            var strings = p.StringPacker.ToArray();
            var b = new byte[122 + strings.Length + 8];
            fixed (byte* ptr = b)
            {
                PacketBuilder.AppendHeader(ptr, b.Length, 1006);
                *((uint*)(ptr + 4)) = (uint)System.Environment.TickCount;
                *((uint*)(ptr + 8)) = p.Id;
                *((uint*)(ptr + 14)) = p.Lookface;
                *((ushort*)(ptr + 18)) = p.Hair;
                *((uint*)(ptr + 20)) = p.Money;
                *((uint*)(ptr + 24)) = p.EMoney;
                *((ulong*)(ptr + 28)) = p.Experience;
                *((ushort*)(ptr + 56)) = p.Strength;
                *((ushort*)(ptr + 58)) = p.Agility;
                *((ushort*)(ptr + 60)) = p.Vitality;
                *((ushort*)(ptr + 62)) = p.Spirit;
                *((ushort*)(ptr + 64)) = p.AdditionalPoint;
                *((uint*)(ptr + 66)) = health;
                *((ushort*)(ptr + 70)) = p.Mana;
                *((short*)(ptr + 72)) = p.Pk;
                *(ptr + 74) = p.Level;
                *(ptr + 75) = p.Profession;
                *(ptr + 76) = p.FirstProfession;
                *(ptr + 77) = p.PreviousProfession;
                *(ptr + 79) = p.Metempsychosis;
                *(ptr + 80) = p.NamesDisplayed;
            }
            System.Buffer.BlockCopy(strings, 0, b, 122, strings.Length);
            return b;
        }

        public static implicit operator PlayerInfoPacket(byte* ptr)
        {
            var packet = new PlayerInfoPacket();
            packet.Id = *((uint*)(ptr + 4));
            packet.Lookface = *((uint*)(ptr + 8));
            packet.Hair = *((ushort*)(ptr + 12));
            packet.Money = *((uint*)(ptr + 14));
            packet.EMoney = *((uint*)(ptr + 18));
            packet.Experience = *((ulong*)(ptr + 22));
            packet.Unknown1 = *((uint*)(ptr + 30));
            packet.Unknown2 = *((uint*)(ptr + 34));
            packet.Unknown3 = *((uint*)(ptr + 38));
            packet.Unknown4 = *((uint*)(ptr + 42));
            packet.Unknown5 = *((uint*)(ptr + 46));
            packet.Strength = *((ushort*)(ptr + 50));
            packet.Agility = *((ushort*)(ptr + 52));
            packet.Vitality = *((ushort*)(ptr + 54));
            packet.Spirit = *((ushort*)(ptr + 56));
            packet.AdditionalPoint = *((ushort*)(ptr + 58));
            packet.Life = *((ushort*)(ptr + 60));
            packet.Mana = *((ushort*)(ptr + 62));
            packet.Pk = *((short*)(ptr + 64));
            packet.Level = *(ptr + 66);
            packet.Profession = *(ptr + 67);
            packet.Metempsychosis = *(ptr + 68);
            packet.Unknown6 = *(ptr + 69);
            packet.Unknown7 = *(ptr + 70);
            packet.Unknown8 = *(ptr + 71);
            packet.NamesDisplayed = *(ptr + 72);
            packet.Unknown18 = *(ptr + 73);
            packet.Unknown19 = *(ptr + 74);
            packet.Unknown9 = *((uint*)(ptr + 75));
            packet.Unknown10 = *((uint*)(ptr + 79));
            packet.Unknown11 = *((uint*)(ptr + 83));
            packet.Unknown87 = *((ushort*)(ptr + 87));
            packet.Title = *((PlayerTitle*)(ptr + 89));
            packet.Unknown90 = *(ptr + 90);
            packet.Unknown91 = *((uint*)(ptr + 91));
            packet.Unknown95 = *((uint*)(ptr + 95));
            packet.Unknown99 = *((uint*)(ptr + 99));
            packet.Unknown103 = *((uint*)(ptr + 103));
            packet.Unknown107 = *(ptr + 107);
            packet.StringPacker = new NetStringPacker(ptr + 108);
            return packet;
        }

        public static implicit operator byte[](PlayerInfoPacket packet)
        {//108
            var buffer = new byte[112 + packet.StringPacker.Length + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1006);
                *((uint*)(ptr + 4)) = packet.Id;
                //new ushort for what?
                *((uint*)(ptr + 10)) = packet.Lookface;
                *((ushort*)(ptr + 14)) = packet.Hair;
                *((uint*)(ptr + 16)) = packet.Money;
                *((uint*)(ptr + 20)) = packet.EMoney;
                *((ulong*)(ptr + 24)) = packet.Experience;
                *((uint*)(ptr + 32)) = packet.Unknown1;
                *((uint*)(ptr + 36)) = packet.Unknown2;
                *((uint*)(ptr + 40)) = packet.Unknown3;
                *((uint*)(ptr + 44)) = packet.Unknown4;
                *((uint*)(ptr + 48)) = packet.Unknown5;
                *((ushort*)(ptr + 52)) = packet.Strength;
                *((ushort*)(ptr + 54)) = packet.Agility;
                *((ushort*)(ptr + 56)) = packet.Vitality;
                *((ushort*)(ptr + 58)) = packet.Spirit;
                *((ushort*)(ptr + 60)) = packet.AdditionalPoint;
                *((ushort*)(ptr + 62)) = packet.Life;
                *((ushort*)(ptr + 64)) = packet.Mana;
                *((short*)(ptr + 66)) = packet.Pk;
                *(ptr + 68) = packet.Level;
                *(ptr + 69) = packet.Profession;
                *(ptr + 70) = packet.Metempsychosis;
                *(ptr + 71) = packet.Unknown6;
                *(ptr + 72) = packet.Unknown7;
                *(ptr + 73) = packet.Unknown8;
                *(ptr + 74) = packet.NamesDisplayed;
                *(ptr + 75) = packet.Unknown18;
                *(ptr + 76) = packet.Unknown19;
                *((uint*)(ptr + 77)) = packet.Unknown9;
                *((uint*)(ptr + 81)) = packet.Unknown10;
                *((uint*)(ptr + 85)) = packet.Unknown11;
                *((ushort*)(ptr + 89)) = packet.Unknown87;
                *((PlayerTitle*)(ptr + 91)) = packet.Title;
                *(ptr + 92) = packet.Unknown90;
                *((uint*)(ptr + 93)) = packet.Unknown91;
                *((uint*)(ptr + 97)) = packet.Unknown95;
                *((uint*)(ptr + 101)) = packet.Unknown99;
                *((uint*)(ptr + 105)) = packet.Unknown103;
                *(ptr + 109) = packet.Unknown107;
                PacketBuilder.AppendNetStringPacker(ptr + 110, packet.StringPacker);
            }
            return buffer;
        }

        public override string ToString()
        {
            var builder = new StringBuilder();
            builder.AppendFormat("{0} {1} {2} {3} {4} {5}\r\n", Id, Lookface, Hair, Money, EMoney, Experience);
            builder.AppendFormat("{0} {1} {2} {3} {4}\r\n", Unknown1, Unknown2, Unknown3, Unknown4, Unknown5);
            builder.AppendFormat("{0} {1} {2} {3} {4} {5} {6} {7}\r\n", Strength, Agility, Vitality, Spirit, AdditionalPoint, Life, Mana, Pk);
            builder.AppendFormat("{0} {1} {2} {3} {4} {5} {6} {7} {8}\r\n", Level, Profession, Metempsychosis, Unknown6, Unknown7, Unknown8, NamesDisplayed, Unknown18, Unknown19);
            builder.AppendFormat("{0} {1} {2} {3} {4} {5} {6} {7} {8}\r\n", Unknown9, Unknown10, Unknown11, Unknown87, Unknown91, Unknown95, Unknown99, Unknown103, Unknown107);

            for (byte i = 0; i < StringPacker.Count; i++)
            {
                string str;
                if (StringPacker.GetString(i, out str))
                {
                    builder.AppendLine(string.IsNullOrEmpty(str) ? "null" : str);
                }
            }

            return builder.ToString();
        }
    }

}
