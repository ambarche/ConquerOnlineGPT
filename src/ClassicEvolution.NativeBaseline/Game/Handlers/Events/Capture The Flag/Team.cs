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
            Flag.Health = Flag.MaxHealth;
            CTF.Map.Insert(Flag);
        }
        public void Capture(Player user)
        {
           try{ switch (user.CaptureFlagOwner)
            {
                case TeamType.Blue:
                    CTF.Blue.ReturnFlag();
                    break;
                case TeamType.Red:
                    CTF.Red.ReturnFlag();
                    break;
                case TeamType.White:
                    CTF.White.ReturnFlag();
                    break;
                case TeamType.Black:
                    CTF.Black.ReturnFlag();
                    break;

            }
            user.RemoveFlag2(Effect2.CaryingFlag);
            Score++;
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " scored for the " + TeamName + " team. Score: " + Score));
            if (Score >= CTF.ScoreLimit)
                CTF.Win(this);
           }
           catch { }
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
