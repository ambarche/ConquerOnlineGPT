using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;
using Albetros.Core.Util;
using Albetros.Game.Packet;

namespace Albetros.Game
{
    public class Npc : Core.Space.ILocatableObject, IUniqueObject
    {
        public void StartVending(string OwnerName)
        {
            Name = OwnerName;
            Vending = true;
            Mesh = 0x196;
            Flag = 0x0E;
            _location.X += 3;
        }
        public void StopVending()
        {
            Name = null; // as loaded: an empty name would take the number of the flag away
            Vending = false;
            Mesh = 0x43E;
            Flag = 0x10;
            _location.X -=3;
        }
        private uint _uid;
        /// <summary>
        /// Use to control if a market flag is ALREADY being used by a player for vending uses. 
        /// </summary>
        public bool Vending = false;
        private Core.Space.Point _location;
        public Core.Space.Point Location { get { return _location; } set { _location = value; } }
        private Core.Space.IMap _map;
        public Core.Space.IMap Map { get { return _map; } set { _map = value; } }
        public uint UID
        {
            get { return _uid; }
            set { _uid = value; }            
        }
        public uint ID;
        public byte  Flag;
        public ushort Mesh;
        public string Name;
        public int X
        {
            get { return Location.X; }
        }
        public int Y
        {
            get { return Location.Y; }
        }
        public uint MapID
        {
            get { return Map.ID; }
        }
        public Npc(ushort x, ushort y, ushort map, uint uniqueID, uint scriptID, byte type, ushort mesh)
        {
            _location = new Core.Space.Point(x, y);
            if (!Kernel.Maps.ContainsKey(map))
                Kernel.Maps.Add(map, new Game.Map(map,map));
            _map = Kernel.Maps[map];
            _uid = uniqueID;
            ID = scriptID;
            Flag = type;
            Mesh = mesh;
            Name = null;
        }
        public Npc() { }
        public Npc(ushort x, ushort y, Map map, uint uid, uint script, ushort mesh)
        {
            _location = new Core.Space.Point(x, y);
            _map = map;
            _uid = uid;
            ID = script;
            Flag = 2;
            Mesh = mesh;
            Name = null;
        }
    }
}
