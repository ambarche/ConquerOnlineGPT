using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Util;
using Albetros.Core.Enum;

namespace Albetros.Game.Handlers.Events
{
    public interface IEvent
    {
         GenericActionList<DelayedActionType> DelayedActions { get; set; }
         List<Player> AllUsers { get;  }
         void StartEvent();
         void EndEvent(ITeam winner);
         void Destroy();
         bool WinConditions(ITeam team);
    }
}
