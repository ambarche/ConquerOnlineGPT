using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Enum;
using Albetros.Game.Packet;

namespace Albetros.Game
{
   public static class SkillTournament
    {
       public static IList<Player> Waiting = new List<Player>();
       public static bool Running;

       private static void SendToWaiting(byte[] buffer)
       {
           foreach (var user in Waiting)           
               if (user != null)               
                   user.Send(buffer.UnsafeClone());  
       }

       private static void SendToWaiting(string message,  ChatType type = ChatType.Center)
       {
           SendToWaiting(new TalkPacket("[SkillTournament]", "ALLUSERS", message, string.Empty, 0xffffffu, type));
       }

       public static bool AddUser(Player user)
       {
           try
           {
               if (Waiting.Contains(user))
                   return false;
               Waiting.Add(user);
               user.Tournament = TournamentType.SkillSignup;
               user.SendMessage("[SkillTournament]", user.Name, "You have been added to the waiting list. Please wait for the round to start!", uint.MaxValue, ChatType.Center);
           }
           catch (Exception ex) { Console.WriteLine(ex); return false; }
           return true;
       }

       public static void StartEvent()
       {
           //Invite all valid players to join event.
       }

       public static void StartRound()
       {
           //Sort players into rounds or pull winner.
       }

       public static void EndMatch(Player Winner)
       {
           //Single instance ends
       }

       public static void EndRound()
       {
           //Entire round ends, get ready to start next round!
       }
    }
}
