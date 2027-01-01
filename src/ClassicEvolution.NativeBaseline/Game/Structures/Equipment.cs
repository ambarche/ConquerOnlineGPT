using System;
using System.Linq;
using Albetros.Core.Enum;

namespace Albetros.Game
{
    //Pro4Never: New Equipment structure will help us handle alt gear and clean up our gear code MASSIVELY
    public partial class Structures
    {  
        /// <summary>
        /// Represents the equipped items of a user. This includes main AND alternate gear. We can perform a simple swap and re-calculate to support alternate gear.
        /// </summary>
        public class Equipment
        {
            #region Overloads
            /// <summary>
            /// Initialize the owner of the equipment set.
            /// </summary>
            /// <param name="who">Owner of equipment set</param>
            public Equipment(Player who)
            {
                Owner = who;
            }
            #endregion
            #region Variables
            /// <summary>
            /// Owner of Equipment class. Allows us to send them packets relating to equipment changes
            /// </summary>
            public Player Owner;
            /// <summary>
            /// Slot 1
            /// </summary>
            public ItemInfo Headgear;
            /// <summary>
            /// Slot 2
            /// </summary>
            public ItemInfo Necklace;
            /// <summary>
            /// Slot 3
            /// </summary>
            public ItemInfo Armor;
            /// <summary>
            /// Slot 4
            /// </summary>
            public ItemInfo WeaponR;
            /// <summary>
            /// Slot 5
            /// </summary>
            public ItemInfo WeaponL;

            // Keep the occupied slot visible to the client and to position transactions.
            // A compatible right-hand change can make the item usable immediately.
            internal ItemInfo ActiveWeaponL
            {
                get
                {
                    var left = WeaponL;
                    return left == null || !Owner.UsesNative5987Game || NativeHandsFit(WeaponR, left) ? left : null;
                }
            }
            /// <summary>
            /// Slot 6
            /// </summary>
            public ItemInfo Ring;
            /// <summary>
            /// Slot 7
            /// </summary>
            public ItemInfo Bottle;
            /// <summary>
            /// Slot 8
            /// </summary>
            public ItemInfo Boots;
            /// <summary>
            /// Slot 9
            /// </summary>
            public ItemInfo Garment;
            /// <summary>
            /// Slot 10
            /// </summary>
            public ItemInfo Fan;
            /// <summary>
            /// Slot 11
            /// </summary>
            public ItemInfo Tower;
            /// <summary>
            /// Slot 12
            /// </summary>
            public ItemInfo Steed;


            /// <summary>
            /// Slot 15
            /// </summary>
            public ItemInfo AccessoryR;
            /// <summary>
            /// Slot 16
            /// </summary>
            public ItemInfo AccessoryL;
            /// <summary>
            /// Slot 17
            /// </summary>
            public ItemInfo SteedArmor;
            /// <summary>
            /// Slot 18
            /// </summary>
            public ItemInfo Crop;


            /// <summary>
            /// Slot 21
            /// </summary>
            public ItemInfo ALTHeadgear;
            /// <summary>
            /// Slot 22
            /// </summary>
            public ItemInfo ALTNecklace;
            /// <summary>
            /// Slot 23
            /// </summary>
            public ItemInfo ALTArmor;
            /// <summary>
            /// Slot 24
            /// </summary>
            public ItemInfo ALTWeaponR;
            /// <summary>
            /// Slot 25
            /// </summary>
            public ItemInfo ALTWeaponL;
            /// <summary>
            /// Slot 26
            /// </summary>
            public ItemInfo ALTRing;
            /// <summary>
            /// Slot 27
            /// </summary>
            public ItemInfo ALTBottle;
            /// <summary>
            /// Slot 28
            /// </summary>
            public ItemInfo ALTBoots;
            /// <summary>
            /// Slot 29
            /// </summary>
            public ItemInfo ALTGarment;
            /// <summary>
            /// Slot 30
            /// </summary>
            public ItemInfo ALTFan;
            /// <summary>
            /// Slot 31
            /// </summary>
            public ItemInfo ALTTower;
            /// <summary>
            /// Slot 32
            /// </summary>
            public ItemInfo ALTSteed;
            #endregion           
            #region Pull Item by UID
            public ItemInfo GetItemByUID(uint UID)
            {
                Structures.ItemInfo itm = null;
                for (var i = ItemLocation.Head; i <= ItemLocation.Steed; i++)
                {
                    var equip = GetItemBySlot((ItemLocation)i);
                    if(equip != null)
                        if (equip.UniqueID == UID)
                        {
                            itm = equip;
                            break;
                        }
                }
                return itm;
            }
            #endregion
            #region Pull Item by Slot
            /// <summary>
            /// Pulls item in slot. Returns null if no item or invalid slot
            /// </summary>
            /// <param name="loc">Where to pull from</param>
            /// <returns></returns>
            public ItemInfo GetItemBySlot(ItemLocation loc)
            {
                switch (loc)
                {
                    case ItemLocation.Head:
                        return Headgear;
                    case ItemLocation.Necklace:
                        return Necklace;
                    case ItemLocation.Armor:
                        return Armor;
                    case ItemLocation.WeaponR:
                        return WeaponR;
                    case ItemLocation.WeaponL:
                        return WeaponL;
                    case ItemLocation.Ring:
                        return Ring;
                    case ItemLocation.Bottle:
                        return Bottle;
                    case ItemLocation.Boots:
                        return Boots;
                    case ItemLocation.Garment:
                        return Garment;
                    case ItemLocation.Fan:
                        return Fan;
                    case ItemLocation.Tower:
                        return Tower;
                    case ItemLocation.Steed:
                        return Steed;
                    case ItemLocation.AccessoryL:
                        return AccessoryL;
                    case ItemLocation.AccessoryR:
                        return AccessoryR;
                    case ItemLocation.SteedArmor:
                        return SteedArmor;
                    case ItemLocation.Crop:
                        return Crop;

                    case ItemLocation.ALTHead:
                        return ALTHeadgear;
                    case ItemLocation.ALTNecklace:
                        return ALTNecklace;
                    case ItemLocation.ALTArmor:
                        return ALTArmor;
                    case ItemLocation.ALTWeaponR:
                        return ALTWeaponR;
                    case ItemLocation.ALTWeaponL:
                        return ALTWeaponL;
                    case ItemLocation.ALTRing:
                        return ALTRing;
                    case ItemLocation.ALTBottle:
                        return ALTBottle;
                    case ItemLocation.ALTBoots:
                        return ALTBoots;
                    case ItemLocation.ALTGarment:
                        return ALTGarment;
                    case ItemLocation.ALTFan:
                        return ALTFan;
                    case ItemLocation.ALTTower:
                        return ALTTower;
                    case ItemLocation.ALTSteed:
                        return ALTSteed;
                    case (ItemLocation)13: // no slot of the original has these two numbers
                    case (ItemLocation)14:
                        return null;
                    default:
                        Console.WriteLine("Unhandled Item location type: " + loc);
                        return null;
                }
            }
            #endregion
            #region Set Item to Slot
            /// <summary>
            /// ONLY assigns item. Does not take into account existing items in slot. This is for database loading ONLY
            /// </summary>
            /// <param name="itm">Item to be Equipped</param>
            /// <param name="loc">Where it's equipped to</param>
            public void SetSlot(ItemInfo itm, ItemLocation loc)
            {
                switch (loc)
                {
                    case ItemLocation.Head:
                        Headgear = itm;
                        break;
                    case ItemLocation.Necklace:
                        Necklace = itm;
                        break;
                    case ItemLocation.Armor:
                        Armor = itm;
                        break;
                    case ItemLocation.WeaponR:
                        WeaponR = itm;
                        break;
                    case ItemLocation.WeaponL:
                        WeaponL = itm;
                        break;
                    case ItemLocation.Ring:
                        Ring = itm;
                        break;
                    case ItemLocation.Bottle:
                        Bottle = itm;
                        break;
                    case ItemLocation.Boots:
                        Boots = itm;
                        break;
                    case ItemLocation.Garment:
                        Garment = itm;
                        break;
                    case ItemLocation.Fan:
                        Fan = itm;
                        break;
                    case ItemLocation.Tower:
                        Tower = itm;
                        break;
                    case ItemLocation.Steed:
                        Steed = itm;
                        break;

                    case ItemLocation.AccessoryR:
                        AccessoryR = itm;
                        break;
                    case ItemLocation.AccessoryL:
                        AccessoryL = itm;
                        break;
                    case ItemLocation.SteedArmor:
                        SteedArmor = itm;
                        break;
                    case ItemLocation.Crop:
                        Crop = itm;
                        break;

                    case ItemLocation.ALTHead:
                        ALTHeadgear = itm;
                        break;
                    case ItemLocation.ALTNecklace:
                        ALTNecklace = itm;
                        break;
                    case ItemLocation.ALTArmor:
                        ALTArmor = itm;
                        break;
                    case ItemLocation.ALTWeaponR:
                        ALTWeaponR = itm;
                        break;
                    case ItemLocation.ALTWeaponL:
                        ALTWeaponL = itm;
                        break;
                    case ItemLocation.ALTRing:
                        ALTRing = itm;
                        break;
                    case ItemLocation.ALTBottle:
                        ALTBottle = itm;
                        break;
                    case ItemLocation.ALTBoots:
                        ALTBoots = itm;
                        break;
                    case ItemLocation.ALTGarment:
                        ALTGarment = itm;
                        break;
                    case ItemLocation.ALTFan:
                        ALTFan = itm;
                        break;
                    case ItemLocation.ALTTower:
                        ALTTower = itm;
                        break;
                    case ItemLocation.ALTSteed:
                        ALTSteed = itm;
                        break;
                }
            }
            #endregion
            // All native entry points share the existing transaction and world boundary.
            internal bool TryMoveNativeEquipment(ItemInfo item, ItemLocation loc, bool equip, bool update = true)
            {
                return MoveNativeEquipment(item, loc, equip, update, false);
            }

            internal ItemLocation OneHandDestination(ItemLocation requested, uint id, ProfessionSort job, int promotion)
            {
                if (requested == ItemLocation.WeaponL && WeaponR != null &&
                    Calculations.Items.IsOneHand(WeaponR.StaticID) && Calculations.Items.IsOneHand(id) &&
                    OffhandClassRefusal(id, job, promotion) != null)
                    return ItemLocation.WeaponR;
                return requested;
            }

            private void PublishEquipped(ItemInfo item, ItemLocation loc, ItemInfo previous)
            {
                ItemInfo owned;
                if (!Owner.Inventory.TryGetValue(item.UniqueID, out owned) ||
                    !object.ReferenceEquals(owned, item) || item.Location != 0 ||
                    !Owner.Inventory.Remove(item.UniqueID))
                    throw new InvalidOperationException("Inventory changed before publication");
                if (previous != null)
                {
                    previous.Location = 0;
                    Owner.Inventory.Add(previous.UniqueID, previous);
                }
                item.Location = (ushort)loc;
                SetSlot(item, loc);
            }

            private bool MoveNativeEquipment(ItemInfo item, ItemLocation loc, bool equip, bool update, bool repair)
            {
                if (item == null || Owner == null || !Owner.UsesNative5987Game ||
                    !Database.IsItemEquipmentPosition((ushort)loc)) return false;
                var result = Database.ItemMoveResult.Rejected;
                Action execute = () =>
                {
                    if (equip && item.ItemtypeData.HasValue && Calculations.Items.IsOneHand(item.StaticID) &&
                        (loc == ItemLocation.WeaponL || loc == ItemLocation.WeaponR))
                    {
                        loc = OneHandDestination(loc, item.StaticID, Owner.ProfessionSort, Owner.ProfessionLevel);
                        var req = item.ItemtypeData.Value.Requirements;
                        ProficiencySpellStructure skill;
                        if (loc == ItemLocation.WeaponL)
                            MoveRefusal = OffhandClassRefusal(item.StaticID, Owner.ProfessionSort, Owner.ProfessionLevel);
                        else MoveRefusal = null;
                        if (MoveRefusal != null) return;
                        if (!Calculations.Items.CanEquip(Owner, item))
                        {
                            // CanEquip allows an absent proficiency. Only select the reason here.
                            MoveRefusal = !(Owner.Reborn > 0 && req.Level <= 70) && req.WeaponSkill > 0 &&
                                Owner.Profs.TryGetValue((ushort)Calculations.Items.TypeOfItem(item.StaticID), out skill) &&
                                skill.Level < req.WeaponSkill
                                ? "This weapon requires proficiency level " + req.WeaponSkill + "."
                                : "Your character does not meet this weapon's class or equipment requirements.";
                            return;
                        }
                    }
                    ushort storage = 0;
                    ItemInfo previous = null, left = null; // left: comes off because it does not go with the new right-hand weapon
                    bool rightHand = loc == ItemLocation.WeaponR || loc == ItemLocation.ALTWeaponR;
                    bool leftHand = loc == ItemLocation.WeaponL || loc == ItemLocation.ALTWeaponL;
                    var leftSlot = (ItemLocation)((ushort)loc + 1);
                    result = Owner.CommitNativeItemPositionPlan(() =>
                    {
                        if (item.UniqueID == 0 || !item.ItemtypeData.HasValue ||
                            object.ReferenceEquals(item, Owner._disguiseGarment)) return null;
                        previous = GetItemBySlot(loc);
                        if (equip)
                        {
                            ItemInfo owned;
                            if (item.Location != 0 ||
                                !Owner.Inventory.TryGetValue(item.UniqueID, out owned) ||
                                !object.ReferenceEquals(item, owned) ||
                                !NativeEquipSlotAllowed(item, loc) || !Calculations.Items.TalismanReady(Owner, item)) return null;
                            if (previous != null && (previous.Location != (ushort)loc ||
                                previous.UniqueID == 0 || previous.UniqueID == item.UniqueID ||
                                Owner.Inventory.ContainsKey(previous.UniqueID) ||
                                object.ReferenceEquals(previous, Owner._disguiseGarment))) return null;
                            if (leftHand)
                            {
                                var right = GetItemBySlot((ItemLocation)((ushort)loc - 1));
                                if (!NativeHandsFit(right, item))
                                {
                                    TraceHands("refused_left", right == null ? 0 : right.StaticID, item.StaticID);
                                    MoveRefusal = HandsRefusal(right == null ? 0 : right.StaticID, item.StaticID);
                                    return null;
                                }
                            }
                            var moves = new System.Collections.Generic.List<Database.ItemPositionMove> {
                                new Database.ItemPositionMove(item.UniqueID, 0, (ushort)loc, item.CurrentDura) };
                            if (previous != null)
                                moves.Add(new Database.ItemPositionMove(previous.UniqueID, (ushort)loc, 0, previous.CurrentDura));
                            var other = rightHand ? GetItemBySlot(leftSlot) : null;
                            // SK5. Even another bow must return the old bow's quiver in this transaction.
                            if (other != null && (StowQuiver(previous == null ? 0 : previous.StaticID, other.StaticID) ||
                                !NativeHandsFit(item, other)))
                            {
                                if (other.Location != (ushort)leftSlot || other.UniqueID == 0 || other.UniqueID == item.UniqueID ||
                                    Owner.Inventory.ContainsKey(other.UniqueID)) return null;
                                if (Owner.Inventory.Count - 1 + moves.Count > 40)
                                {
                                    MoveRefusal = "Your bag is full. Make room for the weapon in your left hand first.";
                                    return null;
                                }
                                TraceHands("left_off_for_right", item.StaticID, other.StaticID);
                                left = other;
                                moves.Add(new Database.ItemPositionMove(left.UniqueID, (ushort)leftSlot, 0, left.CurrentDura));
                            }
                            return moves.ToArray();
                        }
                        if (repair && leftHand && Owner.Inventory.Count == 40)
                            storage = Owner.Warehouses.FirstFreePosition();
                        if (storage == 0 && Owner.Inventory.Count >= 40) MoveRefusal = "Your bag is full. Make room for one item first.";
                        if (!object.ReferenceEquals(previous, item) || item.Location != (ushort)loc ||
                            (storage == 0 && Owner.Inventory.Count >= 40) || Owner.Inventory.ContainsKey(item.UniqueID)) return null;
                        var removal = new Database.ItemPositionMove(item.UniqueID, (ushort)loc, storage, item.CurrentDura);
                        left = rightHand ? GetItemBySlot(leftSlot) : null;
                        if (left == null) return new[] { removal };
                        if (left.Location != (ushort)leftSlot || Owner.Inventory.ContainsKey(left.UniqueID)) return null;
                        if (Owner.Inventory.Count > 38)
                        {
                            MoveRefusal = "Make room for both hand items first.";
                            return null;
                        }
                        return new[] { removal, new Database.ItemPositionMove(left.UniqueID, (ushort)leftSlot, 0, left.CurrentDura) };
                    }, () =>
                    {
                        if (!object.ReferenceEquals(GetItemBySlot(loc), previous) ||
                            (left != null && !object.ReferenceEquals(GetItemBySlot(leftSlot), left)))
                            throw new InvalidOperationException("Equipment changed before publication");
                        if (equip)
                        {
                            PublishEquipped(item, loc, previous);
                        }
                        else
                        {
                            SetSlot(null, loc);
                            item.Location = storage;
                            if (storage == 0) Owner.Inventory.Add(item.UniqueID, item);
                            else Owner.Warehouses.LoadItem(item, Warehouse.PosToWH(storage));
                        }
                        if (left != null)
                        {
                            SetSlot(null, leftSlot);
                            left.Location = 0;
                            Owner.Inventory.Add(left.UniqueID, left);
                        }
                    });
                    if (result != Database.ItemMoveResult.Committed) return;
                    // Domain state is already committed. Never acknowledge a rejected move.
                    var removed = equip ? previous : item;
                    if (removed != null)
                    {
                        Owner.Send(new Packet.ItemPacket { Id = removed.UniqueID, Action = ItemAction.Unequip, Data1Low = (ushort)loc });
                        if (storage == 0) Owner.Send(Packet.ItemInfoPacket.Create(removed, 1));
                        else Owner.Send(new Packet.ItemPacket { Id = removed.UniqueID, Action = ItemAction.Remove });
                    }
                    if (left != null)
                    {
                        Owner.Send(new Packet.ItemPacket { Id = left.UniqueID, Action = ItemAction.Unequip, Data1Low = (ushort)leftSlot });
                        Owner.Send(Packet.ItemInfoPacket.Create(left, 1));
                    }
                    if (equip)
                        Owner.Send(new Packet.ItemPacket { Id = item.UniqueID, Action = ItemAction.Equip, Data1Low = (ushort)loc });
                    // The client empties the left hand by itself when a two-hander comes: arrows or a shield that stay are shown again.
                    if (equip && rightHand && left == null && Calculations.Items.IsTwoHand(item.StaticID) && GetItemBySlot(leftSlot) != null)
                        ShowNativeItem(GetItemBySlot(leftSlot).UniqueID, leftSlot, false);
                    Owner.Recalculate();
                    if (update)
                    {
                        ShowOthersGear(loc);
                        DisplayGears();
                    }
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
                else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
                if (result == Database.ItemMoveResult.Indeterminate) Owner.Disconnect(false);
                return result == Database.ItemMoveResult.Committed;
            }

            // Why the last move was refused, when there is more to say than "not there".
            internal string MoveRefusal;
            internal const ushort Perseverance = 10311;

            // The rules of the 5987 client: 0x744243 and 0x746531 (a shield beside a two-hander needs skill 10311, never beside a bow),
            // 0x745E44 (a second weapon needs a one-hander in the right hand). Arrows go with a bow: Canyon UserPackage.cs, EquipItemAsync.
            internal static bool HandsFit(uint right, uint left, bool perseverance)
            {
                if (left == 0) return true;
                if (right == 0) return false;
                // Canyon Item.IsBackswordType / IsHossuType and UserPackage.EquipItemAsync.
                uint main = right / 1000, off = left / 1000;
                if (off == 421 || off == 620 || main == 619) return false;
                if (main == 421 || main == 620) return off == 619;
                if (off == 619) return false;
                bool bow = main == 500;
                if (Calculations.Items.IsArrow(left)) return bow;
                if (Calculations.Items.IsTwoHand(right))
                    return !bow && perseverance && Calculations.Items.IsShield(left);
                if (Calculations.Items.ItemPosition(right) != ItemLocation.WeaponR) return false;
                if (main / 100 == 6 && off == 900) return false;
                return Calculations.Items.IsShield(left) || Calculations.Items.IsOneHand(left) ||
                    off == 601 || off == 610 || off == 613;
            }

            // D29-PURE diagnostics only: why a left-hand item was refused or taken off, with the state of skill 10311,
            // class and reborn as the server saw them. No rule changes here; the owner's Spear 560439 with Shield 900309
            // case stays [UNVERIFIED] until a line from a real try shows whether 10311 was present.
            internal static string HandsTraceLine(string reason, uint right, uint left, bool perseverance, int sort, int level, int reborn)
            {
                return "HANDS_TRACE " + reason + " right=" + right + " left=" + left +
                    " two_hand=" + (right != 0 && Calculations.Items.IsTwoHand(right) ? 1 : 0) +
                    " shield=" + (left != 0 && Calculations.Items.IsShield(left) ? 1 : 0) +
                    " skill_10311=" + (perseverance ? 1 : 0) + " class=" + sort + "/" + level + " reborn=" + reborn +
                    " fit=" + (HandsFit(right, left, perseverance) ? 1 : 0);
            }
            private void TraceHands(string reason, uint right, uint left)
            {
                try
                {
                    Console.WriteLine(HandsTraceLine(reason, right, left, Owner.Skills != null && Owner.Skills.ContainsKey(Perseverance),
                        (int)Owner.ProfessionSort, (int)Owner.ProfessionLevel, (int)Owner.Reborn));
                }
                catch { } // Telemetry must never change an equipment outcome.
            }

            internal static bool StowQuiver(uint previousRight, uint left)
            {
                return previousRight / 1000 == 500 && Calculations.Items.IsArrow(left);
            }

            private bool NativeHandsFit(ItemInfo right, ItemInfo left)
            {
                return HandsFit(right == null ? 0 : right.StaticID, left == null ? 0 : left.StaticID,
                    Owner.Skills != null && Owner.Skills.ContainsKey(Perseverance));
            }

            // The first two sentences are those of the client (STR_ERR_EQUIP_SHIELD_BOW and 100048).
            internal static string HandsRefusal(uint right, uint left)
            {
                if (Calculations.Items.IsArrow(left)) return "Arrows go only with a bow.";
                if (right == 0) return "Equip a right-hand weapon first.";
                if (left / 1000 == 421 || left / 1000 == 620) return "Equip a backsword in the right hand.";
                if (left / 1000 == 619) return "A Hossu requires a backsword.";
                if (!Calculations.Items.IsTwoHand(right)) return "These items cannot be equipped together.";
                if (Calculations.Items.IsShield(left))
                    return Calculations.Items.TypeOfItem(right) == 500 ? "A Shield and Bow can`t be equipped at the same time." :
                        "You can`t equip a shield while you`ve equipped a two-handed weapon.";
                return "Take off the two-handed weapon first.";
            }

            // Bag and body of the client as they are here. It drops a second 1008 of an item in its bag (0x746D8B), so nothing is doubled.
            internal void ShowNativeItem(uint uid, ItemLocation slot, bool takeOff)
            {
                ItemInfo thing;
                if (Owner.Inventory.TryGetValue(uid, out thing))
                {
                    if (takeOff && Database.IsItemEquipmentPosition((ushort)slot))
                        Owner.Send(new Packet.ItemPacket { Id = uid, Action = ItemAction.Unequip, Data1Low = (ushort)slot });
                    Owner.Send(Packet.ItemInfoPacket.Create(thing, 1));
                    return;
                }
                for (ushort place = 1; place <= 32; place++)
                {
                    if (!Database.IsItemEquipmentPosition(place)) continue;
                    thing = GetItemBySlot((ItemLocation)place);
                    if (thing == null || thing.UniqueID != uid) continue;
                    if (!takeOff) Owner.Send(new Packet.ItemPacket { Id = uid, Action = ItemAction.Equip, Data1Low = place });
                    Owner.Send(Packet.ItemInfoPacket.Create(thing, 1));
                    return;
                }
            }

            // Reserve capacity for both sets under the caller's exclusive item boundary.
            internal bool CanSeparateWithoutPerseverance()
            {
                int moves = 0;
                if (WeaponL != null && (WeaponR == null || !HandsFit(WeaponR.StaticID, WeaponL.StaticID, false))) moves++;
                if (ALTWeaponL != null && (ALTWeaponR == null || !HandsFit(ALTWeaponR.StaticID, ALTWeaponL.StaticID, false))) moves++;
                if (moves == 0) return true;
                if (!Owner.CanMoveNativeItems()) return false;
                int required = Owner.Inventory.Count + moves - 40;
                return required <= 0 || Owner.Warehouses.FreePosition(required) != 0;
            }

            internal bool PlanHistoryHands(Database.ClassNpcChange change)
            {
                if (!CanSeparateWithoutPerseverance()) return false;
                var moves = new System.Collections.Generic.List<Database.ItemPositionMove>();
                foreach (var slot in new[] { ItemLocation.WeaponL, ItemLocation.ALTWeaponL })
                {
                    var left = GetItemBySlot(slot);
                    var right = GetItemBySlot((ItemLocation)((ushort)slot - 1));
                    if (left == null || HandsFit(right == null ? 0 : right.StaticID, left.StaticID, false)) continue;
                    if (left.Location != (ushort)slot || Owner.Inventory.ContainsKey(left.UniqueID)) return false;
                    int required = Owner.Inventory.Count + moves.Count + 1 - 40;
                    ushort storage = required > 0 ? Owner.Warehouses.FreePosition(required) : (ushort)0;
                    if (required > 0 && storage == 0) return false;
                    moves.Add(new Database.ItemPositionMove(left.UniqueID, (ushort)slot, storage, left.CurrentDura));
                }
                change.HandMoves = moves.ToArray();
                return true;
            }

            internal void PublishHistoryHands(Database.ItemPositionMove[] moves)
            {
                if (moves.Length == 0) return;
                foreach (var move in moves)
                {
                    var slot = (ItemLocation)move.From;
                    var left = GetItemBySlot(slot);
                    if (left == null || left.UniqueID != move.Uid || left.Location != move.From)
                        throw new InvalidOperationException("History equipment changed before publication");
                    SetSlot(null, slot);
                    left.Location = move.To;
                    if (move.To == 0) Owner.Inventory.Add(move.Uid, left);
                    else Owner.Warehouses.LoadItem(left, Warehouse.PosToWH(move.To));
                    Owner.Send(new Packet.ItemPacket { Id = move.Uid, Action = ItemAction.Unequip, Data1Low = move.From });
                    if (move.To == 0) Owner.Send(Packet.ItemInfoPacket.Create(left, 1));
                    else Owner.Send(new Packet.ItemPacket { Id = move.Uid, Action = ItemAction.Remove });
                    NotifyHandMove(left);
                }
                Owner.Recalculate();
                foreach (var move in moves) ShowOthersGear((ItemLocation)move.From);
                DisplayGears();
            }

            internal void NotifyHandMove(ItemInfo left)
            {
                string place = left.Location == 0 ? "your bag" : "warehouse NPC " + Warehouse.PosToWH(left.Location);
                Owner.Send(new Packet.TalkPacket("SYSTEM", Owner.Name, "Your left-hand item does not fit your weapon. It is in " +
                    place + ".", string.Empty, uint.MaxValue, ChatType.System));
            }

            // Validate both sets on login.
            internal bool SeparateNativeHands(bool losingPerseverance = false)
            {
                if (!losingPerseverance && NativeHandsFit(WeaponR, WeaponL) && NativeHandsFit(ALTWeaponR, ALTWeaponL)) return true;
                bool fits = true;
                Action check = () =>
                {
                    foreach (var slot in new[] { ItemLocation.WeaponL, ItemLocation.ALTWeaponL })
                    {
                        var left = GetItemBySlot(slot);
                        var right = GetItemBySlot((ItemLocation)((ushort)slot - 1));
                        if (left == null || HandsFit(right == null ? 0 : right.StaticID, left.StaticID,
                            !losingPerseverance && Owner.Skills != null && Owner.Skills.ContainsKey(Perseverance))) continue;
                        TraceHands(losingPerseverance ? "separate_losing_10311" : "separate", right == null ? 0 : right.StaticID, left.StaticID);
                        // Leave the durable slot occupied until a later login can move the item.
                        // ValidItemPositionPlan rejects a second item in that slot meanwhile.
                        if (!losingPerseverance && Owner.Inventory.Count == 40 && Owner.Warehouses.FirstFreePosition() == 0)
                        {
                            Owner.Send(new Packet.TalkPacket("SYSTEM", Owner.Name,
                                "Your left-hand item is inactive. Free a bag slot to take it off or log in again after making room.",
                                string.Empty, uint.MaxValue, ChatType.System));
                            continue;
                        }
                        if (!MoveNativeEquipment(left, slot, false, true, true)) { fits = false; return; }
                        NotifyHandMove(left);
                    }
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) check();
                else if (!Kernel.TryRunExclusiveItemMutation(check)) return false;
                return fits;
            }

            // Server-originated reload: replace an empty quiver without an intermediate inventory row.
            internal bool TryReloadNativeArrows()
            {
                if (Owner == null || !Owner.UsesNative5987Game) return false;
                var result = Database.ItemMoveResult.Rejected;
                Action execute = () =>
                {
                    ItemInfo old = null, next = null;
                    bool deleteOld = false;
                    result = Owner.CommitNativeItemPositionPlan(() =>
                    {
                        if (WeaponR == null || Calculations.Items.TypeOfItem(WeaponR.StaticID) != 500) return null;
                        old = WeaponL;
                        if (old != null && (!Calculations.Items.IsArrow(old.StaticID) ||
                            old.Location != (ushort)ItemLocation.WeaponL || Owner.Inventory.ContainsKey(old.UniqueID))) return null;
                        next = Owner.Inventory.Values.Where(i => i.Location == 0 && i.CurrentDura > 0 &&
                            (i.StaticID == 1050000 || i.StaticID == 1050001 || i.StaticID == 1050002) &&
                            i.ItemtypeData.HasValue && NativeEquipSlotAllowed(i, ItemLocation.WeaponL))
                            .OrderByDescending(i => i.StaticID).ThenByDescending(i => i.CurrentDura)
                            .ThenBy(i => i.UniqueID).FirstOrDefault();
                        deleteOld = old != null && old.CurrentDura == 0 && !old.Free && !old.Locked && !old.Suspicious;
                        if (next == null && !deleteOld) return null;
                        var moves = new System.Collections.Generic.List<Database.ItemPositionMove>();
                        if (old != null)
                            moves.Add(deleteOld ? new Database.ItemPositionMove(old) :
                                new Database.ItemPositionMove(old.UniqueID, 5, 0, old.CurrentDura));
                        if (next != null) moves.Add(new Database.ItemPositionMove(next.UniqueID, 0, 5, next.CurrentDura));
                        return moves.ToArray();
                    }, () =>
                    {
                        if (!object.ReferenceEquals(WeaponL, old)) throw new InvalidOperationException("Arrow slot changed");
                        if (next != null && !Owner.Inventory.Remove(next.UniqueID)) throw new InvalidOperationException("Arrow inventory changed");
                        if (old != null)
                        {
                            old.Location = 0;
                            if (!deleteOld) Owner.Inventory.Add(old.UniqueID, old);
                        }
                        if (next != null) next.Location = 5;
                        SetSlot(next, ItemLocation.WeaponL);
                    });
                    if (result != Database.ItemMoveResult.Committed) return;
                    if (old != null)
                    {
                        Owner.Send(new Packet.ItemPacket { Id = old.UniqueID, Action = ItemAction.Unequip, Data1Low = 5 });
                        if (deleteOld) Owner.Send(new Packet.ItemPacket { Id = old.UniqueID, Action = ItemAction.Remove });
                        else Owner.Send(Packet.ItemInfoPacket.Create(old, 1));
                    }
                    if (next != null) Owner.Send(new Packet.ItemPacket { Id = next.UniqueID, Action = ItemAction.Equip, Data1Low = 5 });
                    Owner.Recalculate();
                    ShowOthersGear(ItemLocation.WeaponL);
                    DisplayGears();
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
                else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
                if (result == Database.ItemMoveResult.Indeterminate) Owner.Disconnect(false);
                return result == Database.ItemMoveResult.Committed;
            }

            private bool NativeEquipSlotAllowed(ItemInfo item, ItemLocation loc)
            {
                if (Owner.Map == null || Owner.Map.ID == 2060 || Owner.Map.ID == 700 ||
                    !Calculations.Items.CanEquip(Owner, item)) return false;
                // Alternate slots share the corresponding main slot's item category.
                var baseSlot = (ushort)loc >= 21 ? (ItemLocation)((ushort)loc - 20) : loc;
                return NativeSlotFits(item.StaticID, baseSlot, Owner.ProfessionSort, Owner.ProfessionLevel);
            }

            internal static string OffhandClassRefusal(uint id, ProfessionSort profession, int promotion)
            {
                if (Calculations.Items.TypeOfItem(id) == 613)
                    return profession == ProfessionSort.Archer ? null : "Only Archers can hold a throwing knife in the left hand.";
                if (!Calculations.Items.IsOneHand(id)) return null;
                if (profession != ProfessionSort.Trojan && profession != ProfessionSort.Monk && profession != ProfessionSort.Ninja)
                    return "Only Trojans, Monks and Ninjas can wield this weapon in the left hand.";
                return promotion < 2 ? "You need your second promotion to wield this weapon in the left hand." : null;
            }

            internal static bool NativeSlotFits(uint id, ItemLocation baseSlot, ProfessionSort profession, int promotion)
            {
                // Existing IsArrow range uses seven-digit IDs, unlike TypeOfItem's classifier.
                if (Calculations.Items.IsArrow(id)) return baseSlot == ItemLocation.WeaponL;
                var expected = Calculations.Items.ItemPosition(id);
                if (expected == ItemLocation.Inventory) return false;
                if (baseSlot == ItemLocation.WeaponL)
                {
                    if (Calculations.Items.TypeOfItem(id) == 613 || Calculations.Items.IsOneHand(id))
                        return OffhandClassRefusal(id, profession, promotion) == null;
                    if (Calculations.Items.IsTwoHand(id)) return false;
                    // Katanas and prayer beads: the original has no rule of its own for the second one, only CanEquip,
                    // which already asks for Ninja or Monk.
                    if (Calculations.Items.TypeOfItem(id) == 601 || Calculations.Items.TypeOfItem(id) == 610) return true;
                }
                // The original knows one kind of weapon accessory for both hands.
                if (expected == ItemLocation.AccessoryL && baseSlot == ItemLocation.AccessoryR) return true;
                return expected == baseSlot;
            }


            #region Equip Item to Slot
            /// <summary>
            /// Equip an item into a slot, this handles full database updates, character updates and existing item removal. THIS is what we use for actual equipping.
            /// </summary>
            /// <param name="itm">Item to equip</param>
            /// <param name="loc">Location to set it to</param>
            public void EquipItem(ItemInfo itm, ItemLocation loc)
            {
                if (Owner.UsesNative5987Game)
                {
                    TryMoveNativeEquipment(itm, loc, true);
                    return;
                }
                if (Owner.Inventory.Count > 39)
                    return;
                if (!Owner.Inventory.ContainsKey(itm.UniqueID))
                    return;
                Owner.Inventory.Remove(itm.UniqueID);
                itm.Location = (ushort)loc;
                Database.ModifyItem(itm.Location, "Position", itm.UniqueID);
                Database.ModifyItem(itm.CurrentDura, "Dura", itm.UniqueID);
                #region Sets up item location
                switch (loc)
                {
                    case ItemLocation.Head:
                        if (Headgear != null)
                            Headgear.Unequip(Owner, false); 
                            Headgear = itm;
                        break;
                    case ItemLocation.Necklace:
                        if (Necklace != null)
                            Necklace.Unequip(Owner, false);
                        Necklace = itm;
                        break;
                    case ItemLocation.Armor:
                        if (Armor != null)
                            Armor.Unequip(Owner, false);
                        Armor = itm;
                        break;
                    case ItemLocation.WeaponR:
                        if(WeaponR != null)
                            WeaponR.Unequip(Owner, false);
                        WeaponR = itm;
                        break;
                    case ItemLocation.WeaponL:
                        if(WeaponL != null)
                            WeaponL.Unequip(Owner, false);
                        WeaponL = itm;
                        break;
                    case ItemLocation.Ring:
                        if(Ring != null)
                            Ring.Unequip(Owner, false);
                        Ring = itm;
                        break;
                    case ItemLocation.Bottle:
                        if(Bottle != null)
                            Bottle.Unequip(Owner, false);
                        Bottle = itm;
                        break;
                    case ItemLocation.Boots:
                        if(Boots != null)
                            Boots.Unequip(Owner, false);
                        Boots = itm;
                        break;
                    case ItemLocation.Garment:
                        if(Garment != null)
                            Garment.Unequip(Owner, false);
                        Garment = itm;
                        break;
                    case ItemLocation.Fan:
                        if(Fan != null)
                            Fan.Unequip(Owner, false);
                        Fan = itm;
                        break;
                    case ItemLocation.Tower:
                        if(Tower != null)
                            Tower.Unequip(Owner, false);
                        Tower = itm;
                        break;
                    case ItemLocation.Steed:
                        if(Steed != null)
                            Steed.Unequip(Owner, false);
                        Steed = itm;
                        break;

                    case ItemLocation.AccessoryL:
                        if (AccessoryL != null)
                            AccessoryL.Unequip(Owner, false);
                        AccessoryL = itm;
                        break;
                    case ItemLocation.AccessoryR:
                        if (AccessoryR != null)
                            AccessoryR.Unequip(Owner, false);
                        AccessoryR = itm;
                        break;

                    case ItemLocation.SteedArmor:
                        if (SteedArmor != null)
                            SteedArmor.Unequip(Owner, false);
                        SteedArmor = itm;
                        break;
                    case ItemLocation.Crop:
                        if (Crop != null)
                            Crop.Unequip(Owner, false);
                        Crop = itm;
                        break;
                        
                    case ItemLocation.ALTHead:
                        if (ALTHeadgear != null)
                            ALTHeadgear.Unequip(Owner, false);
                        ALTHeadgear = itm;
                        break;
                    case ItemLocation.ALTNecklace:
                        if (ALTNecklace != null)
                            ALTNecklace.Unequip(Owner, false);
                        ALTNecklace = itm;
                        break;
                    case ItemLocation.ALTArmor:
                        if (ALTArmor != null)
                            ALTArmor.Unequip(Owner, false);
                        ALTArmor = itm;
                        break;
                    case ItemLocation.ALTWeaponR:
                        if (ALTWeaponR != null)
                            ALTWeaponR.Unequip(Owner, false);
                        ALTWeaponR = itm;
                        break;
                    case ItemLocation.ALTWeaponL:
                        if (ALTWeaponL != null)
                            ALTWeaponL.Unequip(Owner, false);
                        ALTWeaponL = itm;
                        break;
                    case ItemLocation.ALTRing:
                        if (ALTRing != null)
                            ALTRing.Unequip(Owner, false);
                        ALTRing = itm;
                        break;
                    case ItemLocation.ALTBottle:
                        if (ALTBottle != null)
                            ALTBottle.Unequip(Owner, false);
                        ALTBottle = itm;
                        break;
                    case ItemLocation.ALTBoots:
                        if (ALTBoots != null)
                            ALTBoots.Unequip(Owner, false);
                        ALTBoots = itm;
                        break;
                    case ItemLocation.ALTGarment:
                        if (ALTGarment != null)
                            ALTGarment.Unequip(Owner, false);
                        ALTGarment = itm;
                        break;
                    case ItemLocation.ALTFan:
                        if (ALTFan != null)
                            ALTFan.Unequip(Owner, false);
                        ALTFan = itm;
                        break;
                    case ItemLocation.ALTTower:
                        if (ALTTower != null)
                            ALTTower.Unequip(Owner, false);
                        ALTTower = itm;
                        break;
                    case ItemLocation.ALTSteed:
                        if (ALTSteed != null)
                            ALTSteed.Unequip(Owner, false);
                        ALTSteed = itm;
                        break;
                }
                #endregion
                Owner.Send(new Packet.ItemPacket { Id = itm.UniqueID, Action = ItemAction.Equip, Data1Low = (ushort)loc});
                ShowOthersGear(loc);
                DisplayGears();
                Owner.Recalculate();
            }

            #endregion
            #region Unequip Item
            public void UnequipItem(ItemLocation loc)
            {
                if (Owner.UsesNative5987Game)
                {
                    if (Database.IsItemEquipmentPosition((ushort)loc))
                        TryMoveNativeEquipment(GetItemBySlot(loc), loc, false);
                    return;
                }
                if (Owner.Inventory.Count >= 40 || !Owner.CanAcceptSessionInput()) return;
                var itm = GetItemBySlot(loc);
                if (itm != null)
                {
                    if (Owner.Inventory.ContainsKey(itm.UniqueID))
                        return;
                    Owner.Send(new Packet.ItemPacket { Id = itm.UniqueID, Action = ItemAction.Unequip, Data1Low = itm.Location});
                    itm.Location = 0;
                    Database.ModifyItem(itm.Location, "Position", itm.UniqueID);
                    SetSlot(null, loc);
                    Owner.Inventory.Add(itm.UniqueID, itm);
                    Owner.Recalculate();
                    ShowOthersGear(loc);
                    DisplayGears();
                }
            }
            #endregion
            #region Iterate Equipment  
            public void IterateEquipment(Action<Structures.ItemInfo> action)
            {
                for (var i = ItemLocation.Head; i <= ItemLocation.Crop; i++)
                {
                    var equip = i == ItemLocation.WeaponL ? ActiveWeaponL : GetItemBySlot((ItemLocation)i);
                    if (equip != null)
                    {
                        action(equip);
                    }
                }
            }
            #endregion
            #region Swap Gears
            // What a swap moves, or null. A broken Fan or Tower moves too, as in the original SwapGear.
            private Database.ItemPositionMove[] PlanNativeSwap(System.Collections.Generic.Dictionary<ushort, ItemInfo> slots)
            {
                if (Owner._disguiseGarment != null) return null;
                var moves = new System.Collections.Generic.List<Database.ItemPositionMove>();
                for (ushort main = 1; main <= 12; main++)
                {
                    ushort alt = (ushort)(main + 20);
                    var a = GetItemBySlot((ItemLocation)main);
                    var b = GetItemBySlot((ItemLocation)alt);
                    if (b == null) continue; // original swap selects populated alternate slots
                    if (b.Location != alt || !b.ItemtypeData.HasValue || !NativeEquipSlotAllowed(b, (ItemLocation)main) ||
                        Owner.Inventory.ContainsKey(b.UniqueID)) return null;
                    if (a != null && (a.Location != main || !a.ItemtypeData.HasValue ||
                        !NativeEquipSlotAllowed(a, (ItemLocation)alt) || Owner.Inventory.ContainsKey(a.UniqueID))) return null;
                    slots.Add(main, a); slots.Add(alt, b);
                    moves.Add(new Database.ItemPositionMove(b.UniqueID, alt, main, b.CurrentDura));
                    if (a != null) moves.Add(new Database.ItemPositionMove(a.UniqueID, main, alt, a.CurrentDura));
                }
                if (moves.Count == 0) return null;
                // Validate the resulting pair even when only one hand changes.
                var right = slots.ContainsKey(24) ? slots[24] : WeaponR;
                var left = slots.ContainsKey(25) ? slots[25] : WeaponL;
                if (!NativeHandsFit(slots.ContainsKey(24) ? slots[4] : ALTWeaponR,
                    slots.ContainsKey(25) ? slots[5] : ALTWeaponL)) return null;
                if (!NativeHandsFit(right, left)) return null;
                return moves.ToArray();
            }

            // Existing alternate pairs are moved together, not through intermediate inventory.
            internal bool TrySwapNativeGear()
            {
                var result = Database.ItemMoveResult.Rejected;
                Action execute = () =>
                {
                    var slots = new System.Collections.Generic.Dictionary<ushort, ItemInfo>();
                    result = Owner.CommitNativeItemPositionPlan(() => PlanNativeSwap(slots), () =>
                    {
                        foreach (var s in slots)
                            if (!object.ReferenceEquals(GetItemBySlot((ItemLocation)s.Key), s.Value))
                                throw new InvalidOperationException("Swap state changed");
                        foreach (var s in slots)
                        {
                            ushort dst = (ushort)(s.Key > 20 ? s.Key - 20 : s.Key + 20);
                            if (s.Value != null) s.Value.Location = dst;
                            SetSlot(s.Value, (ItemLocation)dst);
                        }
                    });
                    if (result != Database.ItemMoveResult.Committed) return;
                    foreach (var s in slots)
                        if (s.Value != null) Owner.Send(new Packet.ItemPacket { Id = s.Value.UniqueID, Action = ItemAction.Equip, Data1Low = s.Value.Location });
                    Owner.Recalculate();
                    ShowOthersGear(ItemLocation.Head);
                    DisplayGears();
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
                else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
                if (result == Database.ItemMoveResult.Indeterminate) Owner.Disconnect(false);
                return result == Database.ItemMoveResult.Committed;
            }

            public void SwapGear()
            {
                if (Owner.UsesNative5987Game) { TrySwapNativeGear(); return; }
                //We do NOT unequip items.. Only swap them and update database
                for (ushort I = 21; I <= (ushort)ItemLocation.ALTSteed; I++)
                {
                    //We check each equipped ALT slot... if it's not null we need to swap it with the MAIN slot
                    var altItem = GetItemBySlot((ItemLocation)I);
                    if (altItem != null)
                    {
                        var mainItem = GetItemBySlot((ItemLocation)(I - 20));
                        mainItem.Location = I;
                        altItem.Location = (ushort)(I - 20);
                        Database.ModifyItem(altItem.Location, "Position", altItem.UniqueID);
                        Database.ModifyItem(mainItem.Location, "Position", mainItem.UniqueID);
                        Owner.Send(new Packet.ItemPacket { Id = mainItem.UniqueID, Action = ItemAction.Equip, Data1Low = I });
                        Owner.Send(new Packet.ItemPacket { Id = altItem.UniqueID, Action = ItemAction.Equip, Data1Low = (ushort)(I - 20) });
                        SetSlot(mainItem, (ItemLocation)I);
                        SetSlot(altItem, (ItemLocation)(I - 20));
                    }
                }
                ShowOthersGear(ItemLocation.Head);
                DisplayGears();
            }
            #endregion
            #region
            public void ShowOthersGear(ItemLocation loc)
            {
                switch (loc)
                {
                    case ItemLocation.Head:
                        Owner.SendToScreen(Packet.SpawnPlayerPacket.Create(Owner), false);
                        break;
                    case ItemLocation.Armor: // the look of a player (10014) carries it like the weapons
                        Owner.SendToScreen(Packet.SpawnPlayerPacket.Create(Owner), false);
                        break;
                    case ItemLocation.WeaponL:
                        Owner.SendToScreen(Packet.SpawnPlayerPacket.Create(Owner), false);
                        break;
                    case ItemLocation.WeaponR:
                        Owner.SendToScreen(Packet.SpawnPlayerPacket.Create(Owner), false);
                        break;
                    case ItemLocation.Garment:
                        Owner.SendToScreen(Packet.SpawnPlayerPacket.Create(Owner), false);
                        break;
                    case ItemLocation.Steed:
                        Owner.SendToScreen(Packet.SpawnPlayerPacket.Create(Owner), false);
                        break;
                }
            }
            
            #endregion
            #region DisplayGears
            public void DisplayGears()
            {
                Packet.ItemPacket msg;
                if (Packet.ItemPacket.Create(Owner.UID, ItemAction.DisplayGears, out msg))
                {
                    if (Headgear != null) msg.Gear1 = Headgear.UniqueID;
                    if (Necklace != null) msg.Gear2 = Necklace.UniqueID;
                    if (Armor != null) msg.Gear3 = Armor.UniqueID;
                    if (WeaponR != null) msg.Gear4 = WeaponR.UniqueID;
                    if (WeaponL != null) msg.Gear5 = WeaponL.UniqueID;
                    if (Ring != null) msg.Gear6 = Ring.UniqueID;
                    if (Bottle != null) msg.Gear7 = Bottle.UniqueID;
                    if (Boots != null) msg.Gear8 = Boots.UniqueID;
                    if (Owner._disguiseGarment != null)
                        msg.Gear9 = Owner._disguiseGarment.UniqueID;
                    else if (Garment != null) msg.Gear9 = Garment.UniqueID;
                    //if (Fan != null) msg.Gear10 = Fan.UniqueID;
                   // if (Tower != null) msg.Gear13 = Tower.UniqueID;
                    //if (Steed != null) msg.Gear14 = Steed.UniqueID;
                    if (AccessoryR != null) msg.Gear15 = AccessoryR.UniqueID;
                    if (AccessoryL != null) msg.Gear16 = AccessoryL.UniqueID;
                    if (Owner.UsesNative5987Game)
                    {
                        // Server swap transactions move active items into main slots.
                        msg.Data1 = 0;
                        if (SteedArmor != null) msg.Gear17 = SteedArmor.UniqueID;
                        if (Crop != null) msg.Gear18 = Crop.UniqueID;
                    }
                    else if (Crop != null) msg.Gear17 = Crop.UniqueID;

                    Owner.Send(msg);
                }
            }
            #endregion
        }
    }
}
