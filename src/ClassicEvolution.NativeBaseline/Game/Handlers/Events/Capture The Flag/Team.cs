using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Util;
using Albetros.Core.Enum;

namespace Albetros.Game.Capture_The_Flag
{
    public enum TeamType
    {
        Red,
        Blue,
        White,
        Black,
        NONE
    }
    public class Team
    {
        public TeamType TeamName;
        private Handler CTF;
        public GenericActionList<DelayedActionType> DelayedActions;
        public Team(TeamType us, Point FlagLocation, uint FlagUID, Handler owner)
        {
            DelayedActions = new GenericActionList<DelayedActionType>();
            TeamName = us;
            Flag = new SOB
            {
                Name = TeamName.ToString() + "Flag",
                UID = FlagUID,
                Location = FlagLocation,
                MaxHP = 5000,
                Health = 5000,
                Mesh = 8684,
                Flag = 21,
            };
            GroundFlag = new SOB
            {
                Name = TeamName.ToString() + "Flag",
                UID = FlagUID + 10,
                Location = FlagLocation,
                MaxHP = 20000,
                Health = 20000,
                Mesh = 8910,
                Flag = 21,
            };
            CTF = owner;
            CTF.Map.Insert(Flag);
            Members = new List<Player>();
            Score = 0;
        }
        public void ReturnFlag()
        {
            lock (CTF.Settlement)
            {
                if (CTF.Ended || Kernel.CaptureTheFlag != CTF) return;
                Flag.Health = Flag.MaxHealth;
                CTF.Map.Insert(Flag);
            }
        }

        private Team FlagSource(Player user)
        {
            switch (user.CaptureFlagOwner)
            {
                case TeamType.Blue: return CTF.Blue;
                case TeamType.Red: return CTF.Red;
                case TeamType.White: return CTF.White;
                case TeamType.Black: return CTF.Black;
                default: return null;
            }
        }

        internal void Leave(Player user)
        {
            lock (CTF.Settlement)
            {
                if (user.CtfTeam != this) return;
                try
                {
                    if (user.MapID == 2060 && user.ContainsFlag2(Effect2.CaryingFlag))
                    {
                        var source = FlagSource(user);
                        if (source != null) source.ReturnFlag();
                    }
                }
                finally
                {
                    Handler.ReleaseMember(this, user);
                    Members.Remove(user);
                }
            }
        }

        internal bool TryDrop(Player user)
        {
            // Finish also takes Settlement before the player's persistence lock.
            lock (CTF.Settlement)
            {
                if (CTF.Ended || Kernel.CaptureTheFlag != CTF || CTF.Map == null ||
                    user.Map != CTF.Map || user.MapID != 2060 || user.CtfTeam != this ||
                    !Members.Contains(user) || !user.ContainsFlag2(Effect2.CaryingFlag)) return false;
                var source = FlagSource(user);
                if (source == null || source == this) return false;
                var drop = source.GroundFlag;
                if (CTF.Map.Objects.Contains(drop)) return false;
                Func<bool> place = () =>
                {
                    drop.X = user.X;
                    drop.Y = user.Y;
                    drop.Health = drop.MaxHealth;
                    if (!CTF.Map.Insert(drop)) return false;
                    user.CaptureFlagOwner = TeamType.NONE;
                    user.RemoveFlag2(Effect2.CaryingFlag);
                    return true;
                };
                return user.UsesNative5987Game ? user.SaveNativeGmChange(place) : place();
            }
        }

        public void Capture(Player user)
        {
            lock (CTF.Settlement)
            {
                if (CTF.Ended || Kernel.CaptureTheFlag != CTF || user.CtfTeam != this ||
                    !Members.Contains(user) || !user.ContainsFlag2(Effect2.CaryingFlag)) return;
                var source = FlagSource(user);
                if (source == null || source == this) return;
                source.ReturnFlag();
                user.CaptureFlagOwner = TeamType.NONE;
                user.RemoveFlag2(Effect2.CaryingFlag);
                Score++;
                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " scored for the " + TeamName + " team. Score: " + Score));
                if (Score >= CTF.ScoreLimit) CTF.Finish(this);
            }
        }
        public SOB GroundFlag;
        public SOB Flag;
        public bool FlagAtBase
        {
            get { return Flag.Alive; } 
           
        }
        public IList<Player> Members;
        public int Score;
    }
}
