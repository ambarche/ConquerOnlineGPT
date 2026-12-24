using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Calculations
{
    public partial class Damage
    {
        public static int MeleeDamage(Monster attacker, Player attacked, SpellInformation spell = null)
        {
            if (attacked.ContainsFlag1(Core.Enum.Effect1.Vortex))
                return 1;
            double dmg = Kernel.RND.Next(attacker.BaseMonster.MinAtk, attacker.BaseMonster.MaxAtk);
            dmg *= .85;

            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            Structures.StatusInfo inf;
            if (attacked.HasStatus(Core.Enum.StatusType.Defense1))
                if (attacked.QueryStatus(Core.Enum.StatusType.Defense1).GetInfo(out inf))
                    dmg -= (dmg * inf.Power) / 100;

            if (attacked.HasStatus(Core.Enum.StatusType.DefensePotion))
                if (attacked.QueryStatus(Core.Enum.StatusType.DefensePotion).GetInfo(out inf))
                    dmg -= (dmg * inf.Power) / 100;   
            dmg -= attacked.PhysicalDefense;
            dmg *= 1 - attacked.TortisePercentage;
            dmg *= 1 - attacked.BlessedPercentage;
           

            dmg += attacker.FinalDmgPlus - attacked.FinalDmgReduct;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int MagicDamage(SpellInformation spell, Monster attacker, Player attacked)
        {
            if (attacked.ContainsFlag1(Core.Enum.Effect1.Vortex))
                return 1;
            double dmg = spell.Power;
            dmg += attacker.BaseMonster.MaxAtk;
            dmg *= .84;         
            dmg *= 1 - attacked.MagicDefencePercentage;
            dmg -= attacked.MagicDefense;
            dmg *= 1 - attacked.TortisePercentage;
            dmg *= 1 - attacked.BlessedPercentage;
            dmg += attacker.FinalMagicDmgPlus - attacked.FinalMagicDmgReduct;
            if (dmg < 1)
                dmg = 1;
            if (!PercentSuccess(spell.Percent))
                dmg = 0;
            return (int)dmg;
        }
        public static int ArcherDamage(SpellInformation spell, Monster attacker, Player attacked)
        {
            double dmg = Kernel.RND.Next(attacker.BaseMonster.MinAtk, attacker.BaseMonster.MaxAtk);
            dmg *= .84;
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= 1 - (attacked.Dodge * .01);
            dmg *= 1 - attacked.TortisePercentage;
            dmg *= 1 - attacked.BlessedPercentage;
            dmg += attacker.FinalDmgPlus - attacked.FinalDmgReduct;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
    }
}
