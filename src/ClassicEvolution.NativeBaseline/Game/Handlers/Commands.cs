using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Albetros.Core.Database;
using Albetros.Core.Enum;
using Albetros.Core.Util;
using Albetros.Game.Packet;

namespace Albetros.Game
{
    public partial class Handler
    {
        private static readonly Dictionary<string, Func<Player, string[], bool>> _handlers;
        private static readonly List<string> _validPacketTypes;

        static Handler()
        {
            _handlers = new Dictionary<string, Func<Player, string[], bool>>
                            {
                                // player commands
                                { "/itm", Command_ITM },
                                { "/dc", Command_Disconnect },
                                { "/test", Command_Test },
                                { "/disguise", Command_ShowGear },
                                { "/clearinventory", Command_ClearInventory },
                                { "/effect", Command_Effect },
                                { "/revive", Command_Revive },
                                { "/report", Command_Report },
                                { "/runpoker", Command_RunRound },
                                { "/tablestat", Command_Tablestat },   
                                { "/option", Command_Option },    
                                { "/arena", Command_Arena },    
                                { "/permission", Command_Score },     
                                { "/xp", Command_Xp },      
                                { "/offset", Command_Offset },   
                                { "/steed", Command_Steed },   
                                { "/sob", Command_Window },
                                { "/boss", Command_atk },
                                { "/createctf", CreateCtf },
                                { "/startctf", StartCtf },
                                { "/chat", Chat },
                                { "/up1", Update },
                                { "/bp", Command_BattlePower },
                                { "/drop", Command_DropFlag },
                                { "/rates", Command_Rates },
                                { "/loweritem", Command_LowerItem },
                                { "/reborn", Command_LowerALLITEMS },
                                
                                { "/str", Set_Str},
                                { "/vit", Set_Vit},
                                { "/spi", Set_Spi},
                                { "/agi", Set_Agi}, 
                                { "/stat", Set_Stat},                               
                                { "/job", Set_Job},                             
                                { "/profession", Set_Profession},
                                { "/level", Set_Level},

                                // GM commands
                                

                                { "/systime", Command_SystemTime },
                                { "/locate", Command_Locate },
                                { "/mapobj", Command_MapObjects },
                                { "/mapinfo", Command_MapInfo },
                                { "/item", Command_Item },
                                { "/itemid", Command_ItemID },
                                { "/finditem", Command_ItemSearch },
                                { "/map", Command_ChangeMap },
                                { "/teleport", Command_Teleport },
                                { "/update", Command_UpdatePacket },
                                { "/prof", Command_Prof },
                                { "/skill", Command_Skill },
                                { "/activate", Command_Activate },
                                { "/testnpc", Command_TestNpc },
                                { "/addnpc", Command_AddNpc },
                                { "/deletenpc", Command_RemoveNpc },
                                { "/testmob", Command_TestMob },
                                { "/addspawn", Command_AddSpawn },
                                { "/set", Command_Set },
                                { "/goto", Command_Goto },
                                { "/call", Command_Call },
                                { "/heal", Command_Heal },
                                { "/mob", Command_Mob },
                                { "/table", Command_Table },
                                { "/addtitle", Command_AddTitle },
                                { "/expball", Command_ExpBall },
                                { "/freeze", Command_Freeze },
                                { "/tdm", Command_TDM },
                                { "/infect", Command_Infect },
                                { "/irc", Command_Irc },
                                { "/broadcast", Command_Broadcast },
                                { "/nobility", Command_Nobility },
                                { "/statustest", Command_StatusTest },
                            };

            _validPacketTypes = new List<string> { "spawn" };
        }

        public static void HandleCommand(Player user, string[] data)
        {
            try
            {
                if (_handlers.ContainsKey(data[0].ToLower()))
                {
                    _handlers[data[0].ToLower()](user, data);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }
        }

        internal enum NativeGmAction { Unavailable, Denied, Usage, Permission, Map, Money, CP, Item }

        // Exact native Talk allowlist. No generic legacy command dispatch or numeric enum aliases.
        internal static NativeGmAction ClassifyNativeGmCommand(PlayerPermission permission, string[] data, bool talk)
        {
            if (!talk || data == null || data.Length == 0 || String.IsNullOrEmpty(data[0]))
                return NativeGmAction.Unavailable;
            string command = data[0].ToLowerInvariant();
            if (command == "/permission")
                return data.Length == 1 ? NativeGmAction.Permission : NativeGmAction.Usage;
            if (command != "/map" && command != "/set" && command != "/itemid")
                return NativeGmAction.Unavailable;
            if (permission != PlayerPermission.GM) return NativeGmAction.Denied;
            uint value; ushort x, y; uint map;
            if (command == "/map")
                return TryNativeMapCommand(data,out x,out y,out map) ? NativeGmAction.Map : NativeGmAction.Usage;
            if (command == "/itemid")
                return data.Length == 2 && uint.TryParse(data[1],NumberStyles.None,CultureInfo.InvariantCulture,out value) && value > 0
                    ? NativeGmAction.Item : NativeGmAction.Usage;
            if (data.Length != 3 || !uint.TryParse(data[2],NumberStyles.None,CultureInfo.InvariantCulture,out value))
                return NativeGmAction.Usage;
            if (String.Equals(data[1],"Money",StringComparison.OrdinalIgnoreCase) && Database.ValidNativeCurrency(value,0))
                return NativeGmAction.Money;
            if (String.Equals(data[1],"CP",StringComparison.OrdinalIgnoreCase) && Database.ValidNativeCurrency(0,value))
                return NativeGmAction.CP;
            return NativeGmAction.Usage;
        }

        internal static void HandleNativeGmCommand(Player user, string[] data, bool talk)
        {
            if (user == null || !user.UsesNative5987Game || !user.FinishedLogin || !user.CanAcceptSessionInput()) return;
            var action=ClassifyNativeGmCommand(user.Permission,data,talk);
            if (action==NativeGmAction.Permission)
            {
                user.SendSystemMsg("Permission: {0} ({1})",user.Permission,(uint)user.Permission);
                return;
            }
            if (action==NativeGmAction.Unavailable) {user.SendSystemMsg("Command not available.");return;}
            if (action==NativeGmAction.Denied) {user.SendSystemMsg("You do not have permission to use this command.");return;}
            if (action==NativeGmAction.Usage) {user.SendSystemMsg("Usage: /permission, /map X Y MapID, /set Money amount, /set CP amount, /itemid ItemID");return;}
            if (action==NativeGmAction.Map) {Command_ChangeMap(user,data);return;}
            bool committed=false;
            try
            {
                bool entered=Kernel.TryRunExclusiveItemMutation(() =>
                {
                    if (user.Permission!=PlayerPermission.GM || !user.FinishedLogin || !user.CanAcceptSessionInput() ||
                        !user.Alive || user.Trade!=null || (user.Shop!=null && user.Shop.Vending)) return;
                    if (action==NativeGmAction.Item)
                    {
                        committed=Command_ItemID(user,data);
                    }
                    else
                    {
                        // Existing native Money/CP property owners commit before publication.
                        committed=Command_Set(user,data);
                        if (committed) user.SendSystemMsg("Balance set successfully.");
                    }
                });
                if (!entered || !committed) user.SendSystemMsg("GM mutation rejected or not confirmed.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("NATIVE_GM_MUTATION_FAIL {0}",ex.GetType().Name);
                user.SendSystemMsg("GM mutation not confirmed.");
            }
        }

        #region [1] Player Commands      
           
        private static bool Set_Str(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = Math.Min((ushort)275, ushort.Parse(data[1]));
            user.SetCharacterAttributes(toSet, user.Agility, user.Vitality, user.Spirit, user.StatPoint);
            return true;
        }
        private static bool Set_Agi(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = Math.Min((ushort)275, ushort.Parse(data[1]));
            user.SetCharacterAttributes(user.Strength, toSet, user.Vitality, user.Spirit, user.StatPoint);
            return true;
        }
        private static bool Set_Vit(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = Math.Min((ushort)275, ushort.Parse(data[1]));
            user.SetCharacterAttributes(user.Strength, user.Agility, toSet, user.Spirit, user.StatPoint);
            return true;
        }
        private static bool Set_Spi(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = Math.Min((ushort)275, ushort.Parse(data[1]));
            user.SetCharacterAttributes(user.Strength, user.Agility, user.Vitality, toSet, user.StatPoint);
            return true;
        }
        private static bool Set_Stat(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            var toSet = Math.Min((ushort)275, ushort.Parse(data[1]));
            user.SetCharacterAttributes(user.Strength, user.Agility, user.Vitality, user.Spirit, toSet);
            return true;
        }
        private static bool Set_Level(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            user.Level = (byte)(byte.Parse(data[1]) -1);
            user.LevelUp();
            return true;
        }
        private static bool Set_Profession(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;

            ProfessionSort toProf;
            if (Enum.TryParse(data[1], out toProf))
            { user.Profession = (byte)((int)toProf * 10 + user.ProfessionLevel); user.Save(); }
            else
                user.SendMessage("SYSTEM", user.Name, "Error: No such profession as " + data[1], 0xfffff, ChatType.Talk);
            return true;
        }
        private static bool Set_Job(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            if (data.Length < 2) return false;
            user.Profession = byte.Parse(data[1]); 
            user.Save();            
            return true;
        }

        private static bool Command_Report(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;

            var reportString = string.Join(" ", data, 1, data.Length - 1);
            user.CreateBugReport(reportString);
            //Database.AddReport(user, reportString);

            return true;
        }
        private static bool Command_Window(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            SpawnSob pack = new SpawnSob();
           /* switch (data[1])
            {
                case "left":
                    GuildWar.ToggleLeftGate();
                    break;
                case "right":
                    GuildWar.ToggleRightGate();
                    break;
            }*/
            pack.Name = "HellmouthCo";
            pack.Health = 20000000;
            pack.MaxHealth = 20000000;
            pack.Mesh = ushort.Parse(data[1]);
            pack.Flag = ushort.Parse(data[2]);
            pack.Type = ushort.Parse(data[3]);
            pack.UID = 6700;
            pack.X = user.X;
            pack.Y = user.Y;
            user.Send(pack);
            return true;
        }
        private static bool CreateCtf(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Moderator) return false;
            if (Kernel.CaptureTheFlag != null)
                Kernel.CaptureTheFlag.Destroy();
           Kernel.CaptureTheFlag = new Capture_The_Flag.Handler();
            Kernel.CaptureTheFlag.TriggerWaitingPeriod();
            return true;
        }
        private static bool Chat(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Moderator) return false;
            user.Send(new Packet.TalkPacket("SYSTEM", user.Name, "Test", "", 0xffffff, (ChatType)uint.Parse(data[1])));
            return true;
        }
        private static bool Update(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Moderator) return false;
            UpdateType d;
            Enum.TryParse(data[1], out d);
            var p = Packet.UpdatePacket.Create(user.UID,d , long.Parse(data[2]));
            user.Send(p);
            return true;
        }
        private static bool StartCtf(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            if (Kernel.CaptureTheFlag == null)
                Kernel.CaptureTheFlag = new Capture_The_Flag.Handler();
            Kernel.CaptureTheFlag.DelayedActions.RemoveAction(DelayedActionType.CTFStart);
            Kernel.CaptureTheFlag.Start();
            return true;
        }
        private static bool Command_Steed(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            Structures.ItemInfo newItem = new Structures.ItemInfo(300000);
            ushort newR = ushort.Parse(data[1]);
            ushort newG = ushort.Parse(data[2]);
            ushort newB = ushort.Parse(data[3]);
            newItem.SocketProgress = (uint)(newB | (newG << 8) | (newR << 16));
            user.AddItem(newItem);

            return true;
        }
        private static bool Command_Offset(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            Kernel.offset = int.Parse(data[1]);
            return true;
        }
        private static bool Command_Xp(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            user.XP = 100;
            user.AddFlag1(Effect1.StartXp);
            return true;
        }
        private unsafe static bool Command_Score(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            if (!Kernel.CQMAP.ContainsKey(user.MapID))
                return false;
            var test = Kernel.CQMAP[user.MapID];
            for (int i = 0; i < 10; i++)
            {
                Console.WriteLine("Map ID: " + test.MapID + " Contains Flag: " + (MapTypeFlags)(1 << i) + " is: " + test.ContainsFlag((MapTypeFlags)(1 << i))); 
            }
            return true;
        }
        private static bool Command_Arena(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;
            ArenaAction send = new ArenaAction();
            send.DialogID = uint.Parse(data[2]);
            send.OptionID = uint.Parse(data[3]);
            send.Stat = user;
            user.Send(send);
            return true;
        }

        private static bool Command_Option(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;

            var testP = StringPacket.Create((StringAction)64, user.UID);
            testP.Strings.AddString("HellmouthCO");

            user.Send(testP);
            return true;
        }
        private static bool Command_ITM(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            user.Send(new ItemPacket { Id = uint.Parse(data[1]), Action = ItemAction.Equip, Data1Low = ushort.Parse(data[2]) });
            return true;
        }

        private static bool Command_Disconnect(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;

            user.Disconnect(true);
            return true;
        }
        private static bool Command_ShowGear(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            //user.ShowEquip();     
            user.SetDisguiseGarment(uint.Parse(data[1]));
            return true;
        }
        private static bool Command_Effect(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Helper) return false;
            user.StatusEffect1 = (1UL << int.Parse(data[1]));            
            return true;
        }
        private static bool Command_Revive(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;

            if (user.Permission == PlayerPermission.Player)
            {
                user.Handler.Handle(new Packet.DataPacket
                {                   
                    Id =user.UID,
                    Action = DataAction.Revive,
                });
            }
            else
            {
                user.Health = user.MaxHealth;
                user.RemoveFlag1(Effect1.Ghost);
                user.RemoveFlag1(Effect1.Dead);
                user.Transformation = 0;
            }
            return true;
        }
        private static bool Command_ClearInventory(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            //you need to do something like this or you get enumeration error.
            List<Structures.ItemInfo> itemsToRemove = new List<Structures.ItemInfo>();
            foreach (Structures.ItemInfo i in user.Inventory.Values)
            {
                itemsToRemove.Add(i);
            }
            foreach (Structures.ItemInfo i in itemsToRemove)
                user.RemoveItem(i,i.Amount);            
            user.SendMessage("SYSTEM", user.Name, "Clearing inventory contents!", (uint)Kernel.RandomNext(int.MaxValue), ChatType.Service);
            return true;
        }

        private static bool Command_BattlePower(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;

            user.SendSystemMsg("Battle Power: {0}", user.BattlePower);
            return true;
        }
        private static bool Command_LowerItem(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;

            int pos = int.Parse(data[1]);
            var itm = user.Equipment.GetItemBySlot((ItemLocation)pos);
            if (itm != null)
                Handler.LowerItem(itm, user);
            return true;
        }
        private static bool Command_LowerALLITEMS(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.PM) return false;            
            Handler.LowerAllItems(user);
            return true;
        }
        private static bool Command_Rates(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;
            string dropString = "Rates Since Restart Based on " + Kernel.MobsKilled + " kills. ";
            dropString += " DragonBalls: " + ((Kernel.DbsDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            dropString += " Meteors: " + ((Kernel.MetsDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            dropString += " +(n) Stone: " + ((Kernel.PlusStonesDropped / (Kernel.MobsKilled * 1.0)) * 100).ToString("n4");
            dropString += " +(n) Item: " + ((Kernel.PlusItemsDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            dropString += " Elite Items: " + ((Kernel.ElitesDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            dropString += " Super Items: " + ((Kernel.SupersDropped / (Kernel.MobsKilled * 1.0))* 100).ToString("n4");
            user.SendSystemMsg(dropString);
            return true;
        }

        private static bool Command_DropFlag(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Player) return false;

            if (user.ContainsFlag2(Effect2.CaryingFlag))
            {
                user.RemoveFlag2(Effect2.CaryingFlag);
                if (user.Map.ID == 2060 && Kernel.CaptureTheFlag != null)
                {
                    switch (user.CaptureFlagOwner)
                    {
                        case Capture_The_Flag.TeamType.Red:
                            {
                                SOB drop = Kernel.CaptureTheFlag.Red.GroundFlag;
                                drop.X = user.X;
                                drop.Y = user.Y;
                                drop.Health = drop.MaxHealth;
                                Kernel.CaptureTheFlag.Map.Insert(drop);
                                //TODO DELAYED ACTION
                                break;
                            }
                        case Capture_The_Flag.TeamType.Blue:
                            {
                                SOB drop = Kernel.CaptureTheFlag.Blue.GroundFlag;
                                drop.X = user.X;
                                drop.Y = user.Y;
                                drop.Health = drop.MaxHealth;
                                Kernel.CaptureTheFlag.Map.Insert(drop);
                                break;
                            }
                        case Capture_The_Flag.TeamType.White:
                            {
                                SOB drop = Kernel.CaptureTheFlag.White.GroundFlag;
                                drop.X = user.X;
                                drop.Y = user.Y;
                                drop.Health = drop.MaxHealth;
                                Kernel.CaptureTheFlag.Map.Insert(drop);
                                break;
                            }
                        case Capture_The_Flag.TeamType.Black:
                            {
                                SOB drop = Kernel.CaptureTheFlag.Black.GroundFlag;
                                drop.X = user.X;
                                drop.Y = user.Y;
                                drop.Health = drop.MaxHealth;
                                Kernel.CaptureTheFlag.Map.Insert(drop);
                                break;
                            }
                    }
                }
                else
                    user.SendSystemMsg("You are not in ctf!");
            }
            else
                user.SendSystemMsg("You do not have the flag currently!");
            return true;
        }
        #endregion

        #region [5] GM Commands
        private static bool Command_Tablestat(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            user.SendToScreen(new Packet.DataPacket
            {
                Id = Kernel.Table.UID,
                Data1 = uint.Parse(data[1]),
                Action = (DataAction)uint.Parse(data[2]),
            },true);
            return true;
        }
        private static bool Command_RunRound(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            byte[] pack;          

            Packet.DataPacket tosend = new Packet.DataPacket
        {
            Id = Kernel.Table.UID,
            Data1 = 3,//sets table type... 1 = pocket... so should be receiving pocket cards I assume
            Action = (DataAction)0xe9,
        };
            user.SendToScreen(tosend, true);
            tosend.Action = (DataAction)0xea;
            tosend.Data1 = 25000;//this is actually a ulong... although it's not a big issue atm.
            user.SendToScreen(tosend, true);
            pack = new byte[68];
            Packets.WriteUInt16((ushort)(pack.Length - 8), 0, pack);
            Packets.WriteUInt16(2091, 2, pack);
            Packets.WriteUInt16(2, 10, pack);
            Packets.WriteUInt16(1, 4, pack);
            Packets.WriteUInt32(3, 12, pack);
            Packets.WriteUInt16(3, 20, pack);
            Packets.WriteUInt16(1, 22, pack);
            Packets.WriteUInt16(2, 30, pack);//lists players in the game.
            Packets.WriteUInt32(Kernel.Table.Users[0].UID, 32, pack);
            Packets.WriteUInt32(Kernel.Table.Users[1].UID, 36, pack);
            Packets.WriteUInt32(Kernel.Table.Users[0].UID, 40, pack);//big blind?
            Packets.WriteUInt16(0x0d, 44, pack);
            Packets.WriteUInt16(4, 46, pack);
            Packets.WriteUInt32(Kernel.Table.Users[1].UID, 48, pack);//small blind?
            Packets.WriteUInt16(0x0d, 52, pack);
            Packets.WriteUInt16(4, 54, pack);
            Packets.WriteUInt32(user.UID, 56, pack);//this is the dealer uid I feel


            user.SendToScreen(pack, true);
            pack = new byte[28];
            Packets.WriteUInt16((ushort)(pack.Length - 8), 0, pack);
            Packets.WriteUInt16(2092, 2, pack);
            Packets.WriteUInt16(0x1e, 4, pack);
            Packets.WriteUInt16(0x36, 6, pack);
            Packets.WriteUInt16(10000, 8, pack);
            Packets.WriteUInt32(Kernel.Table.UID, 12, pack);
            Packets.WriteUInt32(user.UID, 16, pack);
            user.Send(pack);
            return true;
        }
        private static bool Command_SystemTime(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            user.SendSystemMsg("Current system timestamp: {0}", Core.SystemTime.Now);
            return true;
        }

        private static bool Command_Locate(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            Core.Space.Point location = user.Map.Search(user.UID).Location;
            user.SendSystemMsg("X: {0}, Y: {1}",
                               location.X,
                               location.Y);
            return true;
        }
        private static bool Command_Heal(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            user.Health = (ushort)user.MaxLife;
            user.Mana = (ushort)user.MaxMana;
            return true;
        }
        private static bool Command_Mob(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

           Monster m = new Monster(new Structures.MonsterInfo(uint.Parse(data[1]), 5000000, 140, data[2]));
            m.Boss = true;
            m.UID = 501269;
            m.Location = user.Location;
            user.Map.Insert(m);
            return true;
        }
        private static bool Command_Test(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            // var tosend = Packet.UpdatePacket.Create(user.UID);
            //     tosend.AddUpdate(UpdateType.StatusEffect,ulong.Parse(data[1]), ulong.Parse(data[2]));
            // user.Send(tosend);
            var tosend = new Packet.InteractPacket { SenderId = 501269, TargetId = user.UID, PositionX = user.X, PositionY = user.Y, Action = (InteractAction)52, MagicType = ushort.Parse(data[1]) };            
            user.Send(tosend);

            return true;
        }
        private static bool Command_atk(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            var tosend = new Packet.UseSpell{AttackerID = 501269, SpellID = ushort.Parse(data[1]), TargetX = user.X, TargetY = user.Y};
            tosend.AddTarget(user.UID, 1000);
            user.Send(tosend);
            return true;
        }
        private static bool Command_Table(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            Kernel.Table = new Table
            {
                Location = new Core.Space.Point(user.X, user.Y),
                Map = user.Map,
                Mesh = (uint)0x6e232f,
                UID = 101941,
                ID = 10,
                BetType = PokerBetType.NoLimit,
                CurrentPot = 0,
                MinimumBet = 10000,
                Users = new List<Player>(),
            };
            user.SendToScreen(SpawnTable.Create(Kernel.Table), true);
           
            return true;
        }
        private static bool Command_Call(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            Player role = null;
            foreach (Player r in Kernel.Clients.Values)
            {
                if (r.Name.ToLower() == data[1].ToLower())
                {
                    role = r;
                    break;
                }
            }
            if (role != null)
            {
                role.ChangeMap(user.X, user.Y, user.Map.ID);
            }
            return true;
        }
        private static bool Command_Goto(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            Player role = null;
            foreach (Player r in Kernel.Clients.Values)
            {
                if (r.Name.ToLower() == data[1].ToLower())
                {
                    role = r;
                    break;
                }
            }
            if (role != null)
            {
                user.ChangeMap(role.X, role.Y, role.Map.ID);
            }
            return true;
        }
        private static bool Command_Prof(Player user, string[] data)
        {
            if (user.UsesNative5987Game) return false; // Direct progress overrides require qualified test/admin settlement.
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 3)
            {
                user.SendSystemMsg("Format: {0} <skillID> <Level>", data[0]);
                return false;
            }
            var pss = new Structures.ProficiencySpellStructure()
            {
                ID = ushort.Parse(data[1]),
                Level = ushort.Parse(data[2]),
                Exp = 0
            }; 
            if (user.Profs.ContainsKey(pss.ID))
            {
                user.Profs[pss.ID] = pss;
                user.Send(SendProf.Create(pss));
                Database.ModifyProf(user.UID, pss);
            }
            else
            {
                user.Profs.Add(pss.ID, pss);
                user.Send(SendProf.Create(pss));
                Database.AddProf(user.UID, pss);
            }
            return true;
        }
        private static bool Command_Skill(Player user, string[] data)
        {
            if (user.UsesNative5987Game) return false; // Direct progress overrides require qualified test/admin settlement.
            if (user.Permission < PlayerPermission.GM) return false;
            try
            {
                if (data.Length < 3)
                {
                    user.SendSystemMsg("Format: {0} <skillID> <Level>", data[0]);
                    return false;
                }
                var pss = new Structures.ProficiencySpellStructure()
                {
                    ID = ushort.Parse(data[1]),
                    Level = ushort.Parse(data[2]),
                    Exp = 1
                };
                if (user.Skills.ContainsKey(pss.ID))
                {
                    user.Skills[pss.ID] = pss;
                    user.Send(SendSpell.Create(pss));
                    Database.ModifySkill(user.UID, pss);
                }
                else
                {
                    user.Skills.Add(pss.ID, pss);
                    user.Send(SendSpell.Create(pss));
                    Database.AddSkill(user.UID, pss);
                }
            }
            catch { }
            return true;
        }
        private static bool Command_Activate(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            user.Send(new Packet.InteractPacket{
                TargetId = user.UID,
                SenderId = user.UID,
                PositionX = user.X,
                PositionY = user.Y,
                ActivationType = uint.Parse(data[1]),
                ActivationValue = uint.Parse(data[1]),
                Action = InteractAction.Attack,
                Damage = 1000//damage
            });
            return true;
        }
        private static bool Command_Item(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            if (data.Length < 2) // user typed /item
            {
                user.SendSystemMsg("{0}: creates a new item", data[0]);
                user.SendSystemMsg("Format: {0} <type> [plus] [bless] [enchant] [gem1] [gem2]", data[0]);
                return false;
            }
            string quality = "normal";
            if (data.Length >= 2) // user typed /item <type>
            {
                if (data.Length >= 3)
                    quality = data[2];
                uint itemtype = Calculations.Items.ItemIDFromName(data[1], quality);
                byte plus = 0, bless = 0, enchant = 0, gem1 = 0, gem2 = 0;
                if (itemtype < 10)//No item ID found, regardless of quality entered
                {
                    user.SendSystemMsg("No item found with name: {0}", data[1]);
                    return false ;
                }
                if (data.Length >= 4) // user typed /item <type> [plus]
                {
                    if (!byte.TryParse(data[3], out plus) || plus > 12)
                    {
                        user.SendSystemMsg("Invalid item plus: {0}", data[2]);
                        return false;
                    }

                    if (data.Length >= 5) // user typed /item <type> [plus] [bless]
                    {
                        if (!byte.TryParse(data[4], out bless) || bless > 7 || (bless != 0 && bless % 2 != 1))
                        {
                            user.SendSystemMsg("Invalid item bless: {0}", data[4]);
                            return false;
                        }

                        if (data.Length >= 6) // user typed /item <type> [plus] [bless] [enchant]
                        {
                            if (!byte.TryParse(data[5], out enchant))
                            {
                                user.SendSystemMsg("Invalid item enchant: {0}", data[5]);
                                return false;
                            }

                            if (data.Length >= 7) // user typed /item <type> [plus] [bless] [enchant] [gem1]
                            {
                                if (!byte.TryParse(data[6], out gem1))
                                {
                                    user.SendSystemMsg("Invalid item gem1: {0}", data[6]);
                                    return false;
                                }

                                if (data.Length >= 8) // user typed /item <type> [plus] [bless] [enchant] [gem1] [gem2]
                                {
                                    if (!byte.TryParse(data[7], out gem2))
                                    {
                                        user.SendSystemMsg("Invalid item gem2: {0}", data[7]);
                                        return false;
                                    }
                                }
                            }
                        }
                    }
                }

                if (user.Inventory.Count >= 40)
                {
                    user.SendSystemMsg("Your inventory is full.");
                    return false;
                }

                if (user.Permission < PlayerPermission.PM)
                {
                    plus = Math.Max((byte)0, Math.Min((byte)5, plus));
                    if (plus > 0 && plus % 2 != 1) plus--; // makes sure we are 1, 3, or 5
                    bless = 0;
                    enchant = 0;
                    gem1 = 0;
                    gem2 = 0;
                }
                // create item now
                if (!Kernel.Itemtypes.ContainsKey(itemtype))
                    return false;
                var item = new Structures.ItemInfo(itemtype)
                {
                    Plus = plus,
                    Bless = bless,
                    Enchant = enchant,
                    Gem1 = gem1,
                    Gem2 = gem2
                };

                if (user.UsesNative5987Game)
                {
                    if (!user.InsertNativeInventoryItem(item)) return false;
                }
                else
                {
                    Database.AddItem(user, item);
                    user.Inventory.Add(item.UniqueID, item);
                    user.Send(ItemInfoPacket.Create(item, 1));
                }

                if (item.ItemtypeData.HasValue)
                {
                    user.SendSystemMsg("Created new item: {0}", item.ItemtypeData.Value.Name);
                }
            }


            return true;
        }
        private static bool Command_ItemID(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            if (data.Length < 2) // user typed /item
            {
                user.SendSystemMsg("{0}: creates a new item", data[0]);
                user.SendSystemMsg("Format: {0} <type> [plus] [bless] [enchant] [gem1] [gem2]", data[0]);
                return false;
            }

            if (data.Length >= 2) // user typed /item <type>
            {
                uint itemtype;
                byte plus = 0, bless = 0, enchant = 0, gem1 = 0, gem2 = 0;

                if (!uint.TryParse(data[1], out itemtype))
                {
                    user.SendSystemMsg("Invalid item type: {0}", data[1]);
                    return false;
                }

                if (data.Length >= 3) // user typed /item <type> [plus]
                {
                    if (!byte.TryParse(data[2], out plus) || plus > 12)
                    {
                        user.SendSystemMsg("Invalid item plus: {0}", data[2]);
                        return false;
                    }

                    if (data.Length >= 4) // user typed /item <type> [plus] [bless]
                    {
                        if (!byte.TryParse(data[3], out bless) || bless > 7 || (bless != 0 && bless % 2 != 1))
                        {
                            user.SendSystemMsg("Invalid item bless: {0}", data[3]);
                            return false;
                        }

                        if (data.Length >= 5) // user typed /item <type> [plus] [bless] [enchant]
                        {
                            if (!byte.TryParse(data[4], out enchant))
                            {
                                user.SendSystemMsg("Invalid item enchant: {0}", data[4]);
                                return false;
                            }

                            if (data.Length >= 6) // user typed /item <type> [plus] [bless] [enchant] [gem1]
                            {
                                if (!byte.TryParse(data[5], out gem1))
                                {
                                    user.SendSystemMsg("Invalid item gem1: {0}", data[5]);
                                    return false;
                                }

                                if (data.Length >= 7) // user typed /item <type> [plus] [bless] [enchant] [gem1] [gem2]
                                {
                                    if (!byte.TryParse(data[6], out gem2))
                                    {
                                        user.SendSystemMsg("Invalid item gem2: {0}", data[6]);
                                        return false;
                                    }
                                }
                            }
                        }
                    }
                }

                if (user.Inventory.Count >= 40)
                {
                    user.SendSystemMsg("Your inventory is full.");
                    return false;
                }

                if (user.Permission < PlayerPermission.PM)
                {
                    plus = Math.Max((byte) 0, Math.Min((byte) 5, plus));
                    if (plus > 0 && plus % 2 != 1) plus--; // makes sure we are 1, 3, or 5
                    bless = 0;
                    enchant = 0;
                    gem1 = 0;
                    gem2 = 0;
                }
                // create item now
                if (!Kernel.Itemtypes.ContainsKey(itemtype))
                    return false;
                var item = new Structures.ItemInfo(itemtype)
                               {
                                   Plus = plus,
                                   Bless = bless,
                                   Enchant = enchant,
                                   Gem1 = gem1,
                                   Gem2 = gem2
                               };

                if (user.UsesNative5987Game)
                {
                    if (!user.InsertNativeInventoryItem(item)) return false;
                }
                else
                {
                    Database.AddItem(user, item);
                    user.Inventory.Add(item.UniqueID, item);
                    user.Send(ItemInfoPacket.Create(item, 1));
                }

                if (item.ItemtypeData.HasValue)
                {
                    user.SendSystemMsg("Created new item: {0}", item.ItemtypeData.Value.Name);
                }
            }


            return true;
        }

        private static bool Command_ItemSearch(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Helper) return false;
            if (data.Length < 2)
            {
                user.SendSystemMsg("{0}: searches the database for the specified item name");
                user.SendSystemMsg("Format: {0} <name> [first]");
                return false;
            }

            var name = data[1].Replace('*', '%');
            var first = 0;
            const int LIMIT = 5;

            if (data.Length >= 3)
            {
                if (!int.TryParse(data[2], out first))
                {
                    user.SendSystemMsg("Invalid first number: {0}", data[2]);
                    return false;
                }
            }

            var count = ServerDatabase.Context.Itemtypes.GetByNameWildcardCount(name);
            var results = ServerDatabase.Context.Itemtypes.GetByNameWildcard(name, first, LIMIT);
            if (results == null) return false;

            user.SendSystemMsg("Your query returned results {0}-{1} of {2}:", first + 1, results.Count + first, count);
            for (var i = 0; i < results.Count; i++)
            {
                user.SendSystemMsg("{0}. {1} {2}", i + first + 1, results[i].Id, results[i].Name);
            }

            return true;
        }

        private static bool Command_MapObjects(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            user.SendSystemMsg("Objects: {0:n0}, Height: {1}",
                               user.Map.Objects.Count,
                               Kernel.DmapHandler.Maps[(int) user.MapID].GetHeight(user.X, user.Y));
            return true;
        }

        private static bool Command_MapInfo(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            if (data.Length < 4)
            {
                user.SendSystemMsg("{0}: sends a MapInfoPacket with the specified data", data[0]);
                user.SendSystemMsg("Format: {0} map_id doc_id flags", data[0]);
                return false;
            }

            uint mapId, docId;
            ulong flags;

            if (!uint.TryParse(data[1], out mapId))
            {
                user.SendSystemMsg("Invalid map_id: {0}", data[1]);
                return false;
            }

            if (!uint.TryParse(data[2], out docId))
            {
                user.SendSystemMsg("Invalid doc_id: {0}", data[2]);
                return false;
            }

            if (data[3].StartsWith("0x")) // hex string
            {
                if (!ulong.TryParse(data[3].Substring(2), NumberStyles.HexNumber, null, out flags))
                {
                    user.SendSystemMsg("Invalid flags [hex]: {0}", data[3]);
                    return false;
                }
            }
            else
            {
                if (!ulong.TryParse(data[3], out flags))
                {
                    user.SendSystemMsg("Invalid flags: {0}", data[3]);
                    return false;
                }
            }

            // all params checked successfully
            user.Send(MapInfoPacket.Create(mapId, docId, flags));
            return true;
        }
        private static bool Command_Teleport(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.Helper) return false;
            uint map = uint.Parse(data[3]);
            ushort x = ushort.Parse(data[1]);
            ushort y = ushort.Parse(data[2]);
            // if (user.Permission < PlayerPermission.GM) return false;
            user.Send(new DataPacket
            {
                Id = user.UID,
                Data1 = map,
                Data2 = 0,
                Timestamp =  (uint)Environment.TickCount, //(uint)Environment.TickCount, //(uint)Environment.TickCount, //Albetros.Core.SystemTime.Now,
                Action = DataAction.Teleport,
                Data3Low = x,
                Data3High = y,
                Data4 = 0,
                Data5 = 0,
            });
            user.Send(new DataPacket
            {
                Id = user.UID,
                Data1 = map,
                Data2 = 0,
                Timestamp = (uint)Environment.TickCount, //(uint)Environment.TickCount, //Albetros.Core.SystemTime.Now,
                Action = DataAction.ChangeMap,
                Data3Low = x,
                Data3High = y,
                Data4 = 0,
                Data5 = 0,
            });
            return true;
        }
        internal static bool TryNativeMapCommand(string[] data, out ushort x, out ushort y, out uint map)
        {
            x = 0; y = 0; map = 0;
            return data != null && data.Length == 4 &&
                ushort.TryParse(data[1], NumberStyles.None, CultureInfo.InvariantCulture, out x) &&
                ushort.TryParse(data[2], NumberStyles.None, CultureInfo.InvariantCulture, out y) &&
                uint.TryParse(data[3], NumberStyles.None, CultureInfo.InvariantCulture, out map) &&
                map > 0 && map <= Int32.MaxValue;
        }

        private static bool Command_ChangeMap(Player user, string[] data)
        {
            if (user.UsesNative5987Game)
            {
                if (user.Permission < PlayerPermission.Helper)
                {
                    user.SendSystemMsg("You do not have permission to use /map.");
                    Console.WriteLine("NATIVE_MAP_COMMAND result=permission_denied uid={0}", user.UID);
                    return false;
                }
                ushort x, y; uint map;
                if (!TryNativeMapCommand(data, out x, out y, out map))
                {
                    user.SendSystemMsg("Usage: /map X Y MapID");
                    return false;
                }
                if (!user.TryNativeCommandTeleport(map, x, y))
                {
                    user.SendSystemMsg("Teleport rejected: invalid destination or character state.");
                    Console.WriteLine("NATIVE_MAP_COMMAND result=rejected uid={0} map={1} x={2} y={3}", user.UID, map, x, y);
                    return false;
                }
                user.SendSystemMsg("Teleport successful.");
                Console.WriteLine("NATIVE_MAP_COMMAND result=accepted uid={0} map={1} x={2} y={3}", user.UID, user.MapID, user.X, user.Y);
                return true;
            }
            if (user.Permission < PlayerPermission.Helper) return false;
            user.ChangeMap(ushort.Parse(data[1]), ushort.Parse(data[2]), uint.Parse(data[3]));
            return true;
        }
        private static bool Command_TestNpc(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            user.Send(Packet.SpawnNpc.Create(new Npc
            {
                Name = "TestNpc",
                ID = 1,
                UID = 1,
                Mesh = ushort.Parse(data[1]),
                Flag = 2,
                Location = user.Location,
                Map = user.Map,

            }));

            return true;
        }
        private static bool Command_AddNpc(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            Npc npc = new Npc();
            npc.UID = uint.Parse(data[1]);
            npc.ID = npc.UID;
            npc.Name = data[4];
            npc.Mesh = ushort.Parse(data[2]);
            npc.Map = user.Map;
            npc.Location = user.Location;
            npc.Flag = byte.Parse(data[3]);
            user.Map.Insert(npc);
            Database.AddNpc(npc);
            return true;
        }
        private static bool Command_RemoveNpc(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            uint target = uint.Parse(data[1]);
            var t = user.Map.Search(target);
            if (t == null || !(t is Monster))
            {
                user.SendMessage("SYSTEM", user.Name, "No such npc with ID: " + target, 0xffffff, ChatType.Talk);
                return false;
            }
            user.Map.Remove(t,true);
            Database.DeleteNpc(target);
            
            return true;
        }
        private static bool Command_TestMob(Player user, string[] data)
        {
            try
            {
                if (user.Permission < PlayerPermission.GM) return false;
                Structures.MonsterInfo mi = new Structures.MonsterInfo();
                mi.Name = "test";
                mi.Mesh = Kernel.BaseMonsters[uint.Parse(data[1])].Mesh;
                mi.Level = 1;
                mi.ExtraExp = 0;
                mi.Boss = false;
                mi.MaxHp = 100;
                Monster m = new Monster(mi);
                m.X = user.X;
                m.Y = user.Y;
                m.UID = 300001;
                m.Direction = 2;
                user.Send(Packet.SpawnPlayerPacket.Create(m));
                return true;
            }
            catch { return false; }
        }   
        private static bool Command_AddSpawn(Player user, string[] data)
        {
            try
            {
                if (user.Permission < PlayerPermission.GM) return false;
                uint baseType = uint.Parse(data[1]);
                uint mapID = user.Map.ID;
                ushort spawnX = user.X;
                ushort SpawnY = user.Y;
                ushort Spread = ushort.Parse(data[3]);
                ushort Amount = ushort.Parse(data[2]);

                if (!Kernel.BaseMonsters.ContainsKey(baseType))
                    return false;
                Structures.MonsterInfo basemob = Kernel.BaseMonsters[baseType];
                Spawn toAdd = new Spawn(basemob, Amount, Spread, spawnX, SpawnY, mapID);
                Kernel.Spawns.Add(toAdd);
                Database.AddSpawn(baseType, mapID, spawnX, SpawnY, Spread, Amount);

                return true;
            }
            catch { return false; }
        }
        private static bool Command_UpdatePacket(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            if (data.Length < 3)
            {
                user.SendSystemMsg("{0}: sends an UpdatePacket with the specified data", data[0]);
                user.SendSystemMsg("Format: {0} <type> <data1> [data2]", data[0]);
                return false;
            }

            UpdateType type;
            ulong data1 = 0, data2 = 0;

            if (!Enum.TryParse(data[1], true, out type))
            {
                user.SendSystemMsg("Invalid update type: {0}", data[1]);
                return false;
            }

            if (!ulong.TryParse(data[2], out data1))
            {
                user.SendSystemMsg("Invalid update data1: {0}", data[2]);
                return false;
            }

            if (data.Length >= 4)
            {
                if (!ulong.TryParse(data[3], out data2))
                {
                    user.SendSystemMsg("Invalid update data2: {0}", data[3]);
                    return false;
                }
            }

            var packet = UpdatePacket.Create(user.UID);
            packet.AddUpdate(type, data1, data2);
            user.Send(packet);
            return true;
        }
        private static bool Command_Set(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 3)
            {
                user.SendSystemMsg("{0}: sets the attribute to the specified data", data[0]);
                user.SendSystemMsg("Format: {0} <attribute> <data>", data[0]);
                return false;
            }

            UpdateType update;
            if (!Enum.TryParse(data[1], true, out update)) return false;
            
            switch (update)
            {
                case UpdateType.Job:
                    user.Profession = byte.Parse(data[2]);
                    break;
                case UpdateType.Money:
                    user.Money = uint.Parse(data[2]);
                    break;
                case UpdateType.CP:
                    user.CP = uint.Parse(data[2]);
                    break;
                case UpdateType.Agility:
                    user.Agility = ushort.Parse(data[2]);
                    break;
                case UpdateType.Strength:
                    user.Strength = ushort.Parse(data[2]);
                    break;
                case UpdateType.Vitality:
                    user.Vitality = ushort.Parse(data[2]);
                    break;
                case UpdateType.Spirit:
                    user.Spirit = ushort.Parse(data[2]);
                    break;
                case UpdateType.Level:
                    user.Level = byte.Parse(data[2]);
                    break;
            }

            return true;
        }       

        private static bool Command_AddTitle(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 3)
            {
                user.SendSystemMsg("{0}: adds the title for the specified amount of time", data[0]);
                user.SendSystemMsg("Format: {0} <title> <time>", data[0]);
                return false;
            }

            byte title;
            if (!byte.TryParse(data[1], out title))
            {
                user.SendSystemMsg("Invalid title: {0}", title);
                return false;
            }

            uint time;
            if (!uint.TryParse(data[2], out time))
            {
                user.SendSystemMsg("Invalid time: {0}", time);
                return false;
            }

            Database.CreateTitle(user.UID, title, time);
            user.AddTitle((PlayerTitle) title, true);

            return true;
        }

        private static bool Command_ExpBall(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 2) return false;

            int amount;
            if (!int.TryParse(data[1], out amount)) return false;

            user.SendSystemMsg("ExpBall: {0}", user.GainExpBall(amount) ? "SUCCESSFUL" : "FAILED");

            return true;
        }
        private static bool Command_Freeze(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            new Handlers.Events.Freeze_War.Handler().TriggerWaitingPeriod();
            return true;
        }
        private static bool Command_TDM(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            new Handlers.Events.TDM.Handler().TriggerWaitingPeriod();
            return true;
        }
        private static bool Command_Infect(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            new Handlers.Events.Infection.Handler().TriggerWaitingPeriod();
            return true;
        }

        private static bool Command_Irc(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 2)
            {
                user.SendSystemMsg("{0}: controls the irc relay bot", data[0]);
                user.SendSystemMsg("Format: {0} <start|stop> [stop msg]", data[0]);
                return false;
            }

            switch (data[1].ToLower())
            {
                case "start":
                    {
                        if (!Kernel.IrcBot.IsConnected)
                        {
                            Kernel.IrcBot.Start();
                            return true;
                        }
                        break;
                    }
                case "stop":
                    {
                        if (Kernel.IrcBot.IsConnected)
                        {
                            var quit = "IrcBot shutdown via command";
                            if (data.Length > 2)
                            {
                                quit = string.Join(" ", data, 2, data.Length - 2);
                            }

                            Kernel.IrcBot.Stop("{0}: {1}", user.Name, quit);
                            return true;
                        }
                        break;
                    }
            }

            return false;
        }

        private static bool Command_Broadcast(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;
            if (data.Length < 2)
            {
                user.SendSystemMsg("{0}: broadcasts a message server-wide", data[0]);
                user.SendSystemMsg("Format: {0} <message>", data[0]);
                return false;
            }

            var message = user.Name + ": " + string.Join(" ", data, 1, data.Length - 1);
            Kernel.SendToServer(message, null, 0xffffff, ChatType.Center);
            return true;
        }

        private static bool Command_Nobility(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            var packet = new Nobility2Packet();
            packet.Action = NobilityAction.QueryRemainingSilver;
            packet.Data1Low = uint.Parse(data[1]);
            packet.Unknown20 = uint.Parse(data[2]);
            packet.Unknown24 = int.Parse(data[3]);

            user.Send(packet);

            return true;
        }

        private static bool Command_StatusTest(Player user, string[] data)
        {
            if (user.Permission < PlayerPermission.GM) return false;

            var status = user.QueryStatus(StatusType.PkProtect);
            if (status != null)
            {
                Structures.StatusInfo info;
                if (!status.GetInfo(out info)) return false;

                user.SendSystemMsg("Status is enabled [{0},{1},{2},{3}]",
                                   info.Status, info.Power, info.Secs, info.Times);

                return false;
            }

            return user.AttachStatus(StatusType.PkProtect, 10, 10, 3, sender => Kernel.WriteLine("Ticking {0} at {1}", sender.Id, DateTime.Now), sender => Kernel.WriteLine("Expiring {0} at {1}", sender.Id, DateTime.Now));
        }

        #endregion
    }
}
