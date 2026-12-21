using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace Albetros.Game.Threads
{
    public class StaminaXPThread
    {
        private byte XpLoops = 0;
        public void Run()
        {
            while (true)
            {
                if (!Kernel.TryEnterWorldActivity()) break;
                try
                {
                    if (Kernel.Clients.Count > 0)
                    {
                        foreach (Player role in Kernel.Clients.Values)
                        {
                            if (role.Alive)
                            {
                                if (XpLoops > 5)
                                {
                                    role.UpXP();
                                    XpLoops = 0;
                                }
                                XpLoops++;
                                role.UpStam();
                            }
                        }
                    }
                }
                catch { }
                finally { Kernel.ExitWorldActivity(); }
                Thread.Sleep(500);
            }
        }
    }
}
