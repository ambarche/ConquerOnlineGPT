using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Calculations
{
    public partial class Damage
    {
        public static bool PercentSuccess(double percent)
        {
            if (percent == 0)
                return false;
            return (percent * 1000 > Kernel.RandomNext(100000));        
        }
        // SpiritFocus. Canyon BattleSystem 557 multiplies every hit with it; only a bow adds it to the power of a skill with
        // one target instead (MagicDataProcessing 713, IsBowman), so 400 and 250 percent are 1000 with knives and 550 with a bow.
        internal static double FocusFactor(double skill, int focus, bool bowSkill)
        {
            if (focus <= 0) return 1;
            return bowSkill && skill > 0 ? (skill + focus / 100d - 1) / skill : focus / 100d;
        }
        private static double FocusFactor(Player attacker, SpellInformation spell)
        {
            int focus = attacker.FocusPower;
            if (focus <= 0) return 1;
            var right = attacker.Equipment.WeaponR;
            return FocusFactor(spell == null ? 0 : spell.PowerPercent, focus,
                spell != null && spell.Sort == SpellSort.Damage && right != null && right.StaticID / 1000 == 500);
        }
        public static int MeleeDamage(Entity attacker, Entity attacked, SpellInformation spell = null)
        {
            if (attacker is Player)
            {
                var atk = attacker as Player;
                if (attacked is Player) return MeleeDamage(atk, attacked as Player, spell);
                if (attacked is Monster) return MeleeDamage(atk, attacked as Monster, spell);
                if (attacked is SOB) return MeleeDamage(atk, attacked as SOB, spell);
                if (attacked is AI) return MeleeDamage(atk, attacked as AI, spell);
            }
            else if (attacker is Monster)
            {
                var atk = attacker as Monster;
                if (attacked is Player) return MeleeDamage(atk, attacked as Player, spell);
                if (attacked is Monster) return MeleeDamage(atk, attacked as Monster, spell);
            }
            else if (attacker is AI)
            {
                var atk = attacker as AI;
                if (attacked is Player) return MeleeDamage(atk, attacked as Player, spell);
            }
            return 0;
        }
        public static int MagicDamage(SpellInformation spell, Entity attacker, Entity attacked)
        {
            if (attacker is Player)
            {
                Player atk = attacker as Player;
                if (attacked is Player)
                {
                    return MagicDamage(spell, atk, attacked as Player);
                }
                else if (attacked is Monster)
                {
                    return MagicDamage(spell, atk, attacked as Monster);
                }
                if (attacked is SOB) return MagicDamage(spell, atk, attacked as SOB);
                if (attacked is AI) return MagicDamage(spell, atk, attacked as AI);
                //ToDO: Handle SOB
            }
            else if (attacker is Monster)
            {
                Monster atk = attacker as Monster;
                if (attacked is Player)
                {
                    return MagicDamage(spell, atk, attacked as Player);
                }
                else if (attacked is Monster)
                {
                    return MagicDamage(spell, atk, attacked as Monster);
                }
                //ToDO: Handle SOB
            }
            else if (attacker is AI)
                if (attacked is Player) return MagicDamage(spell, attacker as AI, attacked as Player);
            return 0;
        }
        public static int ArcherDamage(SpellInformation spell, Entity attacker, Entity attacked)
        {
            if (attacker is Player)
            {
                Player atk = attacker as Player;
                atk.MarkBowHit();
                if (attacked is Player)
                {
                    return ArcherDamage(spell, atk, attacked as Player);
                }
                else if (attacked is Monster)
                {
                    return ArcherDamage(spell, atk, attacked as Monster);
                }
                else if (attacked is SOB) return ArcherDamage(spell, atk, attacked as SOB);
                else if (attacked is AI) return ArcherDamage(spell, atk, attacked as AI);
                //ToDO: Handle SOB
            }
            else if (attacker is Monster)
            {
                Monster atk = attacker as Monster;
                if (attacked is Player)
                {
                    return ArcherDamage(spell, atk, attacked as Player);
                }
                else if (attacked is Monster)
                {
                    return ArcherDamage(spell, atk, attacked as Monster);
                }
                //ToDO: Handle SOB
            }
            else if (attacker is AI)
                if (attacked is Player) return ArcherDamage(spell, attacker as AI, attacked as Player);
            return 0;
        }
    }
}
