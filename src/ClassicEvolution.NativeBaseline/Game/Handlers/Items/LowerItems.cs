using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;
using Albetros.Game.Objects;

namespace Albetros.Game
{
    public partial class Handler
    {
        public static bool LowerAllItems(Player p)
        {
            bool success = true;
            for (ItemLocation i = ItemLocation.Head; i <ItemLocation.Steed; i++)
            {
                var itm = p.Equipment.GetItemBySlot(i);
                if (itm != null)
                    if(!LowerItem(itm, p))
                        success = false;
            }
            p.Recalculate();
            return success;
        }
        internal static uint RebornItemType(uint id, ushort slot)
        {
            return id / 1000 * 1000 + Common.RebornItemLevels[slot] * 10 + id % 10;
        }
        public static bool LowerItem(Structures.ItemInfo itm, Player p)
        {
            uint parsedID = RebornItemType(itm.StaticID, (ushort)itm.Location);
            bool success = itm.ChangeItemtype(parsedID);
            p.Equipment.SetSlot(itm, (ItemLocation)itm.Location);
            p.Send(Packet.ItemInfoPacket.Create(itm, 3));
            return success;
        }
    }
}
