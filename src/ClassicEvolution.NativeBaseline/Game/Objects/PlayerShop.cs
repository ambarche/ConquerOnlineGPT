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
        internal Npc Flag; // the numbered flag beside the carpet, taken while the booth is open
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
                if (Vending) return false;
                int best = int.MaxValue;
                Npc flag = null;
                foreach (var o in Owner.Map.QueryScreen(Owner))
                {
                    var role = o as Npc;
                    if (role == null || role.Mesh != 0x43E || role.Vending) continue;
                    int steps = FlagDistance(role.X, role.Y, Owner.X, Owner.Y, Owner.UsesNative5987Game);
                    if (steps < 0 || steps >= best) continue;
                    best = steps; flag = role;
                }
                if (flag == null)
                    return false;
                uint uid = FreeUid((Map)flag.Map);
                if (uid == 0) return false;
                var carpet = flag.StartVending(Owner.Name, uid);
                if (!carpet.Map.Insert(carpet)) { flag.StopVending(); return false; }
                Flag = flag;
                Carpet = carpet;
                return true;
            }
        }
        // The counter Albetros made for booths (Structures\Booth.cs), but never the number of another object of the map.
        private static uint FreeUid(Map map)
        {
            for (int n = 0; n <= 100001; n++)
            {
                uint candidate = map.SobCounter;
                if (map.Search(candidate) == null) return candidate;
            }
            return 0;
        }
        public void StopVending()
        {
            HawkMsg.Words = "";
            lock (flags)
                if (Carpet != null)
                {
                    var carpet = Carpet;
                    Carpet = null;
                    carpet.Map.Remove(carpet, true); // everybody near loses the carpet; the flag never left
                    Flag.StopVending();
                    Flag = null;
                }
            lock (Items) Items.Clear();
        }              
    }
}
