using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;
using Albetros.Core.Util;
using Albetros.Core.Space;
using Albetros.Game.Packet;

namespace Albetros.Game
{
    public class GroundItem : Core.Space.ILocatableObject, IUniqueObject
    {
        public GroundItem(Structures.ItemInfo info, ushort x, ushort y, Map map, uint owner)
            : this(info, x, y, map, owner, null) { }

        internal GroundItem(Structures.ItemInfo info, ushort x, ushort y, Map map, uint owner, Database.GroundEscrow escrow)
        {
            /////////Initialize/////////
            if (escrow != null)
            {
                if (!escrow.Valid || info == null || info.UniqueID != escrow.Uid || info.Location != 0 ||
                    !escrow.MatchesMap(map) || x != escrow.X || y != escrow.Y ||
                    owner != escrow.LootOwner || !escrow.CanBePublished(DateTime.UtcNow.Ticks) ||
                    !Calculations.Movement.ItemCheck(map, new Point(x, y)) ||
                    map.Objects.OfType<GroundItem>().Any(g => g.Escrow != null && g.Escrow.Uid == escrow.Uid))
                    throw new InvalidOperationException("Ground escrow publication precondition");
                // Existing map UID allocator, but never publish over another map object.
                for (int n = 0; n <= 100001; n++)
                {
                    uint candidate = map.ItemCounter;
                    if (map.Search(candidate) == null) { _uid = candidate; break; }
                }
                if (_uid == 0) throw new InvalidOperationException("Ground UID exhausted");
            }
            else _uid = map.ItemCounter;
            Escrow = escrow;
            MoneyValue = 0;
            IsCP = false;
            _map = map;
            _location = new Core.Space.Point(x, y);
            Information = info;
            OwnerID = owner;
            DroppedAt = escrow == null ? DateTime.Now : new DateTime(escrow.Created, DateTimeKind.Utc).ToLocalTime();
            RemoveAt = escrow == null ? DateTime.Now.AddSeconds(50) : new DateTime(escrow.Expires, DateTimeKind.Utc).ToLocalTime();
            /////////Actions/////////
            bool inserted = _map.Insert(this);
            if (escrow != null && (!inserted || !object.ReferenceEquals(_map.Search(_uid), this)))
                throw new InvalidOperationException("Ground escrow publication failed");             
        }
        public GroundItem(uint StaticID, uint value, Point Where, Map map, uint owner, bool Cp = false)
        {
            _uid = map.ItemCounter;
            MoneyValue = value;
            IsCP = Cp;
            _map = map;
            Information = new Structures.ItemInfo(_uid, StaticID);
            Information.Amount = 1;
            _location = Where;
            OwnerID = owner;
            DroppedAt = DateTime.Now;
            RemoveAt = DateTime.Now.AddSeconds(25);
            _map.Insert(this);
        }
        // A trap of a skill (DaggerStorm): seen like an item, never picked up. The attack thread takes it away;
        // the floor thread does it after "until" if that failed.
        internal GroundItem(uint uid, uint look, Point where, Map map, uint owner, DateTime until)
        {
            _uid = uid;
            TrapLook = look;
            _map = map;
            _location = where;
            OwnerID = owner;
            DroppedAt = DateTime.Now;
            RemoveAt = until;
            _map.Insert(this);
        }
        internal readonly uint TrapLook; // 0 for an item
        public bool CanLoot(uint looterUID)
        {
            return (OwnerID == 0 || looterUID == OwnerID || DateTime.Now > DroppedAt.AddSeconds(20));
        }
        private uint _uid;
        public uint OwnerID;
        public DateTime DroppedAt;
        public DateTime RemoveAt;
        private Core.Space.Point _location;
        public Core.Space.Point Location { get { return _location; } set { _location = value; } }
        private Core.Space.IMap _map;
        public Core.Space.IMap Map { get { return _map; } set { _map = value; } }
        public uint UID
        {
            get { return _uid; }
            set { _uid = value; }
        }
        public ushort X
        {
            get { return (ushort)Location.X; }
            set { _location.X = value; }
        }
        public ushort Y
        {
            get { return (ushort)Location.Y; }
            set { _location.Y = value; }
        }
        public uint MoneyValue;
        public bool IsCP;
        public Structures.ItemInfo Information;
        // Only assigned under the exclusive world boundary; legacy pickup must never claim escrow.
        internal Database.GroundEscrow Escrow;
        internal bool SettlementPending;
    }
}
