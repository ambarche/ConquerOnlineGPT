using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Util;
using Albetros.Core.Enum;

namespace Albetros.Game.Handlers.Events.TDM
{
    public class Team : ITeam
    {
        public List<Player> Members { get; set; }
        public GenericActionList<DelayedActionType> DelayedActions { get; set; }
        public TeamType TeamName { get; set; }
        public IEvent Owner { get; set; }
        public Point StartLoc;
        public int Score;
        public Team(TeamType name, IEvent handler, Point start)
        {
            Score = 0;
            Members = new List<Player>();
            DelayedActions = new GenericActionList<DelayedActionType>();
            TeamName = name;
            Owner = handler;
            StartLoc = start;
        }
        public void AddPlayer(Player role)
        {
            role.Event = Owner;
            Members.Add(role);
            role.EventTeam = this;
            role.Tournament = TournamentType.TeamDeathmatch;
            role.SetDisguiseGarment(GetDisguiseType());
            role.ChangeMap((ushort)StartLoc.X, (ushort)StartLoc.Y, (ushort)(Owner as Handler).Map.MapID);
        }
        public void MemberChange(Player role)
        {
            role.Event = Owner;
            Members.Add(role);
            role.EventTeam = this;
            role.Tournament = TournamentType.TeamDeathmatch;
            role.SetDisguiseGarment(GetDisguiseType());
        }
        public void Win()
        {
            Owner.EndEvent(this);
        }
        public void Destroy()
        {
            if (Members.Count > 0)
                foreach (Player p in Members)
                {
                    p.RemoveFlag1(Effect1.BlueName);
                    p.SetDisguiseGarment(0);
                    if (p.Alive)
                        p.Health = p.MaxHealth;

                    //p.ChangeMap(439, 383, 1002);
                    p.ChangeMap(p.PreviousX, p.PreviousY, p.PreviousMapUSEINTOURNIES);

                    p.Event = null;
                    p.EventTeam = null;
                    p.Tournament = TournamentType.None;
                }
            var ow = Owner as Handler;
            if (ow.Red == this)
            {
                ow.Red = null;
            }
            else if (ow.Blue == this)
            {
                ow.Blue = null;
            }
            else if (ow.White == this)
            {
                ow.White = null;
            }
            else if (ow.Black == this)
            {
                ow.Black = null;
            }
            Members = null;
            DelayedActions = null;
        }
        public override string ToString()
        {
            try
            {
                return TeamName.ToString();
            }
            catch { return "NONE"; }
        }
        public uint GetDisguiseType()
        {
            switch (TeamName)
            {
                case TeamType.Red:
                    return 181625;
                case TeamType.Blue:
                    return 181825;
                case TeamType.White:
                    return 181325;
                case TeamType.Black:
                    return 181525;
            }
            return 0;
        }
             
    }
}
