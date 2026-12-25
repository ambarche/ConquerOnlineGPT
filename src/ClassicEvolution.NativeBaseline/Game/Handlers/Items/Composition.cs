using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game
{
    public partial class Handler
    {
        // Reuse the original composition table; active Classic ceiling is +9.
        // Do not infer new wire layouts or activate unsupported modes here.
        internal static bool TryPlanNativeComposition(Structures.ItemInfo main, Structures.ItemInfo minor,
            byte mode, out Database.ItemAttributeChange change)
        {
            change = null;
            if (NativeCompositionRefusal(main, minor, mode) != null) return false;
            ulong progress = (ulong)main.Composition + CompositionPoints(minor.Plus);
            if (progress > uint.MaxValue) return false;
            byte plus = main.Plus;
            while (plus < 9 && progress >= PlusRequirements(plus))
            {
                progress -= PlusRequirements(plus);
                plus++;
            }
            uint socket = main.SocketProgress;
            if (mode == 3)
            {
                uint c1 = main.SocketProgress, c2 = minor.SocketProgress;
                int b = (int)Math.Floor(0.9 * (c1 & 255)) + (int)Math.Floor(0.1 * (c2 & 255));
                int g = (int)Math.Floor(0.9 * ((c1 >> 8) & 255)) + (int)Math.Floor(0.1 * ((c2 >> 8) & 255));
                int r = (int)Math.Floor(0.9 * ((c1 >> 16) & 255)) + (int)Math.Floor(0.1 * ((c2 >> 16) & 255));
                socket = (uint)(b | (g << 8) | (r << 16));
            }
            change = new Database.ItemAttributeChange(main, plus, (uint)progress, socket);
            return change.Valid(main);
        }

        // Why a composition is refused, for the log and the GM; null when the rules allow it.
        internal static string NativeCompositionRefusal(Structures.ItemInfo main, Structures.ItemInfo minor, byte mode)
        {
            if (main == null) return "item not in the bag and not worn, or suspicious";
            if (minor == null) return "material not in the bag";
            if (main.UniqueID == minor.UniqueID) return "item and material are the same";
            if (main.Location != 0 && !Database.IsItemEquipmentPosition(main.Location)) return "item is in the wrong place";
            if (minor.Location != 0) return "material is not in the bag";
            if (!main.ItemtypeData.HasValue || !minor.ItemtypeData.HasValue) return "no itemtype row";
            if (main.Suspicious) return "item is suspicious";
            if (minor.Free) return "material is bound";
            if (minor.Locked) return "material is locked";
            if (minor.Suspicious) return "material is suspicious";
            if (main.Plus >= 9) return "item is already +" + main.Plus;
            if (minor.Plus == 0 || minor.Plus > 9) return "material is +" + minor.Plus;
            bool stone = minor.StaticID >= 730001 && minor.StaticID <= 730009 &&
                minor.Plus == minor.StaticID % 10;
            if (mode == 3) return main.StaticID != 300000 || minor.StaticID != 300000 ? "both must be mounts" : null;
            if (mode != 0 && mode != 2) return "unknown mode " + mode;
            if (Calculations.Items.ItemPosition(main.StaticID) == 0 || main.StaticID == 300000) return "item is no equipment";
            if (!stone && (Calculations.Items.TypeOfItem(main.StaticID) != Calculations.Items.TypeOfItem(minor.StaticID) ||
                Calculations.Items.ItemPosition(main.StaticID) != Calculations.Items.ItemPosition(minor.StaticID))) return "material is no stone and of another kind";
            return null;
        }

        // Forging window of the 5987 client. The numbers of its own checks (0x47D74B: 12 DragonBalls, 1 ToughDrill, 7 StarDrills)
        // and the rules of the Canyon server for the same actions (MsgItem.cs: 15 gems, Tortoise gems for bless, HP of a gem).
        internal const uint DragonBall = 1088000, ToughDrill = 1200005, StarDrill = 1200006, SuperTortoise = 700073;
        internal static bool IsNativeForgeGear(uint type)
        {
            var place = Calculations.Items.ItemPosition(type);
            return !Calculations.Items.IsArrow(type) && (place == Core.Enum.ItemLocation.Head || place == Core.Enum.ItemLocation.Necklace ||
                place == Core.Enum.ItemLocation.Armor || place == Core.Enum.ItemLocation.WeaponR || place == Core.Enum.ItemLocation.WeaponL ||
                place == Core.Enum.ItemLocation.Ring || place == Core.Enum.ItemLocation.Boots);
        }
        internal static bool TryPlanNativeSocket(Structures.ItemInfo item, bool toughDrill, out uint material, out int count)
        {
            material = 0; count = 0;
            if (item == null || !IsNativeForgeGear(item.StaticID) || item.Gem2 != 0) return false;
            bool weapon = Calculations.Items.ItemPosition(item.StaticID) == Core.Enum.ItemLocation.WeaponR, second = item.Gem1 != 0;
            material = weapon || !second ? DragonBall : toughDrill ? ToughDrill : StarDrill;
            count = weapon ? (second ? 5 : 1) : !second ? 12 : toughDrill ? 1 : 7;
            return true;
        }
        internal static bool TryPlanNativeBless(Structures.ItemInfo item, out byte next, out int gems)
        {
            next = 0; gems = 0;
            if (item == null || !IsNativeForgeGear(item.StaticID) || item.Bless >= 7) return false;
            next = (byte)(item.Bless < 1 ? 1 : item.Bless < 3 ? 3 : item.Bless < 5 ? 5 : 7);
            gems = next == 1 ? 5 : next == 3 ? 1 : next == 5 ? 3 : 5;
            return true;
        }
        internal static bool TryPlanNativeGems(uint gem, out uint price)
        {
            price = 0;
            if (gem < 700001 || gem > 700999 || gem % 10 < 1 || gem % 10 > 2 ||
                !Kernel.Itemtypes.ContainsKey(gem) || !Kernel.Itemtypes.ContainsKey(gem + 1)) return false;
            price = gem % 10 == 1 ? 10000u : gem / 10 == 70007 ? 1000000u : 800000u;
            return true;
        }
        internal static bool TryNativeEnchantRange(uint gem, out int least, out int most)
        {
            least = most = 0;
            if (gem < 700001 || gem > 700073 || gem % 10 < 1 || gem % 10 > 3) return false;
            if (gem % 10 == 1) { least = 1; most = 59; return true; }
            // Phoenix, Dragon, Fury, Rainbow, Kylin, Violet, Moon, Tortoise: refined, then super.
            int[] low = { 60, 100, 40, 80, 40, 60, 60, 40, 170, 200, 90, 170, 70, 140, 140, 170 };
            int[] high = { 109, 159, 89, 129, 89, 109, 109, 89, 229, 255, 149, 229, 119, 199, 199, 229 };
            int i = (int)(gem / 10 % 10) + (gem % 10 == 3 ? 8 : 0);
            least = low[i]; most = high[i];
            return true;
        }

        // Chances of the 5987 window in hundredths of a percent for one Meteor or DragonBall (ini\item_value_type.dat, reader
        // 0x73B7DE, lookup 0x7399C2). The key is (kind * 1000 + level) * 10 + quality, always of the item as it is now:
        // kind 8 armor and 7 other gear with the level digits of the type, 9 quality with the required level.
        private static Dictionary<uint, int> upgradeRates = new Dictionary<uint, int>();
        internal static int LoadUpgradeRates(IEnumerable<string> lines)
        {
            var rates = new Dictionary<uint, int>(); int unreadable = 0;
            foreach (string line in lines)
            {
                var p = line.Split(' '); var v = new uint[4];
                bool good = p.Length == 4;
                for (int i = 0; good && i < 4; i++) good = uint.TryParse(p[i], out v[i]);
                if (!good || v[0] < 7 || v[0] > 9 || v[1] > 999 || v[2] > 9) { unreadable++; continue; }
                rates[(v[0] * 1000 + v[1]) * 10 + v[2]] = (int)Math.Max(1u, Math.Min(10000u, v[3]));
            }
            upgradeRates = rates;
            return unreadable;
        }

        // 0x482D65: the kinds whose level upgrades the client counts as armor.
        private static bool IsLevelArmor(uint type)
        {
            uint kind = type % 1000000 / 1000;
            return kind >= 111 && kind <= 114 || kind == 117 || kind == 118 || kind == 123 || kind == 130 || kind == 131 ||
                kind >= 133 && kind <= 136 || kind == 138 || kind == 139 || kind >= 141 && kind <= 145 || kind == 148 || kind == 900;
        }

        // 0x482A59: from here on the window takes one DragonBall and no Meteors (Canyon: IsMeteorLevelUpgrade).
        internal static bool LevelNeedsDragonBall(uint type)
        {
            return type % 1000 / 10 >= (IsLevelArmor(type) ? 9 : 22);
        }

        // A row that the client does not have falls back to the number of Canyon.
        internal static int NativeUpgradeRate(uint type, int requiredLevel, uint next, int nextLevel, bool quality)
        {
            if (!quality && LevelNeedsDragonBall(type)) return 10000;
            uint kind = quality ? 9u : IsLevelArmor(type) ? 8u : 7u, level = quality ? (uint)requiredLevel : type % 1000 / 10;
            int rate;
            return upgradeRates.TryGetValue((kind * 1000 + level) * 10 + Math.Max(5, type % 10), out rate) ? rate :
                9999 / Player.NativeUpgradeCost(next, nextLevel, quality) + 1;
        }

        // Quick compose, modes 4 (gear) and 5 (mount): the chance is progress / needed points, and the progress is cleared
        // either way (STR_COMPOSE_IMMEDIATELY of the client, Canyon MsgDataArray QuickCompose). The roll is 0 to 9999.
        internal static string NativeQuickComposeRefusal(Structures.ItemInfo item, byte mode)
        {
            if (item == null || !item.ItemtypeData.HasValue) return "item not in the bag and not worn, or suspicious";
            if (item.Location != 0 && !Database.IsItemEquipmentPosition(item.Location)) return "item is in the wrong place";
            if (item.Suspicious) return "item is suspicious";
            if (mode != 4 && mode != 5) return "unknown mode " + mode;
            if ((mode == 5) != (item.StaticID == 300000) || Calculations.Items.ItemPosition(item.StaticID) == 0) return "wrong kind of item for mode " + mode;
            if (item.Plus >= 9) return "item is already +" + item.Plus;
            return item.Composition == 0 ? "item has no progress" : null;
        }
        internal static bool TryPlanNativeQuickCompose(Structures.ItemInfo item, byte mode, int roll, out Database.ItemAttributeChange change)
        {
            change = null;
            if (NativeQuickComposeRefusal(item, mode) != null) return false;
            // Canyon GetAddLevelExp: only the quick compose of a +2 mount counts against 90 points, everything else as in PlusRequirements.
            uint needed = mode == 5 && item.Plus == 2 ? 90u : PlusRequirements(item.Plus);
            bool success = (ulong)item.Composition * 10000 > (ulong)roll * needed;
            change = new Database.ItemAttributeChange(item, (byte)(item.Plus + (success ? 1 : 0)), 0, item.SocketProgress);
            return change.Valid(item);
        }

        // 5987 builders 0x76DD19, 0x76DD7D and 0x76DE0B: mode 4, count 5, main item 8, then the items that are used up.
        // Builder 0x76DDC9 sends a mode with the main item alone (12 bytes): quick compose.
        // Modes 6 (0x741934) and 7 (0x7418DB) have a number at 12 (callers 0x48335B, 0x4833AA, 0x53D3D5: ten times one
        // counter plus another). It is no item; their materials, at most 40, begin at 16.
        internal static bool TryDecodeNativeComposition(byte[] frame, out byte mode, out uint[] items)
        {
            string fault = NativeCompositionFault(frame);
            mode = 0; items = null;
            if (fault != null) return false;
            mode = frame[4];
            items = NativeCompositionItems(frame);
            return true;
        }

        private static uint[] NativeCompositionItems(byte[] frame)
        {
            var sent = new uint[frame[5]];
            Buffer.BlockCopy(frame, 8, sent, 0, 4 * sent.Length);
            if (frame[4] != 6 && frame[4] != 7) return sent;
            var seen = new HashSet<uint>();
            return sent.Where((id, place) => place == 0 || (place >= 2 && seen.Add(id))).ToArray();
        }

        // What is wrong with the layout of a message 2036; null when it can be read.
        internal static string NativeCompositionFault(byte[] frame)
        {
            if (frame == null || frame.Length < 20 || BitConverter.ToUInt16(frame, 2) != 2036) return "not a complete message 2036";
            int count = frame[5]; bool upgrade = frame[4] == 6 || frame[4] == 7, quick = frame[4] == 4 || frame[4] == 5;
            if (count < (quick ? 1 : upgrade ? 3 : 2) || count > (quick ? 1 : upgrade ? 42 : 40)) return "wrong count " + count;
            if (frame.Length != 16 + 4 * count || BitConverter.ToUInt16(frame, 0) != 8 + 4 * count) return "size does not fit count " + count;
            uint[] items = NativeCompositionItems(frame);
            return items.Any(i => i == 0) ? "an item number is zero" : items.Distinct().Count() != items.Length ? "the same item twice" : null;
        }

        // One refused message 2036: numbers only, no names.
        internal static string NativeCompositionReport(byte mode, uint[] items, string reason, Func<uint, Structures.ItemInfo> find)
        {
            Func<uint, string> show = uid =>
            {
                Structures.ItemInfo item = find(uid);
                return item == null ? uid + ":-" : uid + ":" + item.StaticID + "+" + item.Plus;
            };
            return "refused mode=" + mode + " reason=" + reason + " item=" + show(items[0]) + " materials=" + String.Join(",", items.Skip(1).Select(show));
        }

        private static void TellCompositionRefusal(Player user, string text)
        {
            PlayJournal.Write(user, "compose", text);
            if (user.FinishedLogin && user.CanAcceptSessionInput())
                user.SendSystemMsg("Please check the equipment and select the materials again.");
        }

        public static void CompositionHandler(byte[] packet, Player user)
        {
            if (user.UsesNative5987Game)
            {
                byte mode; uint[] items;
                if (!TryDecodeNativeComposition(packet, out mode, out items))
                {
                    if (packet != null && packet.Length >= 20 && (packet[4] == 6 || packet[4] == 7))
                        user.Handler.EndUpgrade(BitConverter.ToUInt32(packet, 8), packet[4] == 7, false);
                    TellCompositionRefusal(user, "refused reason=" + NativeCompositionFault(packet) + " frame=" + PlayJournal.WithoutText(packet));
                    return;
                }
                if (!user.FinishedLogin || !user.CanAcceptSessionInput())
                {
                    TellCompositionRefusal(user, NativeCompositionReport(mode, items, "the session is not open", uid => null));
                    return;
                }
                user.ForgeRefusal = null;
                if (mode == 6 || mode == 7)
                {
                    bool success = user.Handler.UpgradeNativeItem(items[0], items.Skip(1).ToArray(), mode == 7);
                    user.Handler.EndUpgrade(items[0], mode == 7, success);
                    if (user.ForgeRefusal != null) PlayJournal.Write(user, "compose", NativeCompositionReport(mode, items, user.ForgeRefusal, user.NativeForgeItem));
                    return;
                }
                if (mode == 4 || mode == 5)
                {
                    bool raised;
                    if (user.TryNativeQuickCompose(items[0], mode, out raised))
                        user.SendSystemMsg(raised ? "Quick composition succeeded!" : "Quick composition failed. The composition points were reset.");
                }
                for (int i = 1; i < items.Length; i++)
                    if (!user.TryNativeComposition(items[0], items[i], mode)) break;
                if (user.ForgeRefusal != null) TellCompositionRefusal(user, NativeCompositionReport(mode, items, user.ForgeRefusal, user.NativeForgeItem));
                if (!user.CanAcceptSessionInput()) user.Disconnect(false);
                return;
            }
            uint MainUID = BitConverter.ToUInt32(packet, 8),//Gets MainItem UID
                                             MinorUID = BitConverter.ToUInt32(packet, 12);//Gets Contribution UID
            if (!user.Inventory.ContainsKey(MainUID))
                return;
            if (!user.Inventory.ContainsKey(MinorUID))
                return;
            Structures.ItemInfo mainItem = user.Inventory[MainUID];
            Structures.ItemInfo minorItem = user.Inventory[MinorUID];
            if (minorItem.Free || minorItem.Locked || minorItem.Suspicious)
                return;
            byte CompositionType = packet[4];
            switch (CompositionType)
            {
                case 0:
                case 2:
                    {
                        if (minorItem.Plus == 0)
                            return;
                        if (mainItem.Plus > 11)
                            return;
                        uint composeAdd = CompositionPoints(minorItem.Plus);
                        mainItem.Composition += composeAdd;
                        user.RemoveItem(minorItem);
                        while (mainItem.Composition >= PlusRequirements(mainItem.Plus) && mainItem.Plus < 12)
                        {
                            mainItem.Composition -= PlusRequirements(mainItem.Plus);
                            mainItem.Plus++;
                        }
                        user.Inventory[mainItem.UniqueID] = mainItem;
                        user.Send(Packet.ItemInfoPacket.Create(mainItem, 3));
                        Database.ModifyItem(mainItem.Plus, "plus", mainItem.UniqueID);
                        Database.ModifyItem(mainItem.Composition, "progress", mainItem.UniqueID);
                        break;
                    }
                case 3://Steed Lineage
                    {
                        if (mainItem.Plus > 11)
                            return;
                        int color1 = (int)mainItem.SocketProgress;
                        int color2 = (int)minorItem.SocketProgress;
                        int B1 = color1 & 0xFF;
                        int B2 = color2 & 0xFF;
                        int G1 = (color1 >> 8) & 0xFF;
                        int G2 = (color2 >> 8) & 0xFF;
                        int R1 = (color1 >> 16) & 0xFF;
                        int R2 = (color2 >> 16) & 0xFF;
                        int newB = (int)Math.Floor(0.9 * B1) + (int)Math.Floor(0.1 * B2);
                        int newG = (int)Math.Floor(0.9 * G1) + (int)Math.Floor(0.1 * G2);
                        int newR = (int)Math.Floor(0.9 * R1) + (int)Math.Floor(0.1 * R2);
                        mainItem.SocketProgress = (uint)(newB | (newG << 8) | (newR << 16));

                        mainItem.Composition += CompositionPoints(minorItem.Plus);

                        user.RemoveItem(minorItem);
                        bool up = false;
                        while (mainItem.Composition >= PlusRequirements(mainItem.Plus))
                        {
                            mainItem.Composition -= PlusRequirements(mainItem.Plus);
                            mainItem.Plus++;
                            if (mainItem.Plus >= 12)
                                break;
                            up = true;
                        }
                        user.Inventory[mainItem.UniqueID] = mainItem;
                        user.Send(Packet.ItemInfoPacket.Create(mainItem, 3));
                        Database.ModifyItem(mainItem.Composition, "progress", mainItem.UniqueID);
                        if (up)
                            Database.ModifyItem(mainItem.Plus, "plus", mainItem.UniqueID);
                        Database.ModifyItem(mainItem.SocketProgress, "SocketProgress", mainItem.UniqueID);
                        break;
                    }
            }
        }
        #region Calculate Composition Points
        public static uint PlusRequirements(byte plus)
                    {
                switch (plus)
                {
                    case 0:
                        {
                            return 20;
                        }
                    case 1:
                        {
                            return 20;
                        }
                    case 2:
                        {
                            return 80;
                        }
                    case 3:
                        {
                            return 240;
                        }
                    case 4:
                        {
                            return 720;
                        }
                    case 5:
                        {
                            return 2160;
                        }
                    case 6:
                        {
                            return 6480;
                        }
                    case 7:
                        {
                            return 19440;
                        }
                    case 8:
                        {
                            return 58320;
                        }
                    case 9:
                        {
                            return 116640;
                        }
                    case 10:
                        {
                            return 233280;
                        }
                    case 11:
                        {
                            return 466560;
                        }
                    default:
                        {
                            return 0;
                        }
                }
            }
        
        public static uint CompositionPoints(byte plus)
        {
            uint pts = 0;
            switch (plus)
            {
                case 1:
                    pts = 10;
                    break;
                case 2:
                    pts = 40;
                    break;
                case 3:
                    pts = 120;
                    break;
                case 4:
                    pts = 360;
                    break;
                case 5:
                    pts = 1080;
                    break;
                case 6:
                    pts = 3240;
                    break;
                case 7:
                    pts = 9720;
                    break;
                case 8:
                    pts = 29160;
                    break;
                case 9:
                    pts = 87480;
                    break;
                case 10:
                    pts = 262440;
                    break;
                case 11:
                    pts = 787320;
                    break;                
            }
            return pts;
        }
        #endregion
    }
}
