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
            if (main == null || minor == null || main.UniqueID == minor.UniqueID ||
                main.Location != 0 || minor.Location != 0 || !main.ItemtypeData.HasValue || !minor.ItemtypeData.HasValue ||
                main.Suspicious || minor.Free || minor.Locked || minor.Suspicious ||
                main.Plus >= 9 || minor.Plus == 0 || minor.Plus > 9) return false;
            bool stone = minor.StaticID >= 730001 && minor.StaticID <= 730009 &&
                minor.Plus == minor.StaticID % 10;
            if (mode == 3)
            {
                if (main.StaticID != 300000 || minor.StaticID != 300000) return false;
            }
            else if (mode == 0 || mode == 2)
            {
                if (Calculations.Items.ItemPosition(main.StaticID) == 0 || main.StaticID == 300000 ||
                    (!stone && (Calculations.Items.TypeOfItem(main.StaticID) != Calculations.Items.TypeOfItem(minor.StaticID) ||
                    Calculations.Items.ItemPosition(main.StaticID) != Calculations.Items.ItemPosition(minor.StaticID)))) return false;
            }
            else return false;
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

        // 5987 builders 0x76DD7D and 0x76DE0B: mode 4, count 5, main item 8, then the items that are used up.
        internal static bool TryDecodeNativeComposition(byte[] frame, out byte mode, out uint[] items)
        {
            mode = 0; items = null;
            if (frame == null || frame.Length < 24 || BitConverter.ToUInt16(frame, 2) != 2036) return false;
            int count = frame[5];
            if (count < 2 || count > 40 || frame.Length != 16 + 4 * count ||
                BitConverter.ToUInt16(frame, 0) != 8 + 4 * count) return false;
            mode = frame[4];
            items = new uint[count];
            Buffer.BlockCopy(frame, 8, items, 0, 4 * count);
            return items.All(i => i != 0) && items.Distinct().Count() == count;
        }

        public static void CompositionHandler(byte[] packet, Player user)
        {
            if (user.UsesNative5987Game)
            {
                byte mode; uint[] items;
                if (!TryDecodeNativeComposition(packet, out mode, out items) || !user.FinishedLogin || !user.CanAcceptSessionInput()) return;
                if (mode == 6 || mode == 7)
                {
                    // Level (6) and quality (7) upgrade: one original attempt per material, until one succeeds.
                    for (int i = 1; i < items.Length; i++)
                        if (!user.Handler.UpgradeNativeItem(items[0], items[i], mode == 7)) return;
                    return;
                }
                for (int i = 1; i < items.Length; i++)
                    if (!user.TryNativeComposition(items[0], items[i], mode)) break;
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
