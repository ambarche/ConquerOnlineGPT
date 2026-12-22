using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Handlers
{
   public class Portal
    {
       // The server decides from its own position of the player; the request only says that a portal was entered.
       internal static bool FindNearby(uint map, ushort x, ushort y, out ushort portalX, out ushort portalY)
       {
           portalX = portalY = 0;
           int best = int.MaxValue;
           string section = map.ToString();
           short count = Kernel.Portals.ReadInt16(section, "Count", 0);
           for (short i = 0; i < count; i++)
           {
               string[] enter = Kernel.Portals.ReadString(section, "PortalEnter" + i, "", 20).Split(' ');
               ushort px, py;
               if (enter.Length != 3 || enter[0] != section || !ushort.TryParse(enter[1], out px) || !ushort.TryParse(enter[2], out py)) continue;
               int distance = Math.Max(Math.Abs(px - x), Math.Abs(py - y));
               if (distance > 2 || distance >= best) continue;
               best = distance; portalX = px; portalY = py;
           }
           return best <= 2;
       }

       public static bool FindPortal(uint MapID, ushort X, ushort Y, out uint DestMapID, out ushort DestX, out ushort DestY)
       {
           DestMapID = DestX = DestY = 0;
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
