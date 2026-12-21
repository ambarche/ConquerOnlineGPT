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
    public class OLDPokerTable : ILocatableObject
    {
        public List<Player> Users = new List<Player>();
        //Dealer?
        private uint _uid, _mesh,_currentPot, _minimumBet,  _id;
        private PokerBetType _betType;
        private Point _location;
        private IMap _map;
        public PokerCurrency CurrencyType = PokerCurrency.Gold;
        private TableState _state = TableState.Pocket;
        public TableState State
        {
            get { return _state; }
            set
            {
                _state = value;

                var Items = from I in this.Map.QueryScreen(this) where I is Player select I;
                if (Items.Count() < 1)
                    return;
                foreach (Player p in Items)
                {
                    if (p == null)
                        continue;
                    p.Send(new DataPacket
                    {
                        Id = UID,
                        Data1 = (uint)value,
                        Action = DataAction.TableState,
                    });
                }
            }
        }
        public uint SeatIDTest = 0;
        public PokerBetType BetType
        {
            get { return _betType; }
            set { _betType = value; }
        }
        public uint Mesh
        {
            get { return _mesh; }
            set { _mesh = value; }
        }
        public uint MinimumBet
        {
            get { return _minimumBet; }
            set { _minimumBet = value; }
        }
        public uint CurrentPot
        {
            get { return _currentPot; }
            set { _currentPot = value; }
        }
        public uint UID
        {
            get { return _uid; }
            set { _uid = value; }
        }
        public uint ID
        {
            get { return _id; }
            set { _id = value; }
        }
        public ushort X
        {
            get { return (ushort)_location.X; }
            set { _location.X = value; }
        }
        public ushort Y
        {
            get { return (ushort)_location.Y; }
            set { _location.Y = value; }
        }
        public Point Location
        {
            get { return _location; }
            set { _location = value; }
        }
        public IMap Map
        {
            get { return _map; }
            set { _map = value; }
        }
        public void HandleAction(PokerAction packet, Player user)
        {
            
        }

    }
}
