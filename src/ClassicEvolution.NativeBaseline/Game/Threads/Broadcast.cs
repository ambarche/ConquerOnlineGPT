using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.IO;
using System.Windows.Forms;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Threads
{
  public class Broadcast
    {
      public void Run()
      {
          DateTime nbc = DateTime.Now;
          while (true)
          {
                if (!Kernel.TryEnterWorldActivity()) break;
              try
              {
                  //Process next Broadcast!
                  if(Kernel.Broadcasts.Count > 0)
                      if (DateTime.Now > nbc)
                      {
                          Kernel.SendToServer(Kernel.Broadcasts[0]);
                          Kernel.Broadcasts.RemoveAt(0);
                          nbc = DateTime.Now.AddMinutes(1);
                      }

                  if (DateTime.Now.Minute % 15 == 0 && DateTime.Now.Second < 2)
                  {
                      DisplaySystemMsg();
                  }
              }

              catch { }
              finally { Kernel.ExitWorldActivity(); }
              Thread.Sleep(2000);
          }
      }
      public static void DisplaySystemMsg()
      {
          try
          {
              if (Kernel.Clients.Count > 0)
              {
                  lock (Kernel.Clients)
                  {
                      foreach (var user in Kernel.Clients.Values)
                      {
                          user.SendMessage("SYSTEM", "ALLUSERS", Kernel.AnnouncementMessage[Kernel.RandomNext(Kernel.AnnouncementMessage.Count)]. Text, 0xffffff, Core.Enum.ChatType.Service);
                      }
                  }
              }
          }
          catch { }
      }
    }
}
