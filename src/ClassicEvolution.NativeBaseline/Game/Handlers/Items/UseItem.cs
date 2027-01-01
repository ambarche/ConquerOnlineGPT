using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
namespace Albetros.Game
{
    public partial class Handler
    {
        internal static string StatueUseRefusal(uint map, GuildRank rank)
        {
            if (map != 1038) return "Please place the statue in the guild map.";
            if (rank != GuildRank.GuildLeader && rank != GuildRank.DeputyLeader && rank != GuildRank.Manager)
                return "Only the Guild Leader, Deputy Guild Leader and Branch Manager can place the statue.";
            return null;
        }

        // 5987 Conquer.exe (2108607E), file 0x39DBCF header and fields,
        // 0x39DC76 dispatches request 5, event 9 to the statue window.
        // Canyon action 401: task 150060 and sort 35 stay server-side.
        internal static byte[] StatueLayFrame()
        {
            var frame = new byte[20 + 8];
            frame[0] = 20;
            BitConverter.GetBytes((ushort)2031).CopyTo(frame, 2);
            BitConverter.GetBytes(Environment.TickCount).CopyTo(frame, 4);
            BitConverter.GetBytes(3u).CopyTo(frame, 8); // guild region
            BitConverter.GetBytes(1130u).CopyTo(frame, 12);
            frame[16] = 5; // LayNpc
            frame[18] = 9; // STATUARY_NPC
            return frame;
        }

        internal static bool PoisonStarDrug(uint type)
        {
            switch (type)
            {
                case 1000000: case 1000010: case 1000020: case 1000030: case ShopFile.LifePotion:
                case 1001000: case 1001010: case 1001020: case 1001030: case 1001040:
                case 1002000: case 1002010: case 1002020: case 1002030: case 1002040: case 1002050:
                case 725065: case 725066:
                case 721624: case 721673: case 721626: case 721628: case 720101:
                case 721623: case 721672: case 721625: case 721627: case 720100:
                case 722700: case 723017:
                    return true;
                default: return false;
            }
        }

        public static bool UseItem(ItemPacket itemPacket, Player user)
        {
            if (user.UsesNative5987Game && !Kernel.ExclusiveItemWorldBoundaryHeld)
            {
                bool result = false;
                Kernel.TryRunExclusiveItemMutation(() => result = UseItem(itemPacket, user));
                return result;
            }
            if (!user.Inventory.ContainsKey(itemPacket.Id))
                return false;
            Structures.ItemInfo item = user.Inventory[itemPacket.Id];
            if (PoisonStarDrug(item.StaticID))
            {
                int seconds = user.PoisonStarSeconds;
                if (seconds > 0)
                {
                    user.SendSystemMsg("Poison Star prevents potion and drug use for " + seconds + " more seconds.");
                    return false;
                }
            }
            if (user.UsesNative5987Game && Player.FlowerForStalk(item.StaticID) != 0)
            {
                bool made = user.TryMakeFlower(item);
                if (user.CanAcceptSessionInput())
                    user.SendSystemMsg(made ? "You made a flower. Take a red and a white flower to Carl in Ape City." :
                        "Check your bag for six petals, a pistil and a stalk of the same color.");
                return made;
            }
            // D-071 applies to both client families: never issue non-event Plus Stones.
            if(Database.NovicePackOpening.ConflictsWithD071(item.StaticID)) return false;
            if(user.UsesNative5987Game && Database.NovicePackOpening.IsPack(item.StaticID))
                return user.TryNativeNovicePackOpen(item.UniqueID);
            if(user.UsesNative5987Game && Database.VipLine.Star(item.StaticID)!=0)
                return user.TryNativeVipPack(item);
            if (user.UsesNative5987Game && item.StaticID == 720020)
            {
                string refusal = StatueUseRefusal(user.MapID, user.Guild == null ? GuildRank.None : user.GuildRank);
                if (refusal != null)
                {
                    user.SendSystemMsg(refusal);
                    return false;
                }
                user.Send(StatueLayFrame());
                return true; // Action 150061 consumes it only after successful placement.
            }
            if(user.UsesNative5987Game && GuildTeleporter.Number(item.StaticID)!=0)
                return user.TryNativePlaceTeleporter(item);
            bool native = user.UsesNative5987Game;
            bool remove;
            try
            {
                var rewards = new Player.ItemRewards(user);
                remove = ApplyItemEffect(item, user, rewards);
                if (rewards.Pending)
                {
                    if (remove) user.TryCommitItemRewards(item, rewards);
                    return false;
                }
            }
            catch (Exception error) when (native)
            {
                // A committed operation may only have failed to send its packets.
                // Never infer another debit from a change in the live inventory.
                Console.WriteLine("NATIVE_ITEM_EFFECT_FAIL item={0} type={1}", item.StaticID, Albetros.Game.Kernel.Failure(error));
                if (!user.CanAcceptSessionInput()) user.Disconnect(false);
                return false;
            }
            if (remove) user.RemoveItem(item);
            return false;
        }

        // Everything an item effect can give for good.
        internal static string GrantState(Player user)
        {
            Func<IEnumerable<Structures.ProficiencySpellStructure>, string> levels = known =>
                String.Join(",", known.OrderBy(i => i.ID).Select(i => i.ID + ":" + i.Level));
            return String.Join("|", user.Level, user.Experience, user.Money, user.CP, user.Hair,
                user.BlessingEnds.Ticks, user.ExpBoostEnds.Ticks, user.LuckyTimeEnds.Ticks,
                levels(user.Skills.Values), levels(user.Profs.Values),
                String.Join(",", user.Inventory.Values.OrderBy(i => i.UniqueID).Select(i => i.UniqueID + ":" + i.Amount)));
        }

        // What a firework shows above the player. The names are those of the client (3DEffect.ini); which item shows which one,
        // and that it takes 100 stamina, comes from cq_action 200100 and 200110 of the original database in Canyon.
        internal static string FireworkEffect(uint item)
        {
            return item == 720031 ? "firework-2love" : item == 720032 ? "firework-like" : "firework-1love"; // 720030: UNVERIFIED, its action is not in that database
        }

        // The bundle goes and its contents come in one database transaction, so nothing is left for the caller to remove.
        private static bool OpenBundle(Player user, Structures.ItemInfo bundle, uint type, int count)
        {
            if (!user.TryNativeOpenBundle(bundle, type, count)) user.SendSystemMsg("You need {0} free places in your bag.", count);
            return false;
        }

        internal static uint MoneyBagReward(uint type, uint money)
        {
            switch (type)
            {
                case 723713: return money <= 999700000 ? 300000u : 0u;
                case 723714: return money <= 999200000 ? 800000u : 0u;
                case 723715: return money <= 998800000 ? 1200000u : 0u;
                case 723716: return money <= 998200000 ? 1800000u : 0u;
                case 723717: return money <= 995000000 ? 5000000u : 0u;
                case 723718: return money <= 980000000 ? 20000000u : 0u;
                case 723719: return money <= 975000000 ? 25000000u : 0u;
                case 723720: return money <= 920000000 ? 80000000u : 0u;
                case 723721: return money <= 900000000 ? 100000000u : 0u;
                case 723722: return money <= 700000000 ? 300000000u : 0u;
                case 723723: return money <= 500000000 ? 500000000u : 0u;
                default: return 0;
            }
        }

        // 5987 STR_VIP_Blesstime_2..5. The fourth bonus is the maximum.
        internal static int StoneMinutes(int days, byte vip)
        {
            int percent = vip == 0 ? 0 : vip == 1 ? 10 : vip == 2 ? 15 : vip == 3 ? 20 : 30;
            return days * 1440 * (100 + percent) / 100;
        }

        // Returns false when the item is not used up.
        // AncestorBox 721540, Canyon actions 1050120-1050135.
        internal static uint[] AncestorPrize(int draw)
        {
            if (draw == 0 || draw == 1) return Enumerable.Repeat(1088001u, draw == 0 ? 3 : 5).ToArray();
            return new[] { new uint[] { 1088000, 700031, 700001, 700011, 700062, 700022 }[draw - 2] };
        }

        private static bool ApplyItemEffect(Structures.ItemInfo item, Player user, Player.ItemRewards rewards)
        {
            if (item.StaticID >= 723713 && item.StaticID <= 723723)
            {
                if (user.UsesNative5987Game)
                {
                    user.TryNativeMoneyBag(item);
                    return false;
                }
                uint reward = MoneyBagReward(item.StaticID, user.Money);
                if (reward == 0) return false;
                user.Money += reward;
                return true;
            }
            var mark = SpaceMark.Destination(item.StaticID);
            if (mark != null)
            {
                ushort x, y;
                return mark.Locate(false, out x, out y) && rewards.Travel(item.StaticID, x, y, mark.Map);
            }
            bool remove = true;//All handled items that do NOT specify are removed from inventory.
            switch (item.StaticID)
            {
                case 721540:
                    if (!user.UsesNative5987Game) return false;
                    if (user.Inventory.Count > 36)
                    {
                        user.SendMessage("SYSTEM", user.Name, "Make four free slots before opening the AncestorBox.", 0xffffff, ChatType.Talk);
                        return false;
                    }
                    foreach (uint prize in AncestorPrize(Kernel.RandomNext(8)))
                        rewards.AddItem(prize, bound: item.Free);
                    return true;
                #region Noob potions
                case 721624://15m def pot
                    rewards.Effect(() => { user.AttachStatus(StatusType.DefensePotion, 30, 15 * 60);
                    user.AddEffect1(Effect1.Shield, 15 * 60 * 1000); });
                    break;
                case 721673:
                case 721626://30m def pot
                    rewards.Effect(() => { user.AttachStatus(StatusType.DefensePotion, 30, 30 * 60);
                    user.AddEffect1(Effect1.Shield, 30 * 60 * 1000); });
                    break;
                case 721628://45m def pot
                    rewards.Effect(() => { user.AttachStatus(StatusType.DefensePotion, 30, 45 * 60);
                    user.AddEffect1(Effect1.Shield, 45 * 60 * 1000); });
                    break;
                case 720101://60m def pot
                    rewards.Effect(() => { user.AttachStatus(StatusType.DefensePotion, 30, 60 * 60);
                    user.AddEffect1(Effect1.Shield, 60 * 60 * 1000); });
                    break;
                case 721623://15m attack potion
                    rewards.Effect(() => { user.AttachStatus(StatusType.AttackPotion, 30, 15 * 60);
                    user.AddEffect1(Effect1.Stig, 15 * 60 * 1000); });
                    break;
                case 721672:
                case 721625://30m attack potion
                    rewards.Effect(() => { user.AttachStatus(StatusType.AttackPotion, 30, 30 * 60);
                    user.AddEffect1(Effect1.Stig, 30 * 60 * 1000); });
                    break;
                case 721627://45m attack potion
                    rewards.Effect(() => { user.AttachStatus(StatusType.AttackPotion, 30, 45 * 60);
                    user.AddEffect1(Effect1.Stig, 45 * 60 * 1000); });
                    break;
                case 720100://60m attack potion
                    rewards.Effect(() => { user.AttachStatus(StatusType.AttackPotion, 30, 60 * 60);
                    user.AddEffect1(Effect1.Stig, 60 * 60 * 1000); });
                    break;
                #endregion
                #region ExpPotions

                case 722700:
                    { var until = DateTime.Now.AddMinutes(10);
                        rewards.Timer("ExpTimeExpires", until, () => {
                            user.ExpBoostEnds = until;
                            user.Send(Packet.UpdatePacket.Create(user.UID, UpdateType.DoubleExpTimer, Database.SecondsFromNow(user.ExpBoostEnds)));
                        });
                    break;}
                case 723017:
                    {
                        var until = DateTime.Now.AddMinutes(60);
                        rewards.Timer("ExpTimeExpires", until, () => {
                            user.ExpBoostEnds = until;
                            user.Send(Packet.UpdatePacket.Create(user.UID, UpdateType.DoubleExpTimer, Database.SecondsFromNow(user.ExpBoostEnds)));
                        });
                        break;
                    }
                #endregion
                #region HeavensBlessing
                case 1200000:
                    {
                        var until = DateTime.Now.AddMinutes(StoneMinutes(3, user.VipLevel));
                        rewards.Timer("HeavenBlessExpires", until, () => {
                            user.BlessingEnds = until;
                            user.Send(Packet.UpdatePacket.Create(user.UID, UpdateType.HeavensBlessing, user.BlessingSeconds()));
                        });
                        break;
                    }
                case 1200001:
                    {
                        var until = DateTime.Now.AddMinutes(StoneMinutes(7, user.VipLevel));
                        rewards.Timer("HeavenBlessExpires", until, () => {
                            user.BlessingEnds = until;
                            user.Send(Packet.UpdatePacket.Create(user.UID, UpdateType.HeavensBlessing, user.BlessingSeconds()));
                        });
                        break;
                    }
                case 1200002:
                    {
                        var until = DateTime.Now.AddMinutes(StoneMinutes(30, user.VipLevel));
                        rewards.Timer("HeavenBlessExpires", until, () => {
                            user.BlessingEnds = until;
                            user.Send(Packet.UpdatePacket.Create(user.UID, UpdateType.HeavensBlessing, user.BlessingSeconds()));
                        });
                        break;
                    }
                #endregion
                #region HairDye
                case 1060030:
                case 1060040:
                case 1060050:
                case 1060060:
                case 1060070:
                case 1060080:
                case 1060090:
                    rewards.Dye((ushort)(item.StaticID / 10 % 100));
                    break;
                #endregion
                #region Arrows
                case 1050000://lucky
                case 1050001://iron
                case 1050002://speed
                case 1050020:
                case 1050021:
                case 1050022:
                case 1050023:
                case 1050030:
                case 1050031:
                case 1050032:
                case 1050033:
                case 1050040:
                case 1050041:
                case 1050042:
                case 1050043:
                case 1050050:
                case 1050051:
                case 1050052:
                    {
                        if (user.UsesNative5987Game)
                        {
                            user.Equipment.TryMoveNativeEquipment(item, ItemLocation.WeaponL, true);
                            return false;
                        }
                        user.Equipment.EquipItem(item, ItemLocation.WeaponL);
                        break;
                    }
                #endregion
                #region Packed Items
                #region Steeds

                case 723855: //+1Maroon
                    remove = rewards.AddSteed(251, 124, 0, 1) || !user.UsesNative5987Game;
                    break;
                case 723856: //+1White
                    remove = rewards.AddSteed(0, 251, 124, 1) || !user.UsesNative5987Game;
                    break;
                case 723859: //+1Black
                    remove = rewards.AddSteed(124, 0, 251, 1) || !user.UsesNative5987Game;
                    break;
                case 723860: //+3Maroon
                    remove = rewards.AddSteed(251, 124, 0, 3) || !user.UsesNative5987Game;
                    break;
                case 723861: //+3White
                    remove = rewards.AddSteed(0, 251, 124, 3) || !user.UsesNative5987Game;
                    break;
                case 723862: //+3Black
                    remove = rewards.AddSteed(124, 0, 251, 3) || !user.UsesNative5987Game;
                    break;
                case 723863: //+6Maroon
                    remove = rewards.AddSteed(251, 124, 0, 6) || !user.UsesNative5987Game;
                    break;
                case 723864: //+6White
                    remove = rewards.AddSteed(0, 251, 124, 6) || !user.UsesNative5987Game;
                    break;
                case 723865: //+6Black
                    remove = rewards.AddSteed(124, 0, 251, 6) || !user.UsesNative5987Game;
                    break;

                    #endregion
                #region Met/DB Scrolls

                case 720027:
                    if (user.UsesNative5987Game) return OpenBundle(user, item, 1088001, 10);
                    if (user.Inventory.Count < 30)
                        rewards.AddItems(1088001, 10);
                    else
                        remove = false;
                    break;
                case 720028:
                    if (user.UsesNative5987Game) return OpenBundle(user, item, 1088000, 10);
                    if (user.Inventory.Count < 30)
                        rewards.AddItems(1088000, 10);
                    else
                        remove = false;
                    break;

                    #endregion
                #region Stones

                case 723712:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(730001, 5, 1);
                    else
                        remove = false;
                    break;

                    #endregion
                #region Gems

                case 727060:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700121, 5);
                    else
                        remove = false;
                    break;
                case 727061:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700101, 5);
                    else
                        remove = false;
                    break;
                case 727062:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700041, 5);
                    else
                        remove = false;
                    break;
                case 727063:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700031, 5);
                    else
                        remove = false;
                    break;
                case 727064:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700021, 5);
                    else
                        remove = false;
                    break;
                case 727065:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700011, 5);
                    else
                        remove = false;
                    break;
                case 727066:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700001, 5);
                    else
                        remove = false;
                    break;
                case 727067:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700051, 5);
                    else
                        remove = false;
                    break;
                case 727068:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700061, 5);
                    else
                        remove = false;
                    break;
                case 727069:
                    if (user.Inventory.Count < 35)
                        rewards.AddItems(700071, 5);
                    else
                        remove = false;
                    break;

                    #endregion
                #region Novice
                case 727026://Level 1 pack
                    {
                        if (user.Level < 1 || user.Inventory.Count >= 22)
                        {
                            remove = false;
                            break;
                        }

                        switch (user.ProfessionSort)
                        {
                            case ProfessionSort.Trojan: user.AddItem(410005, 0, 0, 0, 0, 0, true); break;
                            case ProfessionSort.Archer: user.AddItems(1050000, 5); user.AddItem(410901, 0, 0, 0, 0, 0, true); break;
                            case ProfessionSort.Warrior: user.AddItem(410005, 0, 0, 0, 0, 0, true);  break;
                            case ProfessionSort.Ninja: user.AddItem(601005, 0, 0, 0, 0, 0, true);  break;
                            case ProfessionSort.Monk: user.AddItem(610005, 0, 0, 0, 0, 0, true);  break;
                            //410005
                            case ProfessionSort.InternTaoist:
                            case ProfessionSort.WaterTaoist:
                            case ProfessionSort.FireTaoist:
                                {
                                    user.AddItems(1001010, 5);
                                    user.AddItem(421005, 0, 0, 0, 0, 0, true);
                                    break;
                                }
                        }
                        user.Money += 5000;
                        user.AddItems(1000010, 5);
                        user.AddItem(1060020);
                        user.AddItem(1060022);
                        user.AddItem(1060023);//721624
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(727027, 0, 0, 0, 0, 0, true);
                        break;
                    }
                case 727027://5 pack 
                    if (user.Level < 5 || user.Inventory.Count >= 22)
                    {
                        remove = false;
                        break;
                    }
                    user.Money += 500;
                    user.AddItems(1000020, 5);
                    user.AddItems(1001020, 5);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(727028, 0, 0, 0, 0, 0, true);
                    break;
                case 727028://10 pack
                    if (user.Level < 10 || user.Inventory.Count >= 22)
                    {
                        remove = false;
                        break;
                    }
                    user.AddItems(1000020, 5);
                    user.AddItems(1001020, 5);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(727029, 0, 0, 0, 0, 0, true);
                    break;
                case 727029://15 pack
                    if (user.Level < 15 || user.Inventory.Count >= 22)
                    {
                        remove = false;
                        break;
                    }
                    user.AddItems(1000030, 5);
                    user.AddItems(1001030, 5);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(727030, 0, 0, 0, 0, 0, true);
                    break;
                case 727030://20 pack
                    if (user.Level < 20 || user.Inventory.Count >= 22)
                    {
                        remove = false;
                        break;
                    }
                    user.AddItems(1000030, 5);
                    user.AddItems(1001030, 5);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(727031, 0, 0, 0, 0, 0, true);
                    break;
                case 727031://25 pack
                    if (user.Level < 25 || user.Inventory.Count >= 22)
                    {
                        remove = false;
                        break;
                    }
                    user.AddItem(730001, 1);//+1 stone
                    user.AddItems(1000030, 5);
                    user.AddItems(1001030, 5);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(727032, 0, 0, 0, 0, 0, true);
                    break;
                case 727032://30 pack
                    if (user.Level < 30 || user.Inventory.Count >= 22)
                    {
                        remove = false;
                        break;
                    }
                    user.AddItem(1088001);//meteor
                    user.AddItems(1000030, 5);
                    user.AddItems(1001030, 5);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(727033, 0, 0, 0, 0, 0, true);
                    break;
                case 727033://35 pack
                    if (user.Level < 35 || user.Inventory.Count >= 22)
                    {
                        remove = false;
                        break;
                    }
                    user.AddItem(730001, 1);//+1 stone
                    user.AddItems(1002000, 5);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(727034, 0, 0, 0, 0, 0, true);
                    break;
                case 727034://40 pack
                    if (user.Level < 40 || user.Inventory.Count >= 22)
                    {
                        remove = false;
                        break;
                    }
                    user.AddItem(1200000);//small pray stone
                    user.AddItems(1002000, 5);
                    user.AddItems(1001040, 5);
                    user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    user.AddItem(721623, 0, 0, 0, 0, 0, true);
                    user.AddItem(727035, 0, 0, 0, 0, 0, true);
                    break;
                case 727035:
                    if (user.Level >= 45 && user.Inventory.Count <= 26) // done
                    {
                        if (user.Profession < 100)
                            user.AddItems(1002000, 10);
                        else
                            user.AddItems(1001030, 10);
                        user.AddItem(723017, 0, 0, 0, 0, 0, true);
                        user.AddItem(727036, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727036:
                    if (user.Level >= 50 && user.Inventory.Count <= 36) // done
                    {
                        user.AddSteed(251, 124, 0, 0);
                        user.AddItem(727037, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727037:
                    if (user.Level >= 55 && user.Inventory.Count <= 35 && user.Money <= 999980000) // done
                    {
                        user.Money += 20000;
                        user.AddItem(1200000, 0, 0, 0, 0, 0, true);
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(727038, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727038:
                    if (user.Level >= 60 && user.Inventory.Count <= 23) // done
                    {
                        if (user.Profession < 100)
                            user.AddItems(1002010, 10);
                        else
                            user.AddItems(1001040, 10);
                        user.AddItem(1060020);
                        user.AddItems(1060022, 2);
                        user.AddItem(727039, 0, 0, 0, 0, 0, true);
                        user.AddItem(723017, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727039:
                    if (user.Level >= 65 && user.Inventory.Count <= 35) // done
                    {
                        user.AddItem(723700, 0, 0, 0, 0, 0, true);
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(727040, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727040:
                    if (user.Level >= 70 && user.Inventory.Count <= 36) // done
                    {
                        if (user.Profession <= 15)
                            user.AddItem(721936, 0, 0, 0, 0, 0, true);
                        if (user.Profession >= 20 && user.Profession <= 25)
                            user.AddItem(721939, 0, 0, 0, 0, 0, true);
                        if (user.Profession >= 40 && user.Profession <= 45)
                            user.AddItem(721937, 0, 0, 0, 0, 0, true);
                        if (user.Profession >= 100 && user.Profession <= 145)
                            user.AddItem(721938, 0, 0, 0, 0, 0, true);
                        if (user.Profession >= 50 && user.Profession <= 55)
                            user.AddItem(722089, 0, 0, 0, 0, 0, true);
                        if (user.Profession >= 60 && user.Profession <= 65)
                            user.AddItem(720946, 0, 0, 0, 0, 0, true);
                        user.AddItem(727041, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727041:
                    if (user.Level >= 75 && user.Inventory.Count <= 35) // done
                    {
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(730001, 1, 0, 0, 0, 0);
                        user.AddItem(727042, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727042:
                    if (user.Level >= 80 && user.Money <= 999950000 && user.Inventory.Count <= 36) // done
                    {
                        user.Money += 50000;
                        user.AddItem(723017, 0, 0, 0, 0, 0, true);
                        user.AddItem(727043, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727043:
                    if (user.Level >= 85 && user.Inventory.Count <= 33) // done
                    {
                        user.AddItem(1060020);
                        user.AddItems(1060024, 2);
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(727044, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727044:
                    if (user.Level >= 90 && user.Inventory.Count <= 36) // done
                    {
                        user.AddItem(723700, 0, 0, 0, 0, 0, true);
                        user.AddItem(727045, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727045:
                    if (user.Level >= 95 && user.Inventory.Count <= 36) // done
                    {
                        if (user.Profession < 100)
                            user.AddItem(120188, 0, 0, 0, 0, 0, true);
                        else
                            user.AddItem(121188, 0, 0, 0, 0, 0, true);
                        user.AddItem(727046, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                        user.AddItem(721624, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727046:
                    if (user.Level >= 100 && user.Inventory.Count <= 33) // done
                    {
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(727047, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727047:
                    if (user.Level >= 105 && user.Inventory.Count <= 35)
                    {
                        user.AddItem(1060020);
                        user.AddItems(1060021, 2);
                        user.AddItem(727048, 0, 0, 0, 0, 0, true);
                        user.AddItem(723017, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727048:
                    if (user.Level >= 110 && user.Money <= 999950000 && user.Inventory.Count <= 38)
                    {
                        user.Money += 50000;
                        user.AddItem(730003, 3, 0, 0, 0, 0);
                        user.AddItem(727049, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727049:
                    if (user.Level >= 115 && user.Inventory.Count <= 37)
                    {
                        user.AddItem(723700, 0, 0, 0, 0, 0, true);
                        user.AddItem(1088001, 0, 0, 0, 0, 0, true);
                        user.AddItem(727050, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 727050:
                    if (user.Level >= 120 && user.Inventory.Count <= 39)
                    {
                        if (user.Profession <= 15)
                            user.AddItem(130109, 2, 0, 0, 0, 0, true);
                        if (user.Profession >= 20 && user.Profession <= 25)
                            user.AddItem(131109, 2, 0, 0, 0, 0, true);
                        if (user.Profession >= 40 && user.Profession <= 45)
                            user.AddItem(133109, 2, 0, 0, 0, 0, true);
                        if (user.Profession >= 100 && user.Profession <= 145)
                            user.AddItem(134109, 2, 0, 0, 0, 0, true);
                        if (user.Profession >= 50 && user.Profession <= 55)
                            user.AddItem(135109, 2, 0, 0, 0, 0, true);
                        if (user.Profession >= 60 && user.Profession <= 65)
                            user.AddItem(136109, 2, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                #endregion
                #region Bound Uni Lv40
                case 721940: // Trojan
                    if (user.Inventory.Count < 33)
                    {
                        rewards.AddItem(118037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(130037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(480077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(480077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(150077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(120067, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(160077, 0, 0, 0, 0, 0, true);
                        rewards.AddSkill(1110, 0, 0);//cyclone
                        rewards.AddSkill(1015, 0, 0);//xp accuracy
                        rewards.AddSkill(1045, 4, 0);//fastblade
                        rewards.AddSkill(7020, 1, 0);//rage
                        rewards.AddSkill(1046, 4, 0);//scent sword
                        rewards.AddProf(480, 4, 0);//Club Prof
                        rewards.AddProf(410, 4, 0);//Blade Prof
                        rewards.AddProf(420, 4, 0);//Sword Prof
                    }
                    else
                        remove = false;
                    break;
                case 721941: // Archer
                    if (user.Inventory.Count < 33)
                    {
                        rewards.AddItem(113017, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(133017, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(500067, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(150077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(120067, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(160077, 0, 0, 0, 0, 0, true);
                        rewards.AddProf(500, 4, 0);//Bow Prof
                        rewards.AddProf(410, 4, 0);//Blade Prof
                        rewards.AddProf(420, 4, 0);//Sword Prof
                        rewards.AddSkill(1045, 4, 0);//fastblade
                        rewards.AddSkill(1046, 4, 0);//scent sword
                        rewards.AddSkill(8001, 0, 0);//scatter
                        rewards.AddSkill(8002, 0, 0);//xp fly
                    }
                    else
                        remove = false;
                    break;
                case 721942: // Tao
                    if (user.Inventory.Count < 34)
                    {
                        rewards.AddItem(114037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(134037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(421077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(152067, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(121067, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(160077, 0, 0, 0, 0, 0, true);
                        rewards.AddProf(410, 4, 0);//Blade Prof
                        rewards.AddProf(420, 4, 0);//Sword Prof
                        rewards.AddSkill(1045, 4, 0);//fastblade
                        rewards.AddSkill(1046, 4, 0);//scent sword
                        rewards.AddSkill(1000, 4, 0);//thunder
                        rewards.AddSkill(1001, 0, 0);//fire
                        rewards.AddSkill(1005, 4, 0);//cure
                    }
                    else
                        remove = false;
                    break;
                case 721943: // Warrior
                    if (user.Inventory.Count < 34)
                    {
                        rewards.AddItem(111037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(131037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(900007, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(480077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(150077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(120067, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(160077, 0, 0, 0, 0, 0, true);
                        rewards.AddSkill(1025, 0, 0);//superman
                        rewards.AddSkill(1020, 0, 0);//xp shield
                        rewards.AddSkill(1015, 0, 0);//xp accuracy
                        rewards.AddSkill(7020, 1, 0);//rage
                        rewards.AddSkill(1045, 4, 0);//fastblade
                        rewards.AddSkill(1046, 4, 0);//scent sword
                        rewards.AddProf(480, 4, 0);//Club Prof
                        rewards.AddProf(410, 4, 0);//Blade Prof
                        rewards.AddProf(420, 4, 0);//Sword Prof
                    }
                    else
                        remove = false;
                    break;
                case 722090: // Ninja
                    if (user.Inventory.Count < 33)
                    {
                        rewards.AddItem(112037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(135037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(601077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(601077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(150077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(120067, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(160077, 0, 0, 0, 0, 0, true);
                        rewards.AddProf(601, 4, 0);//Katana Prof
                        rewards.AddProf(410, 4, 0);//Blade Prof
                        rewards.AddProf(420, 4, 0);//Sword Prof
                        rewards.AddSkill(1045, 4, 0);//fastblade
                        rewards.AddSkill(1046, 4, 0);//scent sword
                        rewards.AddSkill(6000, 0, 0);//tfb
                        rewards.AddSkill(6011, 0, 0);//fatal strike
                    }
                    else
                        remove = false;
                    break;
                case 720947: // Monk
                    if (user.Inventory.Count < 33)
                    {
                        rewards.AddItem(143037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(136037, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(610077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(610077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(150077, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(120067, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(160077, 0, 0, 0, 0, 0, true);
                        rewards.AddProf(610, 4, 0);//Bead Prof
                        rewards.AddProf(410, 4, 0);//Blade Prof
                        rewards.AddProf(420, 4, 0);//Sword Prof
                        rewards.AddSkill(1045, 4, 0);//fastblade
                        rewards.AddSkill(10490, 0, 0);//trip atk
                        rewards.AddSkill(10381, 0, 0);//palm
                        rewards.AddSkill(10415, 0, 0);//whirlwind
                        rewards.AddSkill(1046, 4, 0);//scent sword
                        rewards.AddSkill(10390, 0, 0);//oblivion
                    }
                    else
                        remove = false;
                    break;
                #endregion
                #region Bound Elite Lv70
                case 721936: // Trojan
                    if (user.Inventory.Count < 38)
                    {
                        rewards.AddItem(480137, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(130067, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 721939: // Warrior
                    if (user.Inventory.Count < 38)
                    {
                        rewards.AddItem(480137, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(131067, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 721937: // Archer
                    if (user.Inventory.Count < 38)
                    {
                        rewards.AddItem(500127, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(133047, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 721938: // Tao
                    if (user.Inventory.Count < 38)
                    {
                        rewards.AddItem(421137, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(134067, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 722089: // Ninja
                    if (user.Inventory.Count < 38)
                    {
                        rewards.AddItem(601137, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(135067, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                case 720946: // Monk
                    if (user.Inventory.Count < 38)
                    {
                        rewards.AddItem(610137, 0, 0, 0, 0, 0, true);
                        rewards.AddItem(136067, 0, 0, 0, 0, 0, true);
                    }
                    else
                        remove = false;
                    break;
                #endregion
                case 727451: //was praying pack going to change to luckytime
                    {
                        var until = DateTime.Now.AddMinutes(20);
                        rewards.Timer("LuckyTimeExpires", until, () => {
                            user.LuckyTimeEnds = until;
                            user.Send(Packet.UpdatePacket.Create(user.UID, UpdateType.LuckyTimeTimer, Database.MsFromNow(user.LuckyTimeEnds)));
                        });
                        break;
                    }
                #endregion
                #region ExpBalls
                case 723834:
                case 723911:
                case 723700:
                    {
                        if (user.Level >= 130)
                        {
                            remove = false;
                            break;
                        }
                        remove = rewards.Experience(true, 600);
                        break;
                    }
                #region PowerExpBall
                case 723744://bound
                    if (user.Level > 129)
                    {
                        user.Send(new Packet.TalkPacket("The PowerExpBall can only be used below level 130"));
                        remove = false;
                        break;
                    }
                    remove = rewards.Experience(false, Calculations.Experience.LevelExperience(user.Level) / 10);
                    break;
                case 722057://special
                    if (user.Level > 129)
                    {
                        user.Send(new Packet.TalkPacket("The PowerExpBall can only be used below level 130"));
                        remove = false;
                        break;
                    }
                    remove = rewards.Experience(false, Calculations.Experience.LevelExperience(user.Level) / 10);
                    break;
                #endregion
                #endregion
                #region Health Potions
                case 1000000:
                    rewards.RestoreHealth(70);
                    break;
                case 1000010:
                    rewards.RestoreHealth(100);
                    break;
                case 1000020:
                    rewards.RestoreHealth(250);
                    break;
                case 1000030:
                    rewards.RestoreHealth(500);
                    break;
                case 1002000:
                    rewards.RestoreHealth(800);
                    break;
                case 1002010:
                    rewards.RestoreHealth(1200);
                    break;
                case 1002020:
                    rewards.RestoreHealth(2000);
                    break;
                case 1002050:
                    rewards.RestoreHealth(3000);
                    break;
                case 720030: // Firework
                case 720031: // EndlessLove
                case 720032: // MyWish
                    if (user.Stamina < 100)
                    {
                        user.SendSystemMsg("Sorry, you can not use firework until you have full stamina.");
                        return false;
                    }
                    rewards.Effect(() => { user.Stamina -= 100;
                    user.SendToScreen(StringPacket.Create(StringAction.RoleEffect, FireworkEffect(item.StaticID), user.UID), true); });
                    break;
                // Bundles of three; cq_action 50510, 50520 and 50530.
                case 720011: // Panacea
                case 720012: // Ginseng
                case 720013: // Vanilla
                    if (user.UsesNative5987Game) return OpenBundle(user, item, 1002000 + 10 * (item.StaticID - 720011), 3);
                    remove = user.AddItems(1002000 + 10 * (item.StaticID - 720011), 3);
                    break;
                // Sold by the 5987 client; the amounts are those of its itemtype.dat.
                case ShopFile.LifePotion:
                    rewards.RestoreHealth(5000);
                    break;
                case 725065: // 7StarOintment
                    rewards.RestoreHealth(8000);
                    break;
                case 725066: // SerenityPill
                    rewards.RestoreMana(8000);
                    break;
                // One stack of five, so in one transaction: all of them, or nothing and the pouch stays.
                case 725067: // 7StarPouch
                    remove = rewards.AddItem(new Structures.ItemInfo(725065) { Amount = 5 });
                    break;
                case 725068: // SerenityPouch
                    remove = rewards.AddItem(new Structures.ItemInfo(725066) { Amount = 5 });
                    break;
                #endregion
                #region Mana Potions
                case 1001000: // Agrypnotic
                    rewards.RestoreMana(70);
                    break;
                case 1001010: // Tonic
                    rewards.RestoreMana(200);
                    break;
                case 1001020: // PearlOintment
                    rewards.RestoreMana(450);
                    break;
                case 1001030: // RecoveryPill
                    rewards.RestoreMana(1000);
                    break;
                case 1001040: // SoulPill
                    rewards.RestoreMana(2000);
                    break;
                case 1002030: // RefreshingPill
                    rewards.RestoreMana(3000);
                    break;
                case 1002040: // ChantPill
                    rewards.RestoreMana(4500);
                    break;
                #endregion
                #region City Scrolls
                case 1060020://tc
                    remove = rewards.Travel(item.StaticID, 439, 384, 1002) || !user.UsesNative5987Game;
                    break;
                case 1060021://dc
                    remove = rewards.Travel(item.StaticID, 495, 649, 1000) || !user.UsesNative5987Game;
                    break;
                case 1060022://ape
                    remove = rewards.Travel(item.StaticID, 567, 588, 1020) || !user.UsesNative5987Game;
                    break;
                case 1060023://castle
                    remove = rewards.Travel(item.StaticID, 190, 271, 1011) || !user.UsesNative5987Game;
                    break;
                case 1060024://bi
                    remove = rewards.Travel(item.StaticID, 714, 578, 1015) || !user.UsesNative5987Game;
                    break;
                #endregion

                #region Skill Books
                    /*
                case 721113://TyrantAuraBook 10395
                    {
                        if (!user.Skills.ContainsKey(10395))
                            rewards.AddSkill(10395, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721114://FendAuraBook 10410
                    {
                        if (!user.Skills.ContainsKey(10410))
                            rewards.AddSkill(10410, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721141://MetalAuraTome 10420
                    {
                        if (!user.Skills.ContainsKey(10420))
                            rewards.AddSkill(10420, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721142://WoodAuraTome 10421
                    {
                        if (!user.Skills.ContainsKey(10421))
                            rewards.AddSkill(10421, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721143://WaterAuraTome 10422
                    {
                        if (!user.Skills.ContainsKey(10422))
                            rewards.AddSkill(10422, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721144://FireAuraTome 10423
                    {
                        if (!user.Skills.ContainsKey(10423))
                            rewards.AddSkill(10423, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721145://EarthAuraTome 10424
                    {
                        if (!user.Skills.ContainsKey(10424))
                            rewards.AddSkill(10424, 0, 0);
                        else
                            remove = false;
                        break;
                    }*/
                case 721157://DragonTail 11000
                    {
                        if (!user.Skills.ContainsKey(11000))
                            rewards.AddSkill(11000, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721158://ViperFang 11005
                    {
                        if (!user.Skills.ContainsKey(11005))
                            rewards.AddSkill(11005, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721273://LonghammerSkill Halt 1300
                    {
                        if (!user.Skills.ContainsKey(1300))
                            rewards.AddSkill(1300, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721274://HalbertSkill StrandedMonster 5020
                    {
                        if (!user.Skills.ContainsKey(5020))
                            rewards.AddSkill(5020, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721275://SpearSkill ViperFang 11005
                    {
                        if (!user.Skills.ContainsKey(11005))
                            rewards.AddSkill(11005, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721276://DaggerSkill Penetration 1290
                    {
                        if (!user.Skills.ContainsKey(1290))
                            rewards.AddSkill(1290, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721277://WandSkill Snow 5010
                    {
                        if (!user.Skills.ContainsKey(5010))
                            rewards.AddSkill(5010, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721278://GlaiveSkill WideStrike 1250
                    {
                        if (!user.Skills.ContainsKey(1250))
                            rewards.AddSkill(1250, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721279://PoleaxeSkill Boreas 5050
                    {
                        if (!user.Skills.ContainsKey(5050))
                            rewards.AddSkill(5050, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721280://HookSkill Seizer 7000
                    {
                        if (!user.Skills.ContainsKey(7000))
                            rewards.AddSkill(7000, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721281://AxeSkill Earthquake 7010
                    {
                        if (!user.Skills.ContainsKey(7010))
                            rewards.AddSkill(7010, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721282://ClubSkill Rage 7020
                    {
                        if (!user.Skills.ContainsKey(7020))
                            rewards.AddSkill(7020, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721283://ScepterSkill Celestial 7030
                    {
                        if (!user.Skills.ContainsKey(7030))
                            rewards.AddSkill(7030, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721284://WhipSkill Roamer 7040
                    {
                        if (!user.Skills.ContainsKey(7040))
                            rewards.AddSkill(7040, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721287://SwordSkill Phoenix 5030
                    {
                        if (!user.Skills.ContainsKey(5030))
                            rewards.AddSkill(5030, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 721288://HammerSkill Boom 1040
                    {
                        if (!user.Skills.ContainsKey(1040))
                            rewards.AddSkill(1040, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725000://thunder
                    {
                        if (!user.Skills.ContainsKey(1000) && user.Spirit >= 20)
                            rewards.AddSkill(1000, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725001://Fire
                    {
                        if (!user.Skills.ContainsKey(1001) && user.Spirit >= 80 && (user.ProfessionSort == ProfessionSort.FireTaoist || user.ProfessionSort == ProfessionSort.WaterTaoist || user.ProfessionSort == ProfessionSort.InternTaoist))
                            rewards.AddSkill(1001, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725002://Tornado 1002
                    {
                        if (!user.Skills.ContainsKey(1002) && user.Spirit >= 160 && user.ProfessionSort == ProfessionSort.FireTaoist)
                            rewards.AddSkill(1002, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725003://Cure 1005
                    {
                        if (!user.Skills.ContainsKey(1005) && user.Spirit >=30)
                            rewards.AddSkill(1005, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725004://Lightning 1010
                    {
                        if (!user.Skills.ContainsKey(1010)&&(user.ProfessionSort == ProfessionSort.FireTaoist || user.ProfessionSort == ProfessionSort.WaterTaoist || user.ProfessionSort == ProfessionSort.InternTaoist))
                            rewards.AddSkill(1010, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725005://FastBlade 1045
                    {
                        if (!user.Skills.ContainsKey(1045))
                            rewards.AddSkill(1045, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725010://ScentSword 1046
                    {
                        if (!user.Skills.ContainsKey(1046))
                            rewards.AddSkill(1046, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725011://WideStrike 1250
                    {
                        if (!user.Skills.ContainsKey(1250))
                            rewards.AddSkill(1250, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725012://SpeedGun 1260
                    {
                        if (!user.Skills.ContainsKey(1260))
                            rewards.AddSkill(1260, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725013://Penetration 1290
                    {
                        if (!user.Skills.ContainsKey(1290))
                            rewards.AddSkill(1290, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725014://Halt 1300
                    {
                        if (!user.Skills.ContainsKey(1300))
                            rewards.AddSkill(1300, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725015://DivineHare 1350
                    {
                        if (!user.Skills.ContainsKey(1350) && user.ProfessionSort == ProfessionSort.WaterTaoist && user.Level >= 54)
                            rewards.AddSkill(1350, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725016://NightDevil 1360
                    {
                        if (!user.Skills.ContainsKey(1360) )
                            rewards.AddSkill(1360, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725018://Dance2 1380
                    {
                        if (!user.Skills.ContainsKey(1380))
                            rewards.AddSkill(1380, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725019://Dance3 1385
                    {
                        if (!user.Skills.ContainsKey(1385))
                            rewards.AddSkill(1385, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725020://Dance4 1390
                    {
                        if (!user.Skills.ContainsKey(1390))
                            rewards.AddSkill(1390, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725021://Dance5 1395
                    {
                        if (!user.Skills.ContainsKey(1395))
                            rewards.AddSkill(1395, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725022://Dance6 1400
                    {
                        if (!user.Skills.ContainsKey(1400))
                            rewards.AddSkill(1400, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725023://Dance7 1405
                    {
                        if (!user.Skills.ContainsKey(1405))
                            rewards.AddSkill(1405, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725024://Dance8 1410
                    {
                        if (!user.Skills.ContainsKey(1410))
                            rewards.AddSkill(1410, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725025://FlyingMoon 1320
                    {
                        if (!user.Skills.ContainsKey(1320) && user.ProfessionSort == ProfessionSort.Warrior)
                            rewards.AddSkill(1320, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725026://Snow 5010
                    {
                        if (!user.Skills.ContainsKey(5010))
                            rewards.AddSkill(5010, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725027://StrandedMonster 5020
                    {
                        if (!user.Skills.ContainsKey(5020))
                            rewards.AddSkill(5020, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725028://SpeedLightning 5001
                    {
                        if (!user.Skills.ContainsKey(5001) &&user.Level >= 70 && (user.ProfessionSort == ProfessionSort.FireTaoist || user.ProfessionSort == ProfessionSort.WaterTaoist))
                            rewards.AddSkill(5001, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725029://Phoenix 5030
                    {
                        if (!user.Skills.ContainsKey(5030))
                            rewards.AddSkill(5030, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725030://Boom 5040
                    {
                        if (!user.Skills.ContainsKey(5040))
                            rewards.AddSkill(5040, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725031://Boreas 5050
                    {
                        if (!user.Skills.ContainsKey(5050))
                            rewards.AddSkill(5050, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725040://Seizer 7000
                    {
                        if (!user.Skills.ContainsKey(7000))
                            rewards.AddSkill(7000, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725041://Earthquake 7010
                    {
                        if (!user.Skills.ContainsKey(7010))
                            rewards.AddSkill(7010, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725042://Rage 7020
                    {
                        if (!user.Skills.ContainsKey(7020))
                            rewards.AddSkill(7020, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725043://Celestial 7030
                    {
                        if (!user.Skills.ContainsKey(7030))
                            rewards.AddSkill(7030, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                case 725044://Roamer 7040
                    {
                        if (!user.Skills.ContainsKey(7040))
                            rewards.AddSkill(7040, 0, 0);
                        else
                            remove = false;
                        break;
                    }
                #endregion
                default:
                    remove = false;
                    if (user.UsesNative5987Game) user.SendSystemMsg("This item cannot be used by itself. ({0})", item.StaticID);
                    else user.SendMessage("SYSTEM", user.Name, "Unknown item usage for item ID: " + item.StaticID, 0xffffff, Core.Enum.ChatType.Talk);
                    break;
            }
            return remove;
        }
    }
}
