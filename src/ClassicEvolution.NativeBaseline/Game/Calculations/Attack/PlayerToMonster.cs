using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Calculations
{
    public partial class Damage
    {
        public static int GetLevelBonus(int l1, int l2)
        {
            int num = l1 - l2;
            int bonus = 0;
            if (num >= 3)
            {
                num -= 3;
                bonus = 1 + (num / 5);
            }
            return bonus;
        }
        // zf5517 Battle System.cs CalcDamageUser2Monster/GetNameType:
        // attack-level cap 120; green-name threshold >=3; brackets 3-5,6-10,11-20,21+.
        internal static int Zf5517PhysicalLevelAttack(int attack, int attackerLevel, int monsterLevel)
        {
            int delta = Math.Min(attackerLevel, 120) - monsterLevel;
            if (delta >= 3 && delta <= 5) return (int)(attack * 1.5);
            if (delta > 5 && delta <= 10) return attack * 2;
            if (delta > 10 && delta <= 20) return (int)(attack * 2.5);
            if (delta > 20) return attack * 3;
            return attack;
        }
        public static int MeleeDamage(Player attacker, Monster attacked, SpellInformation spell = null)
        {
            double dmg = Kernel.RND.Next(attacker.MinimumAttack, attacker.MaximumAttack);
            dmg *= attacker.DragonPercentage + 1;
            Structures.StatusInfo inf;
            if (attacker.HasStatus(Core.Enum.StatusType.Attack))
                if (attacker.QueryStatus(Core.Enum.StatusType.Attack).GetInfo(out inf))
                    dmg += (dmg * inf.Power) / 100;
            if (attacker.HasStatus(Core.Enum.StatusType.AttackPotion))
                if (attacker.QueryStatus(Core.Enum.StatusType.AttackPotion).GetInfo(out inf))
                    dmg += (dmg * inf.Power ) / 100; 
            if (!attacked.Boss)
            {
                if (attacker.ContainsFlag1(Core.Enum.Effect1.Superman))
                    dmg *= 9.9;
                else if (attacker.ContainsFlag1(Core.Enum.Effect1.FatalStrike))
                    dmg *= 4.5;
                else if (attacker.ContainsFlag2(Core.Enum.Effect2.Oblivion))
                    dmg *= 1.9;
                dmg = Zf5517PhysicalLevelAttack((int)dmg, attacker.Level, attacked.BaseMonster.Level);
            }
            else
                dmg *= 2;
           
            dmg -= attacked.BaseMonster.Defence;
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= FocusFactor(attacker, spell);
            dmg += attacker.FinalDmgPlus - attacked.FinalDmgReduct;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        // zf5517 CalcMagicPower: QueryPower >30000 is encoded %; else flat bonus.
        // MagicDefense/reduction are deliberately NOT faked by this partial overlay.
        internal static int Zf5517SpellMagicAttack(int attack, int power)
        {
            if (power < 0 || power > ushort.MaxValue)
                throw new ArgumentOutOfRangeException("power");
            if (power > 30000)
                return (int)(attack * ((power - 30000) / 100f));
            return attack + (short)power;
        }
        public static int MagicDamage(SpellInformation spell, Player attacker, Monster attacked)
        {
            double dmg = Zf5517SpellMagicAttack(attacker.MagicAttack, spell.Power);
            dmg *= 1 + attacker.PhoenixPercentage;
            if (!attacked.Boss)
            {
                var deltaLevel = attacker.Level - attacked.BaseMonster.Level;
                if (deltaLevel > 3)
                {
                    if (deltaLevel >= 3 && deltaLevel <= 5)
                        dmg *= 1.5;
                    else
                    {
                        dmg *= 1 + (.6 * deltaLevel / 5);
                    }
                }
            }
            else
                dmg *= 3;
            dmg += attacker.FinalMagicDmgPlus - attacked.FinalMagicDmgReduct;
            if (dmg < 1)
                dmg = 1;
            if (!PercentSuccess(spell.Percent))
                dmg = 0;
            return (int)dmg;
        }
        public static int ArcherDamage(SpellInformation spell, Player attacker, Monster attacked)
        {
            double dmg = Kernel.RND.Next(attacker.MinimumAttack, attacker.MaximumAttack);
            dmg *= 1 + attacker.DragonPercentage; 
            Structures.StatusInfo inf;
            if (attacker.HasStatus(Core.Enum.StatusType.Attack))
                if (attacker.QueryStatus(Core.Enum.StatusType.Attack).GetInfo(out inf))
                    dmg += (dmg * inf.Power ) / 100;
            if (attacker.HasStatus(Core.Enum.StatusType.AttackPotion))
                if (attacker.QueryStatus(Core.Enum.StatusType.AttackPotion).GetInfo(out inf))
                    dmg += (dmg * inf.Power ) / 100;
            if (!attacked.Boss)
            {
                if (attacker.ContainsFlag1(Core.Enum.Effect1.Superman))
                    dmg *= 9.9;
                var deltaLevel = attacker.Level - attacked.BaseMonster.Level;
                if (deltaLevel > 3)
                {
                    if (deltaLevel >= 3 && deltaLevel <= 5)
                        dmg *= 1.5;
                    else
                    {
                        dmg *= 1 + (.7 * deltaLevel / 5);
                    }
                }
            }
            else
                dmg *= 3;      
           
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= FocusFactor(attacker, spell);

            dmg *= attacked.BaseMonster.Dodge * .01;

            dmg += attacker.FinalDmgPlus - attacked.FinalDmgReduct;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
    }
}
