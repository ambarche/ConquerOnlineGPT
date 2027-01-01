using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    /*
     *      00 01 02 03 04 05 06 07 08 09 0a 0b 0c 0d 0e 0f
     *      _______________________________________________
     * 00 | dc 00 1e 27 21 4c 2a 00 32 80 2f 00 76 31 00 00             ...'!L*.2./.v1..
     * 10 | c8 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00             ................
     * 20 | 00 00 06 00 04 00 4d c9 01 00 0f d0 02 00 84 13             ......M.........
     * 30 | 02 00 a1 4f 09 00 a1 4f 09 00 4d 7e 05 00 60 7e             ...O...O..M~..`~
     * 40 | 05 00 e0 93 04 00 00 00 00 00 00 00 00 00 d1 01             ................
     * 50 | a6 01 77 01 06 fa 00 00 00 00 00 00 01 70 00 00             ..w..........p..
     * 60 | 00 00 00 00 00 00 00 00 00 00 00 00 00 d6 ac f0             ................
     * 70 | 01 00 00 00 00 04 00 00 00 03 00 49 01 00 00 06             ...........I....
     * 80 | 00 2e 03 00 00 ad 2e 84 00 64 00 00 00 13 00 44             .........d.....D
     * 90 | 0c 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00             ................
     * a0 | 00 0e 00 00 00 00 00 00 00 00 00 00 00 00 00 00             ................
     * b0 | 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00             ................
     * c0 | 00 00 00 00 00 00 00 00 00 87 00 00 00 41 00 00             .............A..
     * d0 | 00 00 00 03 05 7e 43 70 53 7e 00 00 54 51 53 65             .....~CpS~..TQSe
     *    | 72 76 65 72                                                 rver
     * 
     * offset | desc
     *   4      lookface
     *   8      id
     *  12      guild id
     *  14      guild rank
     *  22      effect1
     *  30      effect2
     *  38      helmet type
     *  42      garment type
     *  46      armor type
     *  50      weaponr type
     *  54      weaponl type
     *  58      accessory type
     *  62      accessory type
     *  66      mount type
     *  74      life (monster)
     *  78      hair
     *  80      position x
     *  82      position y
     *  84      direction
     *  85      action
     *  92      rebirth
     *  93      level
     * 117      armor color
     * 119      shield color
     * 121      helmet color
     * 123      quiz points
     * 161      title
     * 176      helmet artifact id
     * 180      armor artifact id
     * 184      weaponr artifact id
     * 188      weaponl artifact id
     * 205      profession
     * 212      string list
     */

    public unsafe struct SpawnPlayerPacket
    {
        public uint Lookface;
        public uint Id;
        public uint GuildId;
        public GuildRank GuildRank;
        public uint Unknown18;
        public ulong Effect1;
        public ulong Effect2;
        public ulong Effect3;
        public uint HelmetType;
        public uint GarmentType;
        public uint ArmorType;
        public uint WeaponLType;
        public uint WeaponRType;
        public uint AccessoryRType;
        public uint AccessoryLType;
        public uint MountType;
        public uint Unknown70;
        public uint MountArmor;
        public ushort Life;
        public ushort MobLevel;
        public ushort Hair;
        public ushort PositionX;
        public ushort PositionY;
        public byte Direction;
        public byte Action;
        public ushort Unknown86;
        public uint Unknown88;
        public byte Rebirth;
        public ushort Level;
        public byte Unknown95;
        public uint Away;
        public NobilityType Nobility;
        public uint Unknown100;
        public uint Unknown104;
        public uint Unknown108;
        public uint Unknown112;
        public byte Unknown116;
        public ushort ArmorColor;
        public ushort ShieldColor;
        public ushort HelmetColor;
        public uint MountColor;
        public byte MountPlus;
        public uint QuizPoints;
        public ushort Unknown127;
        public uint Unknown129;
        public uint Unknown133;
        public uint Unknown137;
        public ushort Unknown141;
        public ushort Unknown143;
        public bool Boss;

        public PlayerTitle Title;
        public uint HelmetArtifactType;
        public uint ArmorArtifactType;
        public uint WeaponRArtifactType;
        public uint WeaponLArtifactType;
        public byte Profession;

        public NetStringPacker Strings;
        public static SpawnPlayerPacket Create(Monster entity)
        {
            var packet = new SpawnPlayerPacket();
            packet.Strings = new NetStringPacker();
            packet.Lookface = entity.BaseMonster.Mesh;
            packet.Id = entity.UID;
            packet.PositionX = entity.X;
            packet.PositionY = entity.Y;
            packet.Boss = entity.Boss;
            packet.Direction = entity.Direction;
            packet.MobLevel  = entity.BaseMonster.Level;         
            packet.Life = entity.Boss ? (ushort)((long)entity.Health * 10000 / entity.MaxHealth) :(ushort) entity.Health;          
            packet.Effect1 = entity._stateff1;
            packet.Strings.AddString(entity.BaseMonster.Name);
            packet.Strings.AddString(string.Empty);
            packet.Strings.AddString(string.Empty);
            return packet;
        }
        public static SpawnPlayerPacket Create(AI entity)
        {
            var packet = new SpawnPlayerPacket();
            packet.Lookface = entity.Mesh;
            packet.Id = entity.UID;
            packet.Effect1 = entity.StatusEffect1;
            packet.Effect2 = entity.StatusEffect2;
            if (entity.HeadGear != null)
            {
                packet.HelmetType = entity.HeadGear.StaticID;
                packet.HelmetColor = entity.HeadGear.Color;
                if (entity.HeadGear.ArtifactData != null)
                    packet.HelmetArtifactType = entity.HeadGear.ArtifactData.ArtifactID;
            }
            if (entity.Armor != null)
            {
                packet.ArmorType = entity.Armor.StaticID;
                packet.ArmorColor = entity.Armor.Color;
                if (entity.Armor.ArtifactData != null)
                    packet.ArmorArtifactType = entity.Armor.ArtifactData.ArtifactID;
            }
            if (entity.WeaponL != null)
            {
                packet.WeaponLType = entity.WeaponL.StaticID;
                packet.ShieldColor = entity.WeaponL.Color;

                if (entity.WeaponL.ArtifactData != null)
                    packet.WeaponLArtifactType = entity.WeaponL.ArtifactData.ArtifactID;
            }
            if (entity.WeaponR != null)
            {
                packet.WeaponRType = entity.WeaponR.StaticID;

                if (entity.WeaponR.ArtifactData != null)
                    packet.WeaponRArtifactType = entity.WeaponR.ArtifactData.ArtifactID;
            }
            if (entity.Garment != null)
            {
                packet.GarmentType = entity.Garment.StaticID;
            }
            if (entity.Mount != null)
            {
                packet.MountType = entity.Mount.StaticID;
                packet.MountColor = entity.Mount.SocketProgress;
                packet.MountPlus = entity.Mount.Plus;
            }
            packet.Life = (ushort)entity.Health;
            packet.Hair = entity.Hair;
            packet.PositionX = entity.X;
            packet.PositionY = entity.Y;
            packet.Direction = entity.Direction;
            packet.Action = (byte)entity.Action;
            packet.Rebirth = entity.Reborn;
            packet.Level = entity.Level;
            packet.Away = entity.Away ? 1u : 0u;
            packet.QuizPoints = entity.QuizPoints;
            packet.Title = entity.Title;
            packet.Strings = new NetStringPacker();
            packet.Strings.AddString(entity.Name);
            packet.Strings.AddString(string.Empty);
            packet.Strings.AddString(string.Empty);
            return packet;
        }
        public static SpawnPlayerPacket Create(Player entity)
        {
            var packet = new SpawnPlayerPacket();
            packet.Lookface = entity.Mesh;
            packet.Id = entity.UID;
            packet.Profession = entity.Profession;
            packet.GuildId = entity.GuildId;
            packet.Nobility = entity.Nobility;
            packet.GuildRank = entity.GuildRank;
            packet.Effect1 = entity.StatusEffect1;
            packet.Effect2 = entity.StatusEffect2;
            packet.Effect3 = entity.StatusEffect3;
            if (entity.Equipment.Headgear != null)
            {
                packet.HelmetType = entity.Equipment.Headgear.StaticID;
                packet.HelmetColor = entity.Equipment.Headgear.Color;
                if (entity.Equipment.Headgear.ArtifactData != null)
                    packet.HelmetArtifactType = entity.Equipment.Headgear.ArtifactData.ArtifactID;
            }
            if (entity.Equipment.Armor != null)
            {
                packet.ArmorType = entity.Equipment.Armor.StaticID;
                packet.ArmorColor = entity.Equipment.Armor.Color;
                if (entity.Equipment.Armor.ArtifactData != null)
                    packet.ArmorArtifactType = entity.Equipment.Armor.ArtifactData.ArtifactID;
            }
            if (entity.Equipment.WeaponL != null)
            {
                packet.WeaponLType = entity.Equipment.WeaponL.StaticID;
                packet.ShieldColor = entity.Equipment.WeaponL.Color;

                if (entity.Equipment.WeaponL.ArtifactData != null)
                    packet.WeaponLArtifactType = entity.Equipment.WeaponL.ArtifactData.ArtifactID;
            }
            if (entity.Equipment.WeaponR != null)
            {
                packet.WeaponRType = entity.Equipment.WeaponR.StaticID;

                if (entity.Equipment.WeaponR.ArtifactData != null)
                    packet.WeaponRArtifactType = entity.Equipment.WeaponR.ArtifactData.ArtifactID;
            }
            if (entity._disguiseGarment != null)
                packet.GarmentType = entity._disguiseGarment.StaticID;
            else if (entity.Equipment.Garment != null)
                packet.GarmentType = entity.Equipment.Garment.StaticID;
            
            if (entity.Equipment.Steed != null)
            {
                packet.MountType = entity.Equipment.Steed.StaticID;
                packet.MountColor = entity.Equipment.Steed.SocketProgress;
                packet.MountPlus = entity.Equipment.Steed.Plus;
            }
                packet.Life = (ushort)entity.Health;
            packet.Hair = entity.Hair;
            packet.PositionX = entity.X;
            packet.PositionY = entity.Y;
            packet.Direction = entity.Direction;
            packet.Action = (byte) entity.Action;
            packet.Rebirth = entity.Reborn;
            packet.Level = entity.Level;
            packet.Away = entity.Away ? 1u : 0u;
            packet.QuizPoints = entity.QuizPoints;
            packet.Title = entity.Title;
            packet.Strings = new NetStringPacker();
            packet.Strings.AddString(entity.Name);
            packet.Strings.AddString(string.Empty);
            packet.Strings.AddString(string.Empty);
            return packet;
        }

        internal static bool IsNativeMonsterUid(uint uid)
        {
            return uid >= 400000 && uid <= 500500;
        }

        // End of the three strings at 218, the first of which is the name; 0 when they are not valid.
        private static int SpawnStringsEnd(byte[] legacy)
        {
            if (legacy[218] != 3) return 0;
            int end = 219, limit = legacy.Length - 8;
            for (int i = 0; i < 3; i++)
            {
                if (end >= limit) return 0;
                int len = legacy[end++];
                if (len > 35 || len > limit - end || (i == 0 && len == 0)) return 0;
                end += len;
            }
            return end;
        }

        // Pinned 5987 MsgPlayer constructor 0x7C52C8: string list +0x101.
        // Receiver 0x7C562D/0x7C566C: UID/mesh; 0x7C59FC/0x7C5A0F:
        // level and 32-bit life; 0x7C6550/0x7C6554: actual tile coordinates.
        // Albetros encodes boss HP as a fraction. Use the live value for 5987,
        // never copy the old boss flag into an unverified native field.
        internal static byte[] EncodeLiveMonster(Monster mob)
        {
            if (mob == null || !mob.Alive) return null;
            return EncodeMonsterFrame(Create(mob), mob.Boss ? mob.Health : 0u);
        }
        internal static byte[] EncodeNativeMonster(byte[] legacy)
        {
            return EncodeMonsterFrame(legacy, 0);
        }
        private static byte[] EncodeMonsterFrame(byte[] legacy, uint bossLife)
        {
            if (legacy == null || legacy.Length < 229 || legacy.Length > 985 ||
                System.BitConverter.ToUInt16(legacy, 0) != legacy.Length - 8 ||
                System.BitConverter.ToUInt16(legacy, 2) != 10014 ||
                !IsNativeMonsterUid(System.BitConverter.ToUInt32(legacy, 8)) ||
                System.BitConverter.ToUInt32(legacy, 4) == 0 ||
                (bossLife == 0 && System.BitConverter.ToUInt16(legacy, 80) == 0) ||
                legacy[181] != (bossLife == 0 ? 0 : 1)) return null;
            int end = SpawnStringsEnd(legacy);
            if (end == 0) return null;
            var frame = new byte[257 + end - 218 + 8];
            System.Buffer.BlockCopy(System.BitConverter.GetBytes((ushort)(frame.Length - 8)), 0, frame, 0, 2);
            System.Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(System.Environment.TickCount), 0, frame, 4, 4);
            System.Buffer.BlockCopy(legacy, 4, frame, 8, 8);
            // Native flags are read as 24 bytes at +26; preserve existing 16 bytes.
            System.Buffer.BlockCopy(legacy, 22, frame, 26, 16);
            if (bossLife != 0) System.Buffer.BlockCopy(System.BitConverter.GetBytes(bossLife), 0, frame, 94, 4);
            else System.Buffer.BlockCopy(legacy, 80, frame, 94, 2);
            System.Buffer.BlockCopy(legacy, 82, frame, 100, 2);
            System.Buffer.BlockCopy(legacy, 86, frame, 102, 4);
            System.Buffer.BlockCopy(legacy, 218, frame, 257, end - 218);
            return frame;
        }

        // Another player, read by 0x7C562D and what follows it: legacy offset, 5987 offset, bytes.
        // 5987 0x7C5C9D passes +141 to vtable +0x12C (0x676DA1), which stores
        // rank at +0xBCC like 2064 and selects the figure effect. Zero-extend Albetros' byte.
        // Life, away, title and profession are left out until their 5987 place is known.
        private static readonly int[,] NativePlayerFields = {
            { 4, 8, 14 }, { 22, 26, 16 }, { 40, 52, 32 }, { 76, 84, 4 }, { 84, 106, 2 }, { 86, 102, 4 },
            { 90, 108, 2 }, { 98, 116, 3 }, { 119, 141, 1 }, { 123, 145, 6 }, { 133, 155, 1 }, { 139, 161, 4 }, { 182, 204, 16 } };
        internal static byte[] EncodeNativePlayer(byte[] legacy)
        {
            if (legacy == null || legacy.Length < 229 || legacy.Length > 985 ||
                System.BitConverter.ToUInt16(legacy, 0) != legacy.Length - 8 ||
                System.BitConverter.ToUInt16(legacy, 2) != 10014 ||
                System.BitConverter.ToUInt32(legacy, 4) == 0 || System.BitConverter.ToUInt32(legacy, 8) == 0 ||
                IsNativeMonsterUid(System.BitConverter.ToUInt32(legacy, 8))) return null;
            int strings = SpawnStringsEnd(legacy) - 218;
            if (strings <= 0) return null;
            var frame = new byte[257 + strings + 8];
            System.Buffer.BlockCopy(System.BitConverter.GetBytes((ushort)(frame.Length - 8)), 0, frame, 0, 2);
            System.Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(System.Environment.TickCount), 0, frame, 4, 4);
            for (int i = 0; i < NativePlayerFields.GetLength(0); i++)
                System.Buffer.BlockCopy(legacy, NativePlayerFields[i, 0], frame, NativePlayerFields[i, 1], NativePlayerFields[i, 2]);
            // 5987 0x7C5501 copies 24 bytes from +26, including +42. Display remains UNVERIFIED.
            if (legacy.Length - 8 - (218 + strings) >= 8)
                System.Buffer.BlockCopy(legacy, legacy.Length - 16, frame, 42, 8);
            System.Buffer.BlockCopy(legacy, 218, frame, 257, strings);
            return frame;
        }

        public static implicit operator byte[](SpawnPlayerPacket packet)
        {//216
            var buffer = new byte[220 + packet.Strings.Length + (packet.Effect3 != 0 ? 8 : 0) + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 10014);
                *((uint*) (ptr + 4)) = packet.Lookface;
                *((uint*) (ptr + 8)) = packet.Id;
                *((uint*) (ptr + 12)) = packet.GuildId;
                *((GuildRank*) (ptr + 16)) = packet.GuildRank;
                *((uint*) (ptr + 18)) = packet.Unknown18;   
                *((ulong*) (ptr + 22)) = packet.Effect1;
                *((ulong*) (ptr + 30)) = packet.Effect2;

                //all up 2
                *((uint*)(ptr + 40)) = packet.HelmetType;
                *((uint*)(ptr + 44)) = packet.GarmentType;
                *((uint*) (ptr + 48)) = packet.ArmorType;
                *((uint*) (ptr + 52)) = packet.WeaponLType;
                *((uint*) (ptr + 56)) = packet.WeaponRType;
                *((uint*) (ptr + 60)) = packet.AccessoryRType;
                *((uint*) (ptr + 64)) = packet.AccessoryLType;
                *((uint*) (ptr + 68)) = packet.MountType;
                *((uint*)(ptr + 72)) = packet.Unknown70;
                *((uint*)(ptr + 76)) = packet.MountArmor;
                *((ushort*)(ptr + 80)) = packet.Life;
                *((ushort*)(ptr + 82)) = packet.MobLevel;
                *((ushort*)(ptr + 84)) = packet.Hair;
                *((ushort*)(ptr + 86)) = packet.PositionX;
                *((ushort*)(ptr + 88)) = packet.PositionY;
                *(ptr + 90) = packet.Direction;
                *(ptr + 91) = packet.Action;
                *((ushort*) (ptr + 92)) = packet.Unknown86;
                *((uint*) (ptr + 94)) = packet.Unknown88;
                *(ptr + 98) = packet.Rebirth;
                *((ushort*) (ptr + 99)) = packet.Level;
                *((uint*)(ptr + 102)) = packet.Away;
                *(ptr + 119) = (byte) packet.Nobility;
                *((ushort*)(ptr + 123)) = packet.ArmorColor;
                *((ushort*)(ptr + 125)) = packet.ShieldColor;
                *((ushort*)(ptr + 127)) = packet.HelmetColor;
                *((byte*)(ptr + 133)) = packet.MountPlus;
                *((uint*)(ptr + 139)) = packet.MountColor;
                *((PlayerTitle*)(ptr + 167)) = packet.Title;
                if (packet.Boss)
                    *((byte*)(ptr + 181)) = 1;                    
                *((uint*)(ptr + 182)) = packet.HelmetArtifactType;
                *((uint*)(ptr + 186)) = packet.ArmorArtifactType;
                *((uint*)(ptr + 190)) = packet.WeaponLArtifactType;
                *((uint*)(ptr + 194)) = packet.WeaponRArtifactType;
                *((byte*)(ptr + 210)) = packet.Profession;
                PacketBuilder.AppendNetStringPacker(ptr + 218, packet.Strings);
                if (packet.Effect3 != 0) *((ulong*)(ptr + buffer.Length - 16)) = packet.Effect3;
            }
            return buffer;
        }
    }
}
