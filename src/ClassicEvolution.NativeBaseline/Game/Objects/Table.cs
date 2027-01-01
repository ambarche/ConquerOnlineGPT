using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Enum;
using Albetros.Core.Util;
using Albetros.Game.Packet;
namespace Albetros.Game
{
    public class Table: ILocatableObject
    {
        // 5987 poker02.DMap has 20 pairs of 8x8 blanket tiles. The same
        // footprints are open in poker.DMap. Use Albetros /table command's
        // no-limit minimum in each hall's currency and reserve 101941 for GM.
        internal static void PlaceInHall(Map hall)
        {
            if (hall.DynamicID != hall.ID || (hall.ID != 1858 && hall.ID != 1860)) return;
            bool vip = hall.ID == 1860;
            uint index = vip ? 21u : 1u;
            for (int y = 68; y <= 116; y += 16)
                for (int x = 62; x <= 130; x += 17)
                {
                    hall.Insert(new Table {
                        UID = 101941u + index, ID = index,
                        Location = new Point(x, y),
                        CurrencyType = vip ? PokerCurrency.CP : PokerCurrency.Gold,
                        BetType = PokerBetType.NoLimit
                    });
                    index++;
                }
        }

        public Table()
        {
            Mesh = 0x6e232f;
            UID = 101941;
            ID = 10;
            CurrentPot = 0;
            MinimumBet = 10000;
        }
        public List<Player> Users = new List<Player>();
        public uint Mesh = 0x6e232f;
        public IMap Map { get; set; }
        public uint ID { get; set; }
        public uint UID { get; set; }
        public Point Location { get; set; }
        public ushort X { get { return (ushort)Location.X; } }
        public ushort Y { get { return (ushort)Location.Y; } }
        public uint CurrentPot, MinimumBet;
        public PokerBetType BetType = PokerBetType.FixedBet;
        public PokerCurrency CurrencyType = PokerCurrency.Gold;
        private TableState _state;
        public TableState State
        {
            get {return _state;}
            set
            {
                _state = value;
                ToPlayers(new DataPacket
                {
                    Id = UID,
                    Data1 = (uint)value,
                    Action = DataAction.TableState,
                });
            }
        }
        public void ToScreen(byte[] data)
        {
            var objs = from I in this.Map.QueryScreen(this) where I is Player select I;
            if (objs.Count() < 1)
                return;
            foreach (Player p in objs)
            {
                if (p == null)
                    continue;
                p.Send(data);
            }
        }
        public void ToPlayers(byte[] data)
        {
            lock (Users)
                foreach (Player p in Users)                
                    p.Send(data);                
        }
        public void HandleAction(PokerAction receive, Player user)
        {

        }
    }
}


/* Location = new Core.Space.Point(user.X, user.Y),
                Map = user.Map,
                Mesh = (uint)0x6e232f,
                UID = 101941,
                ID = 10,
                BetType = PokerBetType.NoLimit,
                CurrentPot = 0,
                MinimumBet = 10000,
                Users = new List<Player>(),
 * 
            packet.CurrencyType = table.CurrencyType;
            packet.BetType = table.BetType;
            packet.BetMinimum = table.MinimumBet;
            packet.State = table.State;
            packet.PotAmount = table.CurrentPot;
            packet.TableIndex = (uint)(table.ID-1);
            packet.PlayerAmount = (byte)(table.Users.Count);
*/