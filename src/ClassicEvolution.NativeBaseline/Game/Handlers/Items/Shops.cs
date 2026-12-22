using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Game.Packet;
using Albetros.Core.Enum;
using Albetros.Core.Space;
namespace Albetros.Game
{
    public partial class Handler
    {
        internal static bool TryShopCost(uint unitPrice, uint amount, int inventoryCount, out uint cost)
        {
            cost = 0;
            if (inventoryCount < 0 || inventoryCount > 40 || amount == 0 ||
                amount > (uint)(40 - inventoryCount)) return false;
            ulong total = (ulong)unitPrice * amount;
            if (total > uint.MaxValue) return false;
            cost = (uint)total;
            return true;
        }

        internal static bool TryShopSale(uint balance, uint maxBalance, uint unitPrice,
            ushort currentDura, ushort maxDura, out uint proceeds)
        {
            proceeds = 0;
            ulong price = unitPrice / 3u;
            if (currentDura == 0) price = 0;
            else if (maxDura != 0 && currentDura <= maxDura)
                price = price * currentDura / maxDura;
            else return false;
            if (balance > maxBalance || price > maxBalance - balance) return false;
            proceeds = (uint)price;
            return true;
        }


        public static void SellToShop(ItemPacket packet, Player user)
        {

            ILocatableObject pull = user.Map.Search<Npc>(packet.Id);
            if (pull is Npc)
            {
                Npc role = pull as Npc;
                if (user.UsesNative5987Game)
                {
                    if (!user.Alive || !ShopFile.Shops.ContainsKey(packet.Id) ||
                        Calculations.Movement.Distance(user.X, user.Y, role.Location.X, role.Location.Y) > 18) return;
                    user.TryNativeShopSell(packet.Data1);
                    return;
                }
                if (packet.Id != 2888)
                    if (role != null && Calculations.Movement.Distance(user.X, user.Y, role.Location.X, role.Location.Y) > 18)
                        return;
                Structures.ItemInfo item;
                if (user.Inventory.TryGetValue(packet.Data1, out item))
                {
                    if (!item.ItemtypeData.HasValue)
                        return;
                    if (item.Locked)
                        return;
                    if (item.Suspicious)
                        return;
                    uint price;
                    if (!TryShopSale(user.Money, (uint)Albetros.Core.Common.MAX_USERMONEY,
                        Kernel.Itemtypes[item.StaticID].Price, item.CurrentDura, item.MaximumDura, out price)) return;
                    user.Money += price;
                    user.RemoveItem(item);
                }
            }
        }
        public static void BuyFromShop(ItemPacket packet, Player user)
        {

            ILocatableObject pull = user.Map.Search<Npc>(packet.Id);
            if (pull is Npc)
            {
                Npc role = pull as Npc;
                if (packet.Id != 2888)
                    if (role != null && Calculations.Movement.Distance(user.X, user.Y, role.Location.X, role.Location.Y) > 18)
                        return;
            }

            // The mall, shop 2888, has no NPC in the original either. Every other shop needs its NPC nearby.
            if (user.UsesNative5987Game && (!user.Alive || (packet.Id != 2888 && (!(pull is Npc) ||
                Calculations.Movement.Distance(user.X, user.Y, ((Npc)pull).Location.X, ((Npc)pull).Location.Y) > 18))))
                return;

            ShopFile.Shop shop = new ShopFile.Shop();
            if (ShopFile.Shops.TryGetValue(packet.Id, out shop))
            {
                if (shop.UID == 0)
                    return;
                if (!shop.Items.Contains(packet.Data1))
                    return;
                if (!Kernel.Itemtypes.ContainsKey(packet.Data1))
                    return;
                Structures.Itemtype iteminfo = Kernel.Itemtypes[packet.Data1];
                uint amount = packet.Data2;
                uint goldCost = 0, cpCost = 0;
                if (shop.MoneyType == ShopFile.MoneyType.Gold)
                {
                    if (!TryShopCost(iteminfo.Price, amount, user.Inventory.Count, out goldCost)) return;
                }
                else if (shop.MoneyType == ShopFile.MoneyType.ConquerPoints)
                {
                    if (!TryShopCost(iteminfo.EMoneyPrice, amount, user.Inventory.Count, out cpCost)) return;
                }
                else return;
                if (user.UsesNative5987Game)
                {
                    bool cp = shop.MoneyType == ShopFile.MoneyType.ConquerPoints;
                    byte plus = cp && iteminfo.Id >= 730001 && iteminfo.Id <= 730008 ?
                        (byte)(iteminfo.Id % 10) : (byte)0;
                    uint price = cp ? iteminfo.EMoneyPrice : iteminfo.Price;
                    // The mall lists SpeedArrow (1050002) for 0 CP and every NPC buys it for silver.
                    if (price != 0) user.TryNativeShopBuy(iteminfo.Id, amount, cp, price, plus);
                    return;
                }
                switch (shop.MoneyType)
                {
                    case ShopFile.MoneyType.Gold: 
                        {
                            if (user.Money < goldCost)
                                return;
                            user.Money -= goldCost;
                            for (int I = 0; I < amount; I++)
                                user.AddItem(iteminfo.Id, 0, 0, 0, 0, 0);
                            break;
                        }
                    case ShopFile.MoneyType.ConquerPoints:
                        {
                            if (user.CP < cpCost)
                                return;
                            user.CP -= cpCost;
                            byte plus = 0;
                            if (iteminfo.Id >= 730001 && iteminfo.Id <= 730008)
                                plus = (byte)(iteminfo.Id % 10);
                            for (int I = 0; I < amount; I++)
                                user.AddItem(iteminfo.Id, plus, 0, 0, 0, 0);
                            break;
                        }
                }


            }
        }
    }
}
