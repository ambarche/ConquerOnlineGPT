using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Calculations
{
    public partial class Damage
    {
        public static int MeleeDamage(Player attacker, SOB attacked, SpellInformation spell = null)
        {
            double dmg = Kernel.RND.Next(attacker.MinimumAttack, attacker.MaximumAttack);
            dmg *= 1 + attacker.DragonPercentage;//increase by dragons          
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= FocusFactor(attacker, spell);
            Structures.StatusInfo inf;
            if (attacker.HasStatus(Core.Enum.StatusType.Attack))
                if (attacker.QueryStatus(Core.Enum.StatusType.Attack).GetInfo(out inf))
                    dmg += dmg * (inf.Power % 100) / 100;
            if (attacker.HasStatus(Core.Enum.StatusType.AttackPotion))
                if (attacker.QueryStatus(Core.Enum.StatusType.AttackPotion).GetInfo(out inf))
                    dmg += dmg * (inf.Power % 100) / 100; 
            // Training stakes use the same flat addition after multipliers as PlayerToMonster.
            if (attacker.MapID == 1039) dmg += attacker.FinalDmgPlus;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int MagicDamage(SpellInformation spell, Player attacker, SOB attacked)
        {
            double dmg = attacker.MagicAttack;
            dmg += spell.Power;
            dmg *= 1 + attacker.PhoenixPercentage;
            if (attacker.MapID == 1039) dmg += attacker.FinalMagicDmgPlus;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int ArcherDamage(SpellInformation spell, Player attacker, SOB attacked)
        {
            double dmg = Kernel.RND.Next(attacker.MinimumAttack, attacker.MaximumAttack);
            dmg *= .5;
            dmg *= 1 + attacker.DragonPercentage;
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= FocusFactor(attacker, spell);
            if (attacker.MapID == 1039) dmg += attacker.FinalDmgPlus;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
    }
}
