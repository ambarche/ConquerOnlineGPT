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
        public bool Vending { get { var carpet = Carpet; return carpet != null && carpet.Vending; } }
        public DictionaryV2<uint, SaleItem> Items = new DictionaryV2<uint,SaleItem>();
        public uint ShopID { get { var carpet = Carpet; return carpet == null ? 0 : carpet.UID; } }
        public Packet.TalkPacket HawkMsg = new Packet.TalkPacket("");

        public PlayerShop(Player user)
        {
            Owner = user;
        }
        // Steps between a player and the place of a flag (two beside it), -1 when that flag is out of reach. The original takes
        // exactly that place; the 5987 client lets the player sit down on the tiles around it as well (0x777084).
        internal static int FlagDistance(int flagX, int flagY, int x, int y, bool native)
        {
            int steps = Math.Max(Math.Abs(flagX + 2 - x), Math.Abs(flagY - y));
            return steps <= (native ? 3 : 0) ? steps : -1;
        }

        private static readonly object flags = new object();
        public bool StartVending()
        {
            lock (flags) // two players cannot take one flag
            {
                int best = int.MaxValue;
                foreach (var o in Owner.Map.QueryScreen(Owner))
                {
                    var role = o as Npc;
                    if (role == null || role.Mesh != 0x43E || role.Vending) continue;
                    int steps = FlagDistance(role.X, role.Y, Owner.X, Owner.Y, Owner.UsesNative5987Game);
                    if (steps < 0 || steps >= best) continue;
                    best = steps; Carpet = role;
                }
                if (Carpet == null)
                    return false;
                Carpet.StartVending(Owner.Name);
                Carpet.Map.Remove(Carpet, false);
                Carpet.Map.Insert(Carpet);
                ShowCarpet(Carpet);
                return Vending;
            }
        }
        // The insert reaches only players who did not see this NPC yet; the 5987 client replaces the one it has (0x7B4031).
        private static void ShowCarpet(Npc carpet)
        {
            foreach (var o in carpet.Map.QueryScreen(carpet))
            {
                var near = o as Player;
                if (near != null && near.UsesNative5987Game) near.RefreshNpc(carpet.UID);
            }
        }
        public void StopVending()
        {
            HawkMsg.Words = "";
            lock (flags)
                if (Carpet != null)
                {
                    Carpet.StopVending();
                    Carpet.Map.Remove(Carpet, false);
                    Carpet.Map.Insert(Carpet);
                    ShowCarpet(Carpet);
                    Carpet = null;
                }
            lock (Items) Items.Clear();
        }              
    }
}
