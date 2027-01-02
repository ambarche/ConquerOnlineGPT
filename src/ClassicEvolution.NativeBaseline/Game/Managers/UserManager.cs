using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;
using Albetros.Game.Packet;

namespace Albetros.Game.Managers
{
    public static class UserManager
    {
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<uint, Player> _userList;

        static UserManager()
        {
            _userList = new System.Collections.Concurrent.ConcurrentDictionary<uint, Player>();
        }

        public static bool LoginUser(Player user)
        {
            if (user == null || !user.CanAcceptSessionInput()) return false;

            bool added;
            if (!Kernel.SessionLifecycle.TryRegisterPublished(user.UID, user, _userList, out added))
                return false;
            if (!added) return true; // Same owner: do not send duplicate notifications.

            // send the login packets here!

            user.SendPatchNotes();

            Kernel.SendIrcMessage("#HellmouthRevival", "{0} has logged into the server!", user.Name);

            return true;
        }

        public static bool LogoutUser(Player user, bool offline = true)
        {
            if (user != null && Player.RemoveOwnedSession(_userList, user.UID, user)) { if (offline)
                {
                    // D30-FRIENDS: inside the gate, so that no "off line" follows the message of a break.
                    lock (Player.FriendGate) foreach (var friend in user.FriendSnapshot())
                    {
                        if (friend != null)
                        {
                            var friendClient = GetUser(friend.FriendId);

                            if (friendClient != null)
                            {
                                friendClient.Send(FriendPacket.Create(FriendAction.Offline, user.UID, user.Name, false));
                            }
                        }
                    }
                }
            }

            return true;
        }

        public static Player GetUser(uint id)
        {
            if (id == 0) return null;
            Player user; return _userList.TryGetValue(id, out user) ? user : null;
        }

        public static Player GetUser(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;

            return _userList.Values.FirstOrDefault(user => user.Name == name);
        }

        public static IEnumerable<Player> Select()
        {
            return _userList.Values;
        }

        public static IEnumerable<Player> Select(Func<Player, bool> predicate)
        {
            return _userList.Values.Where(predicate);
        }

        public static void BroadcastMsg(byte[] buffer, Player excludeSender = null)
        {
            if (buffer == null || buffer.Length == 0) return;

            foreach (var user in _userList.Values)
            {
                if (excludeSender == null || excludeSender.UID != user.UID)
                {
                    user.Send(buffer.UnsafeClone());
                }
            }
        }

        public static void BroadcastMsg(string message, Player excludeSender = null, uint color = 0x00ffffffu, ChatType type = ChatType.Talk)
        {
            if (string.IsNullOrEmpty(message)) return;

            BroadcastMsg(new TalkPacket("SYSTEM", "ALLUSERS", message, string.Empty, color, type));
        }

        public static void BroadcastMapMsg(uint mapId, byte[] buffer, Player excludeSender = null)
        {
            if (buffer == null || buffer.Length == 0) return;

            foreach (var user in _userList.Values)
            {
                if (user.Map != null && user.Map.ID == mapId && (excludeSender == null || excludeSender.UID != user.UID))
                {
                    user.Send(buffer.UnsafeClone());
                }
            }
        }
    }
}
