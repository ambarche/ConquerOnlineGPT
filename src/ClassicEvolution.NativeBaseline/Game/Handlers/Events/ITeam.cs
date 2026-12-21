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
    public enum TeamType
    {
        Red,
        Blue,
        White,
        Black,
        NONE
    }
    public interface ITeam
    {
        IEvent Owner { get; set; }
        TeamType TeamName { get; set; }
        GenericActionList<DelayedActionType> DelayedActions { get; set; }
        List<Player> Members { get; set; }
        void AddPlayer(Player role);
        void Win();
        void Destroy();
        uint GetDisguiseType();
    }
}
