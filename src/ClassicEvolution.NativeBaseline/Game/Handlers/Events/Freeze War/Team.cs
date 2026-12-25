using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Util;
using Albetros.Core.Enum;

namespace Albetros.Game.Handlers.Events.Freeze_War
{
    
    public class Team: ITeam
    {
        public override string ToString()
        {
            try
            {
                return TeamName.ToString();
            }
            catch { return "NONE"; }
        }
        public bool AllFrozen()
        {
            try
            {
                if (Members.Count == 0)
                    return true;
                foreach (Player p in Members.ToArray())
                    if (!p.Client.Connected)
                        Members.Remove(p);
                foreach (Player p in Members)
                    if (!p.ContainsFlag1(Effect1.IceBlock))
                        return false;
                return true;
            }
            catch { return false; }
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
        public List<Player> Members { get; set; }
        public GenericActionList<DelayedActionType> DelayedActions { get; set; }
        public TeamType TeamName { get; set; }
        public IEvent Owner { get; set; }
        public Point StartLoc;
        public Team(TeamType name, IEvent handler, Point start)
        {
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
            role.Tournament = TournamentType.FreezeTourny;
            role.SetDisguiseGarment(GetDisguiseType());
            role.ChangeMap((ushort)StartLoc.X, (ushort)StartLoc.Y, (ushort)(Owner as Handler).Map.MapID);            
        }
        public void Win()
        {
            Owner.EndEvent(this);
        }
        public void Destroy()
        {
            if (!Kernel.AutomaticEventSettlementQualified) Console.WriteLine("FREEZE_PARTICIPATION_REWARD_WITHHELD_UNQUALIFIED");
            foreach (Player p in Members.ToArray())
            {
                Player.CleanupStep("event_colour", () => p.RemoveFlag1(Effect1.BlueName));
                Player.CleanupStep("freeze_thaw", () => p.RemoveFlag1(Effect1.IceBlock));
                Player.CleanupStep("event_garment", () => p.SetDisguiseGarment(0));
                Player.CleanupStep("event_return", p.LeaveEvent);
                if (Kernel.AutomaticEventSettlementQualified)
                    Player.CleanupStep("freeze_reward", () => p.GainExpBall(300, true));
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
       
    }
}
