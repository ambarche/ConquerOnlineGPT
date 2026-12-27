using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game
{
    public partial class Structures
    {
        public struct Itemtype
        {
            public uint Id;
            public string Name; // maybe not?

            public struct RequirementStruct
            {
                public byte Profession;
                public byte WeaponSkill;
                public byte Level;
                public byte Sex;
                public ushort Strength;
                public ushort Agility;
                public ushort Vitality;
                public ushort Spirit;
            }

            public RequirementStruct Requirements;
            //public byte RequireProfession;
            //public byte RequireWeaponSkill;
            //public byte RequireLevel;
            //public byte RequireSex;
            //public ushort RequireStrength;
            //public ushort RequireAgility;
            //public ushort RequireVitality;
            //public ushort RequireSpirit;
            public byte Monopoly; // not sure why TQ called it this
            public ushort Weight;
            public uint Price;
            public uint ActionId; // used for TQ's action system
            public ushort AttackMax;
            public ushort AttackMin;
            public short Defense; // allow negative
            public short Agility; // allow negative
            public short Dodge; // allow negative
            public short Life; // allow negative
            public short Mana; // allow negative
            public ushort Amount;
            public ushort AmountLimit;
            public byte Ident; // apparently TQ planned on using some sort of identification system?
            public byte Gem1;
            public byte Gem2;
            public ushort Magic1; // weapon magic (rebirth weapons)
            public byte Magic2;
            public byte Magic3; // item addition (+9)
            public int Data;
            public ushort MagicAttack;
            public ushort MagicDefense;
            public ushort AttackRange;
            public ushort AttackSpeed;
            public byte FrayMode;
            public byte RepairMode;
            public byte TypeMask;
            public uint EMoneyPrice; // CP price
            public uint Unknown1, Unknown2, CriticalStrike, SkillCriticalStrike, Immunity,
                        Penetration, Block, Breakthrough, Counteraction,
                        ResistMetal, ResistWood, ResistWater, ResistFire, ResistEarth;

            // TS1 owner override for UseItem's City Scrolls, regardless of import source.
            internal static bool IsCityGate(uint id) { return id >= 1060020 && id <= 1060024; }
            private uint importedStackLimit;
            public uint StackLimit
            {
                get { return IsCityGate(Id) ? 5u : importedStackLimit; }
                set { importedStackLimit = value; }
            }

            public string TypeName;
            public string Description;
            public uint NameColor;
            public uint DragonSoulPhase;
            public uint DragonSoulReq;
        }

        // Decision of the owner, 2026-12-23: the classes here are Trojan, Warrior, Archer, Ninja and Taoist (Water, Fire).
        // Monk, Pirate and Dragon-Warrior are set aside, not deleted: rows, scripts and code stay as they were, the list is
        // in docs/closed-classes.md, and only a GM reaches them, with commands. Closed = false brings everything back.
        internal static class ClosedClasses
        {
            internal static readonly bool Closed = true;
            // Beads, frock, headband; rapier, pistol, coat and two hats; nunchaku, suit and hood. Then the two Monk packs.
            private static readonly HashSet<uint> Kinds = new HashSet<uint> { 136, 143, 610, 139, 144, 145, 611, 612, 138, 148, 617 };
            private static readonly HashSet<uint> Packs = new HashSet<uint> { 720946, 720947 };
            private static readonly HashSet<ushort> Skills = new HashSet<ushort> {
                10381, 10390, 10395, 10400, 10405, 10410, 10415, 10420, 10421, 10422, 10423, 10424, 10425, 10430, 10490, // Monk
                11030, 11040, 11050, 11060, 11070, 11100, 11110, 11120, 11130, 11140, // Pirate
                12120, 12130, 12140, 12160, 12170, 12200, 12210, 12220, 12230, 12240, 12270, 12280, 12290, 12300, 12320, 12330, 12340, 12350 }; // Dragon-Warrior
            internal static bool Job(uint profession) { return Closed && profession >= 60 && profession < 90; }
            internal static bool Item(uint type)
            {
                Itemtype row;
                return Closed && (Kinds.Contains(type / 1000) || Packs.Contains(type) ||
                    Kernel.Itemtypes != null && Kernel.Itemtypes.TryGetValue(type, out row) && Job(row.Requirements.Profession));
            }
            internal static bool Skill(ushort id) { return Closed && Skills.Contains(id); }
            internal static bool Teacher(uint npc) { return Closed && npc == 8314; }
            internal static bool Open(Player user) { return !Closed || user.Permission == Albetros.Core.Enum.PlayerPermission.GM; }
        }
    }
}
