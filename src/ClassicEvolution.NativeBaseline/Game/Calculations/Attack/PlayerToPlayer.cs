using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Calculations
{
    public partial class Damage
    {        
        public static int MeleeDamage(Player attacker, Player attacked, SpellInformation spell = null)
        {
            double dmg = Kernel.RND.Next(attacker.MinimumAttack, attacker.MaximumAttack);
            dmg *= 1 + attacker.DragonPercentage;//increase by dragons
            if (attacker.ContainsFlag1(Core.Enum.Effect1.Superman))
                dmg *= 1.9;
            dmg -= attacked.PhysicalDefense;//reduce by base def
            dmg *= 1 - attacked.TortisePercentage;
            dmg *= 1 - attacked.BlessedPercentage;

            Structures.StatusInfo inf;
            if (attacked.HasStatus(Core.Enum.StatusType.Defense1))
                if (attacked.QueryStatus(Core.Enum.StatusType.Defense1).GetInfo(out inf))
                    dmg -= dmg * (inf.Power % 100) / 100; // the original: (dmg * power % 100) / 100, always less than 1
            if (attacker.HasStatus(Core.Enum.StatusType.Attack))
                if (attacker.QueryStatus(Core.Enum.StatusType.Attack).GetInfo(out inf))
                    dmg += dmg * (inf.Power % 100) / 100;
            //increase by attacker stig
            //check for lucky time double dmg
            //reduce by attacked bless
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= FocusFactor(attacker, spell);
            dmg += attacker.FinalDmgPlus - attacked.FinalDmgReduct;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg; 
        }
        public static int MagicDamage(SpellInformation spell, Player attacker, Player attacked)
        {
            double dmg = attacker.MagicAttack;
            dmg *= .65;
            dmg *= 1 - attacked.MagicDefencePercentage;
            dmg += spell.Power;
            dmg *=  1 + attacker.PhoenixPercentage;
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
        public static int ArcherDamage(SpellInformation spell, Player attacker, Player attacked)
        {
            double dmg = Kernel.RND.Next(attacker.MinimumAttack, attacker.MaximumAttack);
            dmg *= 1 - (attacked.Dodge * .01);
            dmg *= .45;
            dmg *= 1 + attacker.DragonPercentage;
            dmg *= 1 - attacked.TortisePercentage;
            dmg *= 1 - attacked.BlessedPercentage;
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= FocusFactor(attacker, spell);
            dmg += attacker.FinalDmgPlus - attacked.FinalDmgReduct;
            if (dmg < 1)
                   dmg = 1;
            return (int)dmg;
        }
    }
}
