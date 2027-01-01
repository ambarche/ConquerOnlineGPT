using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game
{
    public partial class Structures
    {
        public struct DropRule
        {
            public int RuleID;
            public uint ItemID;
            public double Chance;
            public int MaxCount;
        }
        public struct MonsterInfo
        {
        public int MagicDefense;
            public uint Mesh, BornAction;
            internal uint Id; // the number in monsterinfos, 0 for one that a command made
            public uint MaxHp;
            public bool Boss, Wander;
            public byte Accuracy, Dodge, Level, ExtraExp, BattleLev;
            public int Mdmg, Defence, MinAtk, MaxAtk, AttackRange, AttackSpeed, ViewRange, AttackType, SkillID;
            public string Name;
            public int MagicType, MagicAccuracy;
            public List<ushort> Skills;
            public List<DropRule> DropRules;
            public MonsterInfo(uint mesh, uint hp, byte level, string name)
            {
                Id = 0; Mesh = mesh;
                MaxHp = hp;
                BornAction = 315;
                MagicType = 0;
                MagicAccuracy = 100;
                Level = level;
                ExtraExp = 100;
                BattleLev = 0;
                AttackRange = 1;
                AttackSpeed = 0;
                ViewRange = 18;
                AttackType = 2;
                SkillID = 0;
                Name = name;
                Mdmg = 100;
                Boss = false;
                Wander = false;
                MinAtk = 10;
                MaxAtk = 100;
                Accuracy = 80;
                Dodge = 20;
                Defence = 0; MagicDefense = 0;
                Skills = new List<ushort>();
                DropRules = new List<DropRule>();
            }

        }
    }
}
