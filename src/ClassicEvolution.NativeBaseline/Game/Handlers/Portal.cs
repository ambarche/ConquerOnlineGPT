using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Handlers
{
   public class Portal
    {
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
