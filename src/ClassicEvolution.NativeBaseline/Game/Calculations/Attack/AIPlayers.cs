using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Calculations
{
    public partial class Damage
    {
        public static int MeleeDamage(Player attacker, AI attacked, SpellInformation spell = null)
        {
            double dmg = Kernel.RandomNext(attacker.MinimumAttack, attacker.MaximumAttack);
            dmg -= attacked.Dueler.PhysicalDefense;//reduce by base def
            dmg *= 1 + attacker.DragonPercentage;//increase by dragons
            if (attacker.ContainsFlag1(Core.Enum.Effect1.Superman))
                dmg *= 1.9;
            //increase by attacker stig
            //check for lucky time double dmg
            //reduce by attacked bless
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= FocusFactor(attacker, spell);
            dmg *= 1 - attacked.Dueler.TortisePercentage;
            dmg *= 1 - attacked.Dueler.BlessedPercentage;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int MagicDamage(SpellInformation spell, Player attacker, AI attacked)
        {
            double dmg = attacker.MagicAttack;
            dmg += spell.Power;
            dmg *= 1 + attacker.PhoenixPercentage;
            dmg *= 1 - attacked.Dueler.MagicDefencePercentage;
            dmg -= attacked.Dueler.MagicDefense;
            dmg *= 1 - attacked.Dueler.TortisePercentage;
            dmg *= 1 - attacked.Dueler.BlessedPercentage;
            //percent mdef where is it?!
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int ArcherDamage(SpellInformation spell, Player attacker, AI attacked)
        {
            double dmg = Kernel.RandomNext(attacker.MinimumAttack, attacker.MaximumAttack);
            dmg *= .5;
            dmg *= 1 + attacker.DragonPercentage;
            dmg *= 1 - (attacked.Dodge * .01);
            dmg *= 1 - attacked.Dueler.TortisePercentage;
            dmg *= 1 - attacked.Dueler.BlessedPercentage;
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= FocusFactor(attacker, spell);
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int MeleeDamage(AI attacker, Player attacked, SpellInformation spell = null)
        {
            double dmg = Kernel.RandomNext(attacker.Dueler.MinimumAttack, attacker.Dueler.MaximumAttack);
            dmg -= attacked.PhysicalDefense;//reduce by base def
            dmg *= 1 + attacker.Dueler.DragonPercentage;//increase by dragons
            if (attacker.ContainsFlag1(Core.Enum.Effect1.Superman))
                dmg *= 1.9;
            //increase by attacker stig
            //check for lucky time double dmg
            //reduce by attacked bless
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            dmg *= 1 - attacked.TortisePercentage;
            dmg *= 1 - attacked.BlessedPercentage;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int MagicDamage(SpellInformation spell, AI attacker, Player attacked)
        {
            double dmg = attacker.Dueler.MagicAttack;
            dmg += spell.Power;
            dmg *= 1 + attacker.Dueler.PhoenixPercentage;
            dmg *= 1 - attacked.MagicDefencePercentage;
            dmg -= attacked.MagicDefense;
            dmg *= 1 - attacked.TortisePercentage;
            dmg *= 1 - attacked.BlessedPercentage;
            //percent mdef where is it?!
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int ArcherDamage(SpellInformation spell, AI attacker, Player attacked)
        {
            double dmg = Kernel.RandomNext(attacker.Dueler.MinimumAttack, attacker.Dueler.MaximumAttack);
            dmg *= .5;
            dmg *= 1 + attacker.Dueler.DragonPercentage;
            dmg *= 1 - (attacked.Dodge * .01);
            dmg *= 1 - attacked.TortisePercentage;
            dmg *= 1 - attacked.BlessedPercentage;
            if (spell != null && spell.PowerPercent > 0)
                dmg *= spell.PowerPercent;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
    }
}
