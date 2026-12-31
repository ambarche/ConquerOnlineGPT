using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Handlers
{
    // The 5987 client shows map 1002 as n-newplain (824 x 824, centre 300,278). The original database was made for
    // newplain (972 x 972, centre 430,378), so every place on that map is translated here, and only here.
    // Sources: ini\MapDestination.dat of the client (NPC number and place, hunting zones), the portals inside
    // n-newplain.DMap, and cq_npc of Canyon 6090, which uses the same map. Places marked "moved" are in neither;
    // they keep their distance to the centre. The database is not changed.
    internal static class NewTwinCity
    {
        internal const uint MapId = 1002;
        internal static bool Active; // set once the server itself has loaded that map

        // uid, place in the original database, place on the new map
        internal static readonly ushort[][] Npcs = {
            new ushort[]{1,415,351,286,252}, new ushort[]{3,466,327,338,227}, new ushort[]{4,412,366,285,267}, new ushort[]{5,452,330,319,231},
            new ushort[]{8,409,351,281,250}, new ushort[]{31,455,293,324,192}, new ushort[]{43,512,351,386,250}, new ushort[]{380,350,337,221,237},
            new ushort[]{423,412,361,285,261}, new ushort[]{1152,393,235,265,134}, new ushort[]{2001,435,438,307,338}, new ushort[]{4293,45,395,46,279},
            new ushort[]{4452,353,325,225,226}, new ushort[]{4453,350,327,225,230}, new ushort[]{4610,422,396,294,288}, new ushort[]{4619,507,135,399,220},
            new ushort[]{5533,406,390,279,290}, new ushort[]{5600,388,386,260,286}, new ushort[]{10002,412,376,283,275}, new ushort[]{10003,398,392,269,290},
            new ushort[]{10019,421,352,295,251}, new ushort[]{10020,459,332,331,231}, new ushort[]{10021,459,291,330,191}, new ushort[]{10050,435,440,307,340},
            new ushort[]{10054,60,463,72,354}, new ushort[]{10063,424,350,289,251}, new ushort[]{20005,365,92,230,224}, new ushort[]{30104,444,380,313,282},
            // moved
            new ushort[]{1061,409,392,284,295}, new ushort[]{1337,438,377,308,277}, new ushort[]{4461,350,321,229,226}, new ushort[]{5336,448,395,318,295},
            new ushort[]{5337,430,395,300,295}, new ushort[]{5338,446,343,316,243}, new ushort[]{5339,465,343,335,243}, new ushort[]{5340,480,386,350,286},
            new ushort[]{5341,480,367,350,267}, new ushort[]{5601,388,383,262,290}, new ushort[]{8588,423,362,293,262}, new ushort[]{8695,372,407,242,307} };
        // Uids above 65535: 101607 is Boxer 805, 101887 and 101889 are the clan NPCs 10026 and 10027 of MapDestination.
        internal static readonly uint[][] MoreNpcs = {
            new uint[]{101607,350,335,222,233}, new uint[]{101887,471,348,329,134}, new uint[]{101889,461,348,345,134} };

        // Where scripts, portals and scrolls of the original send somebody on 1002.
        internal static readonly ushort[][] Arrivals = {
            new ushort[]{430,378,300,278}, new ushort[]{430,380,300,278}, new ushort[]{438,377,300,278}, new ushort[]{438,379,300,278}, new ushort[]{438,381,300,278},
            new ushort[]{438,382,300,278}, new ushort[]{439,383,300,278}, new ushort[]{439,384,300,278}, new ushort[]{439,385,300,278}, new ushort[]{441,380,300,278},
            new ushort[]{400,400,300,278}, new ushort[]{342,723,300,278},
            new ushort[]{402,391,278,290}, new ushort[]{403,394,278,290}, // job centre
            new ushort[]{386,391,258,292}, // stable
            new ushort[]{958,555,805,523}, new ushort[]{555,957,523,806}, new ushort[]{69,473,72,350}, new ushort[]{232,190,523,330}, // Maple Forest, Love Canyon, Desert, Bird Island
            new ushort[]{53,399,48,283}, // mine
            new ushort[]{455,295,327,195}, new ushort[]{453,335,323,235}, new ushort[]{419,356,290,256}, new ushort[]{466,330,335,231}, // arena, blacksmith, store, pharmacist
            new ushort[]{518,356,382,254} }; // jail

        // Portals of n-newplain.DMap in their order 0, 1, 2, 4, 5, 6 and where the original sends from there.
        internal static readonly ushort[][] Portals = {
            new ushort[]{273,287,1004,51,70}, new ushort[]{254,287,1006,37,31}, new ushort[]{811,523,1011,11,376},
            new ushort[]{528,328,1015,1010,710}, new ushort[]{523,811,1020,381,21}, new ushort[]{67,350,1000,971,666} };

        // monster, middle of its places in the original database, hunting zone of the client
        private static readonly int[][] Zones = {
            new[]{1,473,447,347,400}, new[]{21,473,447,347,400}, new[]{2,620,500,380,484}, new[]{22,620,500,380,484},
            new[]{3,515,745,438,610}, new[]{23,515,745,438,610}, new[]{3587,515,745,438,610}, new[]{4,295,605,568,569}, new[]{24,295,605,568,569},
            new[]{5,125,410,75,275}, new[]{25,125,410,75,275}, new[]{64,125,410,75,275} };

        // The quest places in the north west and south of Bird Island are under water on the new map. The shopkeepers of its
        // city keep the places the client names, some of them behind a counter.
        private static readonly uint[] InWater = { 4569, 4575, 4576, 4577, 4579, 4587, 4588, 4589, 4590, 4591, 4706 };
        private static readonly List<int[]> onLand = new List<int[]>();
        internal static void PlaceNpc(uint uid, uint map, ref ushort x, ref ushort y)
        {
            if (!Active) return;
            if (map == 1015 && Array.IndexOf(InWater, uid) >= 0) { Nearest(map, ref x, ref y, 60, onLand); onLand.Add(new int[]{x, y}); }
            if (map != MapId) return;
            foreach (var n in Npcs) if (n[0] == uid && n[1] == x && n[2] == y) { x = n[3]; y = n[4]; return; }
            foreach (var n in MoreNpcs) if (n[0] == uid && n[1] == x && n[2] == y) { x = (ushort)n[3]; y = (ushort)n[4]; return; }
        }
        // Training Ground is one long field on this client, with the highest level in the north west. The stakes keep their
        // kind; the places are those of cq_dynanpc in Canyon 6090, which uses the same map: 7 kinds with 16 stakes, 14 with
        // 19 and the last with two rows of 19, magic stakes ten steps beside. Returns false when a row is full.
        private static readonly Dictionary<ushort, int> stakes = new Dictionary<ushort, int>();
        internal static bool PlaceStake(uint map, ushort mesh, ref ushort x, ref ushort y)
        {
            if (!Active || map != 1039) return true;
            bool magic = (mesh - 437) % 30 == 0; int kind, side = magic ? 10 : 0;
            if (mesh == 1507 || mesh == 1527) { kind = 21; side = mesh == 1527 ? 10 : 0; }
            else if (mesh >= 427 && mesh <= 1037 && (magic || (mesh - 427) % 30 == 0)) kind = (mesh - (magic ? 437 : 427)) / 30;
            else return true;
            int number; stakes.TryGetValue(mesh, out number); stakes[mesh] = number + 1;
            int row = kind < 7 ? 16 : 19;
            if (number >= (kind == 21 ? 2 * row : row)) return false;
            int startX = kind < 7 ? 472 - 20 * kind : 320 - 20 * (kind - 7), startY = kind < 7 ? 522 - 20 * kind : 394 - 20 * (kind - 7);
            if (kind == 21 && number >= row) { startX -= 20; startY -= 20; number -= row; }
            x = (ushort)(startX - side + 4 * number); y = (ushort)(startY - side - 4 * number);
            return true;
        }
        internal static void Arrive(uint map, ref ushort x, ref ushort y)
        {
            if (!Active || map != MapId) return;
            foreach (var a in Arrivals) if (a[0] == x && a[1] == y) { x = a[2]; y = a[3]; return; }
        }
        internal static void PlaceSpawn(uint monster, uint map, ref ushort x, ref ushort y)
        {
            if (!Active) return;
            if (map != MapId)
            {
                // The bandits of Bird Island (55 and 79) live elsewhere on the new map: MapDestination.dat 1015-5-3.
                if (map == 1015 && (monster == 55 || monster == 79)) { x = (ushort)(345 + (x - 487) / 2); y = (ushort)(263 + (y - 500) / 2); }
                if (Kernel.NativeMaps.Contains(map)) Nearest(map, ref x, ref y, 60);
                return;
            }
            int nx = x - 130, ny = y - 100; // guards keep their distance to the centre
            if (x == 229 && y == 200) { nx = 522; ny = 333; } // the two at the portal to Bird Island
            else if (x == 224 && y == 192) { nx = 533; ny = 322; }
            else foreach (var z in Zones)
                if (z[0] == monster) { nx = z[3] + (x - z[1]) / 2; ny = z[4] + (y - z[2]) / 2; break; }
            for (int d = 0; d <= 15; d++)
                for (int a = nx - d; a <= nx + d; a++)
                    for (int b = ny - d; b <= ny + d; b++)
                        if (Math.Max(Math.Abs(a - nx), Math.Abs(b - ny)) == d && Free(a, b)) { x = (ushort)a; y = (ushort)b; return; }
        }
        internal static bool Free(int x, int y) { return Free(MapId, x, y); }
        internal static bool Free(uint id, int x, int y)
        {
            var map = Kernel.DmapHandler.Maps[(int)id];
            return x >= 0 && y >= 0 && x < map.Width && y < map.Height && map.Check(x, y);
        }
        // The nearest free tile, three steps from the ones already taken; nothing changes when none is found.
        internal static void Nearest(uint map, ref ushort x, ref ushort y, int far, List<int[]> taken = null)
        {
            for (int d = 0; d <= far; d++)
                for (int a = x - d; a <= x + d; a++)
                    for (int b = y - d; b <= y + d; b++)
                        if (Math.Max(Math.Abs(a - x), Math.Abs(b - y)) == d && Free(map, a, b) && (taken == null || taken.All(t => Math.Max(Math.Abs(t[0] - a), Math.Abs(t[1] - b)) > 2)))
                        { x = (ushort)a; y = (ushort)b; return; }
        }
    }

    // The one rule for the way out of the Market, the Training Ground, an event and a login on a map that is not saved.
    // It leads to the start point of the place before, or to Twin City when that place cannot be a way back.
    internal static class WayBack
    {
        private static bool Saved(uint map)
        {
            Structures.MapStatus info;
            return Kernel.CQMAP.TryGetValue(map, out info) && !info.ContainsFlag(Albetros.Core.Enum.MapTypeFlags.RecordDisable);
        }
        // Not an event, arena, Guild War or jail (6001 has no prison flag in cq_map), and a start point on free ground.
        private static bool Start(uint map, out ushort x, out ushort y)
        {
            x = y = 0;
            if (!Saved(map) || map == 6001 || Kernel.FreePk.Contains(map) || Handler.NativeMeetMapClosed(map) ||
                map > int.MaxValue || !Kernel.DmapHandler.Maps.ContainsKey((int)map)) return false;
            var info = Kernel.CQMAP[map];
            if (info.StartX == 0 || info.StartY == 0) return false;
            x = info.StartX; y = info.StartY;
            NewTwinCity.Nearest(map, ref x, ref y, 10); // the start points are older than the maps of the client
            return NewTwinCity.Free(map, x, y);
        }
        // JL1: who entered the Training Ground from the jail is still a prisoner there; PreviousMap keeps the jail he came from.
        internal const uint TrainingGround = 1039, Warden = 42;
        // JL4: 1039 is record-disabled, so Next never stores it as an ordinary return city.
        // On 6000 and in training it marks a sentence. Plain 6000 in training is a visitor's return.
        internal const uint Sentence = TrainingGround;
        internal static bool Held(uint map, uint previous, int points)
        {
            if (map == 6001 || map == TrainingGround && previous == 6001) return true;
            return (map == 6000 || map == TrainingGround && (previous == Sentence || previous == 6000)) &&
                (points >= 100 || previous == Sentence && points >= 30);
        }
        internal const string JailRefusal = "You are in jail. Only the Warden can let you out.";
        internal static bool Jail(uint map) { return map == 6000 || map == 6001; }
        internal static bool Prisoner(uint map, uint previous) { return Jail(map) || map == TrainingGround && (Jail(previous) || previous == Sentence); }
        // Between the jail and the Training Ground, and inside each of them. Everything else is up to the Warden or a GM.
        internal static bool MayGo(uint map, uint previous, uint to)
        {
            return !Prisoner(map, previous) || to == map || (Jail(map) ? to == TrainingGround : to == (previous == Sentence ? 6000u : previous));
        }
        // The way out of a map: for a prisoner the start point of his jail, for everybody else the rule of Find.
        internal static uint Out(uint map, uint previous, out ushort x, out ushort y)
        {
            uint jail = Jail(map) ? map : previous == Sentence ? 6000u : previous;
            Structures.MapStatus info;
            if (!Prisoner(map, previous)) return Find(previous, out x, out y);
            if (Kernel.CQMAP.TryGetValue(jail, out info) && Kernel.DmapHandler.Maps.ContainsKey((int)jail))
            {
                x = info.StartX; y = info.StartY;
                NewTwinCity.Nearest(jail, ref x, ref y, 10);
                if (NewTwinCity.Free(jail, x, y)) return jail;
            }
            x = y = 0;
            return 0; // No safe cell. Never use the ordinary city fallback for a prisoner.
        }
        internal static uint Find(uint previous, out ushort x, out ushort y)
        {
            if (Start(previous, out x, out y)) return previous;
            x = 430; y = 378; NewTwinCity.Arrive(NewTwinCity.MapId, ref x, ref y);
            return NewTwinCity.MapId;
        }
        // What is kept as PreviousMap on the way from one map to another; from is 0 in an own copy of a map.
        internal static uint Next(uint previous, uint from, uint to, int points)
        {
            ushort x, y;
            bool sentenced = (from == 6000 || from == TrainingGround && previous != 6001) && Held(from, previous, points);
            if (to == 6000 && (points >= 100 || sentenced)) return Sentence;
            if (to == TrainingGround && sentenced) return Sentence;
            if (to == TrainingGround && Jail(from)) return from;
            if (to == TrainingGround && from == to && previous == Sentence) return 6000;
            if (to == TrainingGround && from == to && Jail(previous)) return previous;
            return Find(Saved(to) ? to : Saved(from) ? from : previous, out x, out y);
        }
    }

   public class Portal
    {
       // The server decides from its own position of the player; the request only says that a portal was entered.
       internal static bool FindNearby(uint map, ushort x, ushort y, out ushort portalX, out ushort portalY)
       { return FindWithin(map, x, y, 2, out portalX, out portalY); }

       // PT2: GameMap.dat selects island.7z (only portal 0), not the adjacent island.DMap.
       // Keep PortalExit28 of Albetros and translate its arrival through NewTwinCity.Arrive.
       private static readonly ushort[][] IslandPortals = { new ushort[]{1014,706,1002,232,190} };
       private static ushort[][] ClientPortals(uint map)
       {
           if (!NewTwinCity.Active) return null;
           if (map == 1015) return IslandPortals;
           // NewGeneration icecrypt portal indices, Fox cq_passway 711-716, 746, 765 and cq_portal.
           switch (map)
           {
               // Fox's floor II landing is 85 tiles inside a wall. Use its 5987 return gate.
               case 1762: return new[]{new ushort[]{290,63,1927,287,226}, new ushort[]{334,358,1000,499,650}};
               case 1927: return new[]{new ushort[]{287,226,1762,636,380}, new ushort[]{386,633,1999,410,484}};
               case 1999: return new[]{new ushort[]{327,94,2054,530,431}, new ushort[]{642,337,1927,636,380}};
               // Fox passway 729 returns to III via cq_portal 920. The sole icecrypt-lev4
               // gate is index 1 on 5987 (0 in Fox). Entry to V is a separate Guardian service.
               case 2054: return new[]{new ushort[]{240,75,1999,410,484}};
               case 2055: return new[]{new ushort[]{138,220,2055,500,509}}; // UNVERIFIED Fox same-floor destination.
               case 2056: return new[]{new ushort[]{360,650,2055,500,509}};
           }
           return map == NewTwinCity.MapId ? NewTwinCity.Portals : null;
       }

       // The original (PacketHandler 2662) allows five tiles to the portal.
       internal const int Reach = 5;
       internal static bool FindRequested(uint map, ushort x, ushort y, ushort namedX, ushort namedY, out ushort portalX, out ushort portalY)
       {
           if (namedX == 0 && namedY == 0)
               return FindWithin(map, x, y, Reach, out portalX, out portalY);
           return FindWithin(map, namedX, namedY, 0, out portalX, out portalY) &&
               Math.Max(Math.Abs(portalX - x), Math.Abs(portalY - y)) <= Reach;
       }

       private static bool FindWithin(uint map, ushort x, ushort y, int far, out ushort portalX, out ushort portalY)
       {
           portalX = portalY = 0;
           int best = int.MaxValue;
           var portals = ClientPortals(map);
           if (portals != null)
           {
               foreach (var p in portals)
               {
                   int away = Math.Max(Math.Abs(p[0] - x), Math.Abs(p[1] - y));
                   if (away <= far && away < best) { best = away; portalX = p[0]; portalY = p[1]; }
               }
               return best <= far;
           }
           string section = map.ToString();
           short count = Kernel.Portals.ReadInt16(section, "Count", 0);
           for (short i = 0; i < count; i++)
           {
               string[] enter = Kernel.Portals.ReadString(section, "PortalEnter" + i, "", 20).Split(' ');
               ushort px, py;
               if (enter.Length != 3 || enter[0] != section || !ushort.TryParse(enter[1], out px) || !ushort.TryParse(enter[2], out py)) continue;
               int distance = Math.Max(Math.Abs(px - x), Math.Abs(py - y));
               if (distance > far || distance >= best) continue;
               best = distance; portalX = px; portalY = py;
           }
           return best <= far;
       }

       public static bool FindPortal(uint MapID, ushort X, ushort Y, out uint DestMapID, out ushort DestX, out ushort DestY)
       {
           DestMapID = DestX = DestY = 0;
           var portals = ClientPortals(MapID);
           if (portals != null)
           {
               foreach (var p in portals)
                   if (p[0] == X && p[1] == Y)
                   {
                       DestMapID = p[2]; DestX = p[3]; DestY = p[4];
                       if (MapID != 1015 && MapID != NewTwinCity.MapId)
                       {
                           if (!Kernel.DmapHandler.Maps.ContainsKey((int)DestMapID)) return false;
                           NewTwinCity.Nearest(DestMapID, ref DestX, ref DestY, 60,
                               MapID == 1762 && DestMapID == 1927 ? new System.Collections.Generic.List<int[]> { new int[]{287,226} } : null);
                           return NewTwinCity.Free(DestMapID, DestX, DestY);
                       }
                       NewTwinCity.Arrive(DestMapID, ref DestX, ref DestY);
                       return true;
                   }
               return false;
           }
           try
           {
               string strMapID = MapID.ToString();
               string query = strMapID + " " + X.ToString() + " " + Y.ToString();
               short count = Kernel.Portals.ReadInt16(strMapID, "Count", 0);
               for (short i = 0; i < count; i++)
               {
                   string chk_query = Kernel.Portals.ReadString(strMapID, "PortalEnter" + i.ToString(), "", 20);
                   if (chk_query == query)
                   {
                       string[] exit = Kernel.Portals.ReadString(strMapID, "PortalExit" + i.ToString(), "", 20).Split(' ');
                       DestMapID = ushort.Parse(exit[0]);
                       DestX = ushort.Parse(exit[1]);
                       DestY = ushort.Parse(exit[2]);
                       // Before the caller checks the tile: two of the old places are outside the new map.
                       NewTwinCity.Arrive(DestMapID, ref DestX, ref DestY);
                       return true;
                   }
               }
           }
           catch (IndexOutOfRangeException)
           {
           }
           return false;
       }
    }
}
