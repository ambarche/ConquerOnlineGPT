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
                        Penetration, Block, Breakthrough, Counteraction, StackLimit,
                        ResistMetal, ResistWood, ResistWater, ResistFire, ResistEarth;

            public string TypeName;
            public string Description;
            public uint NameColor;
            public uint DragonSoulPhase;
            public uint DragonSoulReq;
        }
    }
}
