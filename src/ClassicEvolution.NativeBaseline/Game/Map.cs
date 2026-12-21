using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;

namespace Albetros.Game
{
    public class Map : IMap
    {
        public uint ID { get; private set; }
        public uint DynamicID { get; private set; } // implement a new Map class for a dynamic map which basically proxies the dmap functions to the original
        private uint _bossCounter = 500000;
        private uint _mobCounter = 400000;
        private uint _sobCounter = 100000;
        private uint _itemCounter = 100000;
        public uint ItemCounter
        {
            get
            {
                if (_itemCounter > 200000)
                    _itemCounter = 100000;
                return _itemCounter++;
            }
        }
        public uint MobCounter
        {
            get
            {
                if (_mobCounter > 500000) _mobCounter = 400000;
                return _mobCounter++;
            }
        }
        public uint BossCounter
        {
            get
            {
                if (_bossCounter > 500500) _bossCounter = 500000;
                _bossCounter++;
                return _bossCounter;
            }
        }
        public uint SobCounter
        {
            get
            {
                if (_sobCounter >= 200000) _sobCounter = 100000;
                return _sobCounter++;
            }
        }
        public Albetros.Core.Util.ThreadSafeList<ILocatableObject> Objects { get; private set; }
        public int PlayerCount()
        {
            lock (Objects)
            {
                var select = from I in Objects
                             where I is Player
                             select I;
                return select.Count();
            }
        }
        public Map(uint dynamicID, uint id)
        {
            _mobCounter = 400000;
            ID = id;
            DynamicID = dynamicID;
            //dmap information

            Objects = new Albetros.Core.Util.ThreadSafeList<ILocatableObject>();
        }

        public IEnumerable<ILocatableObject> QueryScreen(ILocatableObject objCenter)
        {
            return QueryArea(new Rectangle(new Point(objCenter.Location.X - 18, objCenter.Location.Y - 18), 36, 36));
        }

        public IEnumerable<ILocatableObject> QueryArea(Rectangle area)
        {
            lock (Objects)
            {
                var query = from x in Objects
                            where area.AreaContains(x.Location)
                            select x;
                return query.ToArray();
            }
        }

        public bool Insert(ILocatableObject obj)
        {
            try
            {
                if (Objects.Contains(obj))
                    return false;

                obj.Map = this;
                if (obj is Player)
                {
                    var sender = obj as Player;
                    foreach (var target in QueryScreen(obj))
                    {
                        if (target != null)
                        {
                            if (target is Player)
                            {
                                var role = target as Player;
                                sender.SendSpawn(role);
                                role.SendSpawn(sender);
                            }
                            else if (target is Npc)
                            {
                                var role = target as Npc;
                                if (role != null && !sender.UsesNative5987Game)
                                { sender.Send(Packet.SpawnNpc.Create(role)); }
                            }
                            else if (target is Monster)
                            {
                                var role = target as Monster;
                                // Native monsters are published after map insertion through tracked spawn.
                                if (!sender.UsesNative5987Game && !role.ContainsFlag1(Core.Enum.Effect1.Dead))
                                    sender.Send(Packet.SpawnPlayerPacket.Create(role));
                            }
                            else if (target is GroundItem)
                            {
                                var role = target as GroundItem;
                                sender.Send(Packet.GroundItem.Create(role, 1));
                            }
                            else if (target is SOB)
                            {
                                var role = target as SOB;
                                sender.Send(Packet.SpawnSob.Create(role));
                            }
                            else if (target is AI)
                            {
                                var role = target as AI;
                                role.SendMySpawn(sender);
                            }
                        }
                    }
                }
                if (obj is Npc)//insert near other players makes npc spawn to locals!
                {
                    var sender = obj as Npc;
                    if (sender != null)
                    {
                        foreach (var target in QueryScreen(obj))
                        {
                            if (target != null)
                                if (target is Player)
                                {
                                    var role = target as Player;
                                    if (!role.UsesNative5987Game)
                                        role.Send(Packet.SpawnNpc.Create(sender));
                                }
                        }
                    }
                }
                if (obj is Monster)
                {
                    try
                    {
                        var sender = obj as Monster;
                        if (!sender.ContainsFlag1(Core.Enum.Effect1.Dead))
                        {
                            foreach (var target in QueryScreen(obj))
                            {
                                if (target != null && target is Player)
                                {
                                    var role = target as Player;
                                    if (!role.UsesNative5987Game)
                                        role.Send(Packet.SpawnPlayerPacket.Create(sender));

                                }
                            }
                        }
                    }
                    catch { }
                }
                if (obj is GroundItem)
                {
                    try
                    {
                        var role = obj as GroundItem;
                        {
                            var players = from I in QueryScreen(role) where I is Player select I;
                            // Ground objects must exist even when the map has no nearby players.
                            foreach (Player user in players)
                            {
                                if (user == null)
                                    continue;
                                user.AddtoScreenItemList(role.UID, true);
                            }
                        }
                    }
                    catch { }
                }
                if (obj is AI)
                {
                    var role = obj as AI;
                    {
                        var players = from I in QueryScreen(role) where I is Player select I;
                        if (players.Count() < 1)
                            return true;
                        foreach (Player user in players)
                        {
                            if (user == null)
                                continue;
                            user.AddToScreenAIList(role.UID, true);
                        }
                    }

                }
                Objects.Add(obj);
                // Search must resolve the inserted object before native spawn tracking.
                try
                {
                    var player = obj as Player;
                    var monster = obj as Monster;
                    var npc = obj as Npc;
                    if (player != null && player.UsesNative5987Game && player.FinishedLogin)
                    {
                        foreach (var nearby in QueryScreen(player))
                        {
                            var mob = nearby as Monster;
                            if (mob != null) player.AddToScreenMobList(mob.UID, true);
                            var nearbyNpc = nearby as Npc;
                            if (nearbyNpc != null) player.AddToScreenNpcList(nearbyNpc.UID, true);
                        }
                    }
                    else if (npc != null)
                    {
                        foreach (var nearby in QueryScreen(npc))
                        {
                            var observer = nearby as Player;
                            if (observer != null && observer.UsesNative5987Game)
                                observer.AddToScreenNpcList(npc.UID, true);
                        }
                    }
                    else if (monster != null && monster.Alive && !monster.ContainsFlag1(Core.Enum.Effect1.Dead))
                    {
                        foreach (var nearby in QueryScreen(monster))
                        {
                            var observer = nearby as Player;
                            if (observer != null && observer.UsesNative5987Game)
                                observer.AddToScreenMobList(monster.UID, true);
                        }
                    }
                }
                catch (Exception error) { Kernel.WriteLine(error); }
                return true;
            }
            catch { return false; }
        }
        public bool Remove(ILocatableObject obj, bool updatelocal)
        {
            try
            {
                if (updatelocal)
                    foreach (ILocatableObject role in QueryScreen(obj))
                    {
                        if (role is Player)
                        {
                            Player p = role as Player;
                            if (p == null)
                                continue;
                            if (obj is Player && obj != p)
                                p.RemoveFromScreenEntityList(obj.UID);
                            else if (obj is Monster && obj != p)
                                p.RemoveFromScreenMobList(obj.UID);
                            else if (obj is Npc && obj != p)
                                p.RemoveFromScreenNpcList(obj.UID);
                            else if (obj is SOB && obj != p)
                                p.RemoveFromScreenSobList(obj.UID);
                            else if (obj is GroundItem && obj != p)
                            {
                                p.RemoveFromScreenItemList(obj.UID);
                                GroundItem z = obj as GroundItem;
                                p.Send(Packet.GroundItem.Create(z, 2));
                            }
                        }
                    }
                return Objects.Remove(obj);
            }
            catch { return false; }
        }
        public ILocatableObject Search(uint uid)
        {
            lock (Objects)
            {
                var query = from x in Objects
                            where x.UID == uid
                            select x;
                return query.FirstOrDefault();
            }
        }
        public T Search<T>(uint id)
            where T : ILocatableObject
        {
            foreach (var target in Objects)
            {
                if (target is T)
                {
                    if (id != 0)
                    {
                        if (target.UID == id)
                        {
                            return (T) target;
                        }
                    }
                    else
                    {
                        return (T) target;
                    }
                }
            }

            return default(T);
        }
        public bool Translate(ILocatableObject obj, Point to)
        {
            if (ValidTranslation(obj.Location, to))
            {
                obj.Location = to;
                Player user = obj as Player;
                if (user == null)
                    return false;
                user.X = (ushort)user.Location.X;
                user.Y = (ushort)user.Location.Y;
                //I THINK this would work... could be wrong though.
                //Need to update client actual X/Y! location is great but need to make sure spawn packet and such is modified.
                return true;
            }
            else return false;
        }

        public bool ValidLocation(Point point)
        {
            try
            {
                return Kernel.DmapHandler.Maps[(int)ID].Check(point.X, point.Y);
            }
            catch { return false; }
        }
        public bool ValidTranslation(Point from, Point to)
        {
          /*  var fromHeight = Kernel.DmapHandler.Maps[(int) ID].GetHeight(from.X, from.Y);
            var toHeight = Kernel.DmapHandler.Maps[(int) ID].GetHeight(to.X, to.Y);
            var deltaHeight = toHeight - fromHeight;
            Console.WriteLine("ValidTranslation from[{0},{1}] to[{2},{3}]: {4} - {5} = {6}", from.X, from.Y, to.X,
                              to.Y, toHeight, fromHeight, deltaHeight);*/            
            return Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y- to.Y)) < 18 && ValidLocation(to);
        }
    }
}
