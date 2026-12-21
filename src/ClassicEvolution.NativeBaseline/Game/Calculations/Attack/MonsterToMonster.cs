using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Calculations
{
    public partial class Damage
    {
        public static int MeleeDamage(Monster attacker, Monster attacked, SpellInformation spell = null)
        {
            double dmg = Kernel.RND.Next(attacker.BaseMonster.MinAtk, attacker.BaseMonster.MaxAtk);
            if (spell != null)
                dmg *= spell.PowerPercent;
            dmg -= attacked.BaseMonster.Defence;
            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int MagicDamage(SpellInformation spell, Monster attacker, Monster attacked)
        {
            double dmg = 0;

            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
        public static int ArcherDamage(SpellInformation spell, Monster attacker, Monster attacked)
        {
            double dmg = 0;

            if (dmg < 1)
                dmg = 1;
            return (int)dmg;
        }
    }
}
