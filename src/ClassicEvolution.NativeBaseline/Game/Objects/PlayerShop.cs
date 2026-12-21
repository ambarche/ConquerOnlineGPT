using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Util;
using Albetros.Core;
using Albetros.Core.Enum;
namespace Albetros.Game
{
    public struct SaleItem
    {
        public Structures.ItemInfo Item;
        public uint Price;
        public bool CpCost;
        public SaleItem(Structures.ItemInfo _item, uint _cost, bool _cp = false)
        {
            Item = _item;
            Price = _cost;
            CpCost = _cp;
        }
    }
    public class PlayerShop  
    {
        public Player Owner;
        public Npc Carpet;
        public bool Vending { get { if (Carpet == null)return false; return Carpet.Vending; } }
        public DictionaryV2<uint, SaleItem> Items = new DictionaryV2<uint,SaleItem>();
        public uint ShopID { get { if (Carpet == null)return 0; return Carpet.UID; } }
        public Packet.TalkPacket HawkMsg = new Packet.TalkPacket("");

        public PlayerShop(Player user)
        {
            Owner = user;
        }
        public bool StartVending()
        {
            var locals = Owner.Map.QueryScreen(Owner);
            foreach(var o in locals)
                if (o is Npc && o.Location.X == Owner.X - 2 && o.Location.Y == Owner.Y)
                {
                    var role = o as Npc;
                    if (role != null && role.Mesh == 0x43E)
                    {
                        Carpet = role;
                        break;
                    }
                }
            if (Carpet == null)
                return false;
            Carpet.StartVending(Owner.Name);
            Carpet.Map.Remove(Carpet, false);
            Carpet.Map.Insert(Carpet);

            return Vending;
        }
        public void StopVending()
        {
            HawkMsg.Words = "";
            if (Carpet != null)
            {
                Carpet.StopVending();
                Carpet.Map.Remove(Carpet, false);
                Carpet.Map.Insert(Carpet);
                Carpet = null;
            }
            Items.Clear();
        }              
    }
}
