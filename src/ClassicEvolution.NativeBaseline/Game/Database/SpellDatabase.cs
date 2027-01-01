using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MySqlHandler;

namespace Albetros.Game
{
    public enum LeftToAdd : ushort
    {
        Bless = 9876,
        //----------
        SummonGuard = 4000,
        SummonBat = 4010,
        SummonBatBoss = 4020,
        BloodyBat = 4050,
        FireEvil = 4060,
        Skeleton = 4070
    }
    public class SpellSort
    {
        public const byte
            Damage = 1,
            Heal = 2,
            MultiWeaponSkill = 4,
            Circle = 5,
            XP = 6,
            Revive = 7,
            XPIncrease = 11,
            Dash = 12,
            Linear = 14,
            SingleWeaponSkill = 16,
            Specials = 19,
            ManaAdd = 20,
            Summon = 23,
            HPPercentDecrease = 26,
            Spook = 30,
            WarCry = 31,
            Ride = 32;
    }
    public class SpellTarget
    {
        public const byte
            Magic = 0,
            EntitiesOnly = 1,
            Self = 2,
            AroundCoordonates = 4,
            Sector = 8,//power % 1000 = sector angle
            AutoAttack = 16,
            PlayersOnly = 32;
    }
    public class SpellInformation
    {
        public ushort ID;
        public byte Level;

        public bool CanKill;
        public byte Sort;
        public bool OnlyGround;
        public bool Multi;
        public byte Target;

        public ushort UseMana;
        public byte UseStamina;
        public byte UseArrows;

        public byte Percent;
        public int Sector;

        public int Duration;

        public ushort Range;
        public ushort Distance;

        public ushort Power;
        public float PowerPercent;
        public bool RestoreFullHealth { get; private set; }

        internal void SetDatabasePower(int rawPower)
        {
            bool restore = rawPower == -32768 && ID == 1105 && Level == 0 &&
                Sort == SpellSort.Heal && Target == SpellTarget.Self && !Multi && NeedXP == 1;
            if (!restore && (rawPower < 0 || rawPower > ushort.MaxValue))
                throw new System.IO.InvalidDataException(
                    "spellinfo type=" + ID + " level=" + Level +
                    " column=power value=" + rawPower + " outside supported contract");
            RestoreFullHealth = restore;
            Power = restore ? (ushort)0 : checked((ushort)rawPower);
            PowerPercent = restore ? 0f : (Power == 0 ? 1f : (float)(Power % 1000) / 100);
        }

        internal uint RestoreAmount(uint health, uint maxHealth)
        {
            return RestoreFullHealth && health > 0 && health < maxHealth
                ? maxHealth - health : 0u;
        }

        public ulong Status;

        public uint NeedExperience;
        public byte NeedLevel;
        public byte NeedXP;

        internal uint NativeWeaponSubtype;
        internal int NativeStatusData0;
        // BladeFlurry: 300 percent on monsters, status_data0 = 30200 on players (text of the client, MagicEffect.ini 116100).
        internal SpellInformation AgainstPlayers()
        {
            var other = (SpellInformation)MemberwiseClone();
            if (NativeStatusData0 > 0) other.SetDatabasePower(NativeStatusData0);
            return other;
        }
        // Canyon cq_magictype intone_speed, active_times, data, delay_ms, coldtime. Times in milliseconds.
        internal int NativeIntone, NativeActiveTimes, NativeData, NativeDelay, NativeColdTime;
        public ushort WeaponSubtype;
        public ushort OnlyWithThisWeaponSubtype;
        public ushort NextSpellID;
    }
    /// <summary>
    /// Ripped from TrinityCo Source. Basically just saves me recording all the correct enums and subtypes for binary spell database!
    /// </summary>
    public class SpellTable
    {
        internal static ushort SpellDistance(ushort id, ushort distance)
        {
            // Canyon compares the inclusive tile distance directly for both steed skills.
            if (id == 7002 || id == 7003 || distance < 4) return distance;
            return (ushort)(distance - 1);
        }

        public static Core.Util.SafeDictionary<ushort, Core.Util.SafeDictionary<byte, SpellInformation>> SpellInformations = new Core.Util.SafeDictionary<ushort, Core.Util.SafeDictionary<byte, SpellInformation>>(100000);
        public static Core.Util.SafeDictionary<ushort, ushort> WeaponSpells = new Core.Util.SafeDictionary<ushort, ushort>(100);
        // 5987 magictype, columns named by Canyon cq_magictype. Keep SQL ranks authoritative.
        // Import-Albetros contains only ranks 1..4. Canyon cq_magictype 10309
        // supplies rank zero. Apply the loader's distance adjustment (10 - 1).
        internal static void AddChainBoltRank()
        {
            if (!SpellInformations.ContainsKey(10309))
                SpellInformations.Add(10309, new Core.Util.SafeDictionary<byte, SpellInformation>(5));
            var ranks = SpellInformations[10309];
            if (ranks.ContainsKey(0)) return;
            var bolt = new SpellInformation {
                ID = 10309, Sort = 37, CanKill = true, Multi = true, Percent = 100,
                Range = 4, Sector = 80, Distance = 9, NeedXP = 1, Status = 88,
                Duration = 30, NeedExperience = 628464, NeedLevel = 40
            };
            bolt.SetDatabasePower(275);
            ranks.Add(0, bolt);
        }

        // Canyon cq_magictype rows 10310..10314, using the SQL loader's distance and sector rules.
        internal static void AddPureRanks()
        {
            // Canyon 10313/10327-30, FullBackup use_item 50 and use_item_num 1.
            int[] starPower = {30100,30104,30108,30113,30120};
            ushort[] starDistance = {14,15,16,17,17}; // same distance adjustment as the reader
            uint[] starExp = {250000,450000,650000,850000,0};
            // Canyon 10312,10335-38 and 10310,10314,10320-22. Albetros lacks status_data0/1.
            byte[] levels = {40,50,70,90,110};
            ushort[] mana = {80,123,169,280,405}, distance = {9,11,13,14,14};
            int[] shield = {1200,2800,5200,8000,12000}, seconds = {30,35,40,50,60};
            int[] blade = {2500,3500,5000,7000,10000};
            // Canyon 10315-19 and 6012-16. FullBackup charges 50 for Whirl
            // and stores Counter-Kill as sort 5 with power 1.
            ushort[] radius = {3,3,4,4,5};
            int[] whirlPower = {30105,30110,30110,30115,30115};
            uint[] whirlExp = {191500,758600,1564500,3685000,0};
            int[] counterPower = {30020,30028,30036,30042,30050};
            byte[] counterLevels = {70,90,110,120,0};
            uint[] counterExp = {5400,12000,16500,27000,0};
            uint[] waterExp = {950,1190,1442,1690,0}, fireExp = {28028389,56976183,136801964,298009073,0};
            for (byte i = 0; i < levels.Length; i++)
            {
                AddMissingPureRank(new SpellInformation { ID=10313, Level=i, Sort=38, CanKill=true,
                    Range=(ushort)(11+i), Sector=220+20*i, Distance=starDistance[i], NeedExperience=starExp[i],
                    NeedLevel=levels[i], WeaponSubtype=500, OnlyWithThisWeaponSubtype=500 },starPower[i]);
                var star = SpellInformations[10313][i];
                star.NativeIntone = 500;
                star.Percent = 90;
                star.UseArrows = 1;
                star.UseStamina = 50;
                AddMissingPureRank(new SpellInformation { ID=10315, Level=i, Sort=40, CanKill=true, Multi=true,
                    Target=4, Percent=100, Range=radius[i], Distance=17, NeedExperience=whirlExp[i],
                    NeedLevel=levels[i] },whirlPower[i]);
                SpellInformations[10315][i].UseStamina = 30;
                AddMissingPureRank(new SpellInformation { ID=6003, Level=i, Target=16, Distance=17,
                    NeedExperience=counterExp[i], NeedLevel=counterLevels[i] },counterPower[i]);
                var counter = SpellInformations[6003][i];
                counter.Sort = 29;
                counter.Percent = 30;
                counter.NativeColdTime = 15000;
                counter.SetDatabasePower(counterPower[i]);

                AddMissingPureRank(new SpellInformation { ID=30000, Level=i, Sort=6, Target=1, UseMana=mana[i],
                    Percent=100, Distance=17, Status=94, NeedExperience=waterExp[i], NeedLevel=levels[i], UseStamina=30 },0);
                var azure = SpellInformations[30000][i];
                azure.NativeStatusData0 = shield[i];
                azure.Duration = seconds[i];
                AddMissingPureRank(new SpellInformation { ID=10310, Sort=1, Level=i, CanKill=true, UseMana=100,
                    Percent=70, Distance=distance[i], NeedExperience=fireExp[i], NeedLevel=levels[i], UseStamina=30 },blade[i]);
                // FullBackup rows 10320-22 charge 2500-5000 MP and 100 stamina.
                var heaven = SpellInformations[10310][i];
                heaven.UseMana = 100;
                heaven.UseStamina = 30;
            }
            AddMissingPureRank(new SpellInformation { ID=10311, Sort=41, CanKill=true, Target=8, NeedXP=3 },0);
        }

        private static void AddMissingPureRank(SpellInformation spell, int power)
        {
            if (!SpellInformations.ContainsKey(spell.ID))
                SpellInformations.Add(spell.ID,new Core.Util.SafeDictionary<byte,SpellInformation>(10));
            var ranks = SpellInformations[spell.ID];
            if (ranks.ContainsKey(spell.Level)) return;
            spell.SetDatabasePower(power);
            ranks.Add(spell.Level,spell);
        }

        // Canyon cq_magictype 11650-11654, ProcessFanAsync uses Distance + 2.
        internal static void AddWaveRanks()
        {
            if (!SpellInformations.ContainsKey(11650))
                SpellInformations.Add(11650, new Core.Util.SafeDictionary<byte, SpellInformation>(5));
            var ranks = SpellInformations[11650];
            int[] powers = { 30280, 30300, 30310, 30330, 30350 };
            uint[] experience = { 900000, 3500000, 8000000, 12000000, 0 };
            byte[] levels = { 70, 80, 90, 100, 0 };
            for (byte i = 0; i < powers.Length; i++)
            {
                if (ranks.ContainsKey(i)) { ranks[i].NativeWeaponSubtype = 613; continue; }
                var wave = new SpellInformation {
                    ID = 11650, Level = i, Sort = 69, CanKill = true, OnlyGround = true,
                    Target = 4, Percent = 100, Range = 12, Distance = 15, NeedXP = 2,
                    NativeWeaponSubtype = 613, UseStamina = 30,
                    NeedExperience = experience[i], NeedLevel = levels[i]
                };
                wave.SetDatabasePower(powers[i]);
                ranks.Add(i, wave);
            }
        }

        // Canyon cq_magictype 11590-11594, 11600-11604, 11610, 11620, 11660-11664, 11670-11674. Distance as in the row, like the Wave.
        // Status is the number of Canyon, one above the client's; its row of BladeFlurry repeats 146.
        internal static void AddKnifeRanks()
        {
            uint[] buffExp = { 37056, 66011, 116140, 192800, 0 }, hitExp = { 900000, 3500000, 8000000, 12000000, 0 };
            byte[] spark = { 50, 60, 70, 80, 0 }, storm = { 100, 105, 110, 115, 0 }, mortal = { 40, 60, 80, 100, 0 }, focus = { 90, 95, 100, 110, 0 };
            int[] targets = { 4, 4, 5, 5, 6 }, mortalPower = { 30400, 30430, 30450, 30480, 30500 };
            int[] focusPower = { 30250, 30260, 30280, 30300, 30320 }, focusTime = { 60, 80, 100, 120, 150 };
            AddKnifeRank(new SpellInformation { ID = 11620, Sort = 6, Target = 2, Percent = 100, Status = 146, NeedLevel = 40 }, 0);
            AddKnifeRank(new SpellInformation { ID = 11610, Sort = 68, CanKill = true, OnlyGround = true, Multi = true, Percent = 100,
                Duration = 45, Range = 12, Distance = 20, Status = 146, NeedLevel = 40, NeedXP = 1,
                NativeStatusData0 = 30200, NativeData = 50, NativeColdTime = 1000 }, 30300);
            for (byte i = 0; i < 5; i++)
            {
                AddKnifeRank(new SpellInformation { ID = 11590, Level = i, Sort = 67, Target = 2, Percent = (byte)(22 + 2 * i),
                    Duration = 1000000, Range = 5, Distance = 12, Status = 147, NeedExperience = buffExp[i], NeedLevel = spark[i],
                    NativeActiveTimes = targets[i], NativeData = 80 }, 0);
                AddKnifeRank(new SpellInformation { ID = 11600, Level = i, Sort = 21, CanKill = true, OnlyGround = true, Percent = 100,
                    Range = 4, Distance = 10, NeedExperience = hitExp[i], NeedLevel = storm[i],
                    NativeData = 1058, NativeDelay = 500, NativeColdTime = 20000 }, 30140 + 10 * i);
                AddKnifeRank(new SpellInformation { ID = 11660, Level = i, Sort = 1, CanKill = true, Percent = 100, Distance = 15,
                    UseStamina = 15, NeedXP = 2, NeedExperience = hitExp[i], NeedLevel = mortal[i] }, mortalPower[i]);
                AddKnifeRank(new SpellInformation { ID = 11670, Level = i, Sort = 6, Target = 2, Percent = 100, Duration = focusTime[i],
                    Distance = 15, Status = 29, NeedXP = 2, NeedExperience = buffExp[i], NeedLevel = focus[i], NativeIntone = 5000 }, focusPower[i]);
            }
        }

        private static void AddKnifeRank(SpellInformation spell, int power)
        {
            AddMissingPureRank(spell, power);
            // Database rows already have the ordinary fields, but the loader has no native columns.
            var rank = SpellInformations[spell.ID][spell.Level];
            rank.NativeWeaponSubtype = 613;
            rank.NativeIntone = spell.NativeIntone;
            rank.NativeStatusData0 = spell.NativeStatusData0;
            rank.NativeActiveTimes = spell.NativeActiveTimes;
            rank.NativeData = spell.NativeData;
            rank.NativeDelay = spell.NativeDelay;
            rank.NativeColdTime = spell.NativeColdTime;
        }

        internal static void AddTrojanRanks()
        {
            // BreathFocus
            AddTrojanRank(11960, 0, 5, 100, 20243, 15, 0);
            AddTrojanRank(11960, 1, 6, 100, 60000, 30, 0);
            AddTrojanRank(11960, 2, 7, 100, 100000, 45, 0);
            AddTrojanRank(11960, 3, 8, 100, 150000, 60, 0);
            AddTrojanRank(11960, 4, 9, 100, 200000, 70, 0);
            AddTrojanRank(11960, 5, 10, 100, 300000, 80, 0);
            AddTrojanRank(11960, 6, 11, 100, 500000, 90, 0);
            AddTrojanRank(11960, 7, 12, 100, 750000, 100, 0);
            AddTrojanRank(11960, 8, 14, 100, 1000000, 110, 0);
            AddTrojanRank(11960, 9, 20, 100, 0, 0, 0);
            // SuperCyclone
            AddTrojanRank(11970, 0, 30020, 100, 0, 0, 0);
            // FatalCross
            AddTrojanRank(11980, 0, 30085, 100, 300000, 40, 0);
            AddTrojanRank(11980, 1, 30090, 100, 1000000, 70, 0);
            AddTrojanRank(11980, 2, 30095, 100, 5000000, 80, 0);
            AddTrojanRank(11980, 3, 30100, 100, 10000000, 90, 0);
            AddTrojanRank(11980, 4, 30105, 100, 50000000, 100, 0);
            AddTrojanRank(11980, 5, 30110, 100, 100000000, 110, 0);
            AddTrojanRank(11980, 6, 30115, 100, 0, 0, 0);
            // MortalStrike
            AddTrojanRank(11990, 0, 30185, 30, 20243, 15, 30200);
            AddTrojanRank(11990, 1, 30190, 31, 60000, 30, 30210);
            AddTrojanRank(11990, 2, 30195, 32, 100000, 45, 30220);
            AddTrojanRank(11990, 3, 30200, 33, 150000, 60, 30230);
            AddTrojanRank(11990, 4, 30205, 34, 200000, 70, 30240);
            AddTrojanRank(11990, 5, 30210, 35, 300000, 80, 30250);
            AddTrojanRank(11990, 6, 30215, 36, 500000, 90, 30260);
            AddTrojanRank(11990, 7, 30220, 37, 750000, 100, 30270);
            AddTrojanRank(11990, 8, 30225, 38, 1000000, 110, 30280);
            AddTrojanRank(11990, 9, 30230, 42, 0, 0, 30300);
        }

        private static void AddTrojanRank(ushort id, byte level, int power, byte percent,
            uint experience, byte requiredLevel, int statusData0)
        {
            if (!SpellInformations.ContainsKey(id))
                SpellInformations.Add(id, new Core.Util.SafeDictionary<byte, SpellInformation>(10));
            var ranks = SpellInformations[id];
            if (ranks.ContainsKey(level)) return;
            var spell = new SpellInformation {
                ID = id, Level = level, Percent = percent, NeedExperience = experience,
                NeedLevel = requiredLevel, NativeStatusData0 = statusData0
            };
            switch (id)
            {
                case 11960:
                    spell.Sort = 70;
                    spell.Target = 8;
                    break;
                case 11970:
                    spell.Sort = 6;
                    spell.Target = 2;
                    spell.Status = 150;
                    spell.Duration = 40;
                    spell.NeedXP = 1;
                    break;
                case 11980:
                    spell.Sort = 71;
                    spell.Target = 4;
                    spell.CanKill = spell.OnlyGround = spell.Multi = true;
                    spell.Range = 2;
                    spell.Distance = 17; // Albetros caps client distance 26.
                    spell.UseStamina = 25;
                    spell.NativeWeaponSubtype = 61614614;
                    break;
                case 11990:
                    spell.Sort = 69;
                    spell.Target = 8;
                    spell.CanKill = spell.OnlyGround = true;
                    spell.Range = 5;
                    spell.NativeWeaponSubtype = 61614614;
                    break;
            }
            spell.Sector = spell.Range * 20;
            spell.SetDatabasePower(power);
            ranks.Add(level, spell);
        }

        // The stamina of a skill: that of its row, but for two.
        internal static byte StaminaOf(ushort skill, byte row)
        {
            if (skill == 6002) return 35; // 5987 MagicEffect 60020-4
            // Dash costs nothing in the row of the client, of Albetros and of Canyon. Owner, 24 Dec: it costs stamina, "for the balance";
            // as much as FastBlade and ScentSword in the client.
            return skill == 1051 ? (byte)20 : row;
        }

        public static void Load()
        {
            MySqlCommand command = new MySqlCommand(MySqlCommandType.SELECT);
            command.Select("spellinfo");
            MySqlReader reader = new MySqlReader(command);
            while (reader.Read())
            {
                SpellInformation spell = new SpellInformation();
                spell.ID = reader.ReadUInt16("type");
                spell.Sort = reader.ReadByte("sort");
                spell.CanKill = reader.ReadBoolean("crime");
                spell.OnlyGround = reader.ReadBoolean("ground");
                spell.Multi = reader.ReadBoolean("multi");
                spell.Target = reader.ReadByte("target");
                spell.Level = reader.ReadByte("level");
                spell.UseMana = reader.ReadUInt16("use_mp");
                spell.UseStamina = StaminaOf(spell.ID, reader.ReadByte("use_ep"));
                if (spell.ID == 9000) spell.NativeIntone = reader.ReadInt32("intone_speed");
                if(reader.ReadByte("use_item") == 50)
                    spell.UseArrows = reader.ReadByte("use_item_num");
                int rawPower = reader.ReadInt32("power");
                spell.Percent = reader.ReadByte("percent");
                spell.Duration = reader.ReadInt32("step_secs");
                spell.Range = reader.ReadUInt16("range");
                spell.Sector = spell.Range * 20;
                spell.Distance = SpellDistance(spell.ID, reader.ReadUInt16("distance"));
                spell.Status = reader.ReadUInt64("status");
                spell.NeedExperience = reader.ReadUInt32("need_exp");
                spell.NeedLevel = reader.ReadByte("need_level");
                spell.WeaponSubtype = spell.OnlyWithThisWeaponSubtype = reader.ReadUInt16("weapon_subtype");
                spell.NextSpellID = reader.ReadUInt16("next_magic");
                spell.NeedXP = reader.ReadByte("use_xp");
                spell.SetDatabasePower(rawPower);
                if (SpellInformations.ContainsKey(spell.ID))
                {
                    SpellInformations[spell.ID].Add(spell.Level, spell);
                }
                else
                {
                    SpellInformations.Add(spell.ID, new Core.Util.SafeDictionary<byte, SpellInformation>(10));
                    SpellInformations[spell.ID].Add(spell.Level, spell);
                }
                if (spell.Distance > 17)
                    spell.Distance = 17;
                if (spell.WeaponSubtype != 0)
                {
                    switch (spell.ID)
                    {
                        case 5010:
                        case 7020:
                        case 1290:
                        case 1260:
                        case 5030:
                        case 5040:
                        case 7000:
                        case 7010:
                        case 7030:
                        case 7040:
                        case 1250:
                        case 5050:
                        case 5020:
                        case 10490:
                        case 1300:
                            if (spell.Distance >= 3)
                                spell.Distance = 3;
                            if (spell.Range > 3)
                                spell.Range = 3;
                            if (!WeaponSpells.ContainsKey(spell.WeaponSubtype))
                            {
                                WeaponSpells.Add(spell.WeaponSubtype, spell.ID);
                            }
                            break;
                    }
                }
            }
            AddChainBoltRank();
            AddPureRanks();
            AddTrojanRanks();
            AddWaveRanks();
            AddKnifeRanks();
            Kernel.WriteLine("Loaded a total of " + SpellInformations.Count + " spells from database");
        }
    }
}
