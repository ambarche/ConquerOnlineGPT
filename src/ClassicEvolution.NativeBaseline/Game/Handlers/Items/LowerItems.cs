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
        public static bool LowerItem(Structures.ItemInfo itm, Player p)
        {
            uint parsedID = itm.StaticID / 1000;
            parsedID *= 1000;
            parsedID += Common.RebornItemLevels[itm.Location] * 10+ itm.StaticID % 10;
            bool success = itm.ChangeItemtype(parsedID);
            p.Equipment.SetSlot(itm, (ItemLocation)itm.Location);
            p.Send(Packet.ItemInfoPacket.Create(itm, 3));
            return success;
        }
    }
}
