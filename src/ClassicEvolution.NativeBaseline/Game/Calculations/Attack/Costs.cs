using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Calculations
{
    public partial class Damage
    {
        public static bool CanUseSkill(SpellInformation spell, Entity user)
        {
            if (user is Monster)
                return true;
            if (spell == null)
                return false;
            if (user.Map.ID == 1039)
                if (spell.NeedXP == 1 && !user.ContainsFlag1(Core.Enum.Effect1.StartXp))
                    return false;
                else
                    return true;
            if (user.Mana < spell.UseMana)
                return false;
            if (user.Stamina < spell.UseStamina)
                return false; 
            if (spell.UseArrows > 0)
                if (user is Player)
                {
                    Player role = user as Player;
                    if (role.Equipment.ActiveWeaponL == null)
                    { role.ReloadArrows(); return false; }
                    if (!Calculations.Items.IsArrow(role.Equipment.ActiveWeaponL.StaticID))
                        return false;
                    if (role.Equipment.ActiveWeaponL.CurrentDura < spell.UseArrows)
                    { role.ReloadArrows(); return false; }
                }
            if (spell.NeedXP == 1 && !user.ContainsFlag1(Core.Enum.Effect1.StartXp))
                return false;
            return true;
        }
        public static bool TakeCost(SpellInformation spell, Entity user)
        {
            if (user is Monster)
                return true;
            if (user.Map.ID == 1039)
                return true;
            var native = user as Player;
            if (native != null && native.UsesNative5987Game)
            {
                if (!native.CanAcceptSessionInput() || !native.Alive ||
                    user.Mana < spell.UseMana || user.Stamina < spell.UseStamina) return false;
                if (spell.UseArrows > 0)
                {
                    if (native.Equipment.ActiveWeaponL == null || native.Equipment.ActiveWeaponL.CurrentDura < spell.UseArrows)
                    { native.ReloadArrows(); return false; }
                    if (!native.TryConsumeNativeArrows((uint)spell.UseArrows)) return false;
                }
                user.Mana -= spell.UseMana;
                user.Stamina -= spell.UseStamina;
                return true;
            }
            bool success = true;
            if (spell.UseMana > 0)
                if (user.Mana >= spell.UseMana)
                    user.Mana -= spell.UseMana;
                else
                    success = false;
            if (spell.UseStamina > 0)
                if (user.Stamina >= spell.UseStamina)
                    user.Stamina -= spell.UseStamina;
                else
                    success = false;
            if (spell.UseArrows > 0)
                if (user is Player)
                {
                    Player role = user as Player;
                    if (role.Equipment.ActiveWeaponL == null)
                    { role.ReloadArrows(); return false; }
                    if (!Calculations.Items.IsArrow(role.Equipment.ActiveWeaponL.StaticID))
                        return false;
                    if (role.Equipment.ActiveWeaponL.CurrentDura < spell.UseArrows)
                    { role.ReloadArrows(); return false; }
                    role.Equipment.ActiveWeaponL.CurrentDura -= spell.UseArrows;
                    role.Send(Packet.ItemInfoPacket.Create(role.Equipment.ActiveWeaponL, 3));
                    if (role.Equipment.ActiveWeaponL.CurrentDura < 1)
                    {
                        Structures.ItemInfo store = role.Equipment.ActiveWeaponL;
                        if (!store.Unequip(role) && role.UsesNative5987Game) return false;
                        role.RemoveItem(store);
                        role.ReloadArrows();
                    }
                }
            return success;

        }
    }
}
