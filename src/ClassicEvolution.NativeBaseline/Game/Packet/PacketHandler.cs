using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Albetros.Core;
using Albetros.Core.Database;
using Albetros.Core.Enum;
using Albetros.Game.Managers;
using Albetros.Game.Packet;
using Albetros.Core.Space;
using System.Windows.Forms;
using System.IO;

namespace Albetros.Game
{
    public class PacketHandler
    {
        public static List<uint> New_Role = new List<uint>();
        public Player user;
        // 0 none, 1 the client may create a character, 2 creating, 3 created: the client logs in again on this connection
        private int characterCreationState;
        private int worldInitializationStarted;
        private int nativeCompletionStage;
        private readonly object skillLoginGate = new object();
        private bool skillsLoaded, skillsSent;

        // Action 75 needs the saved skills for gear rules. Keep spell packets on 76 in either order.
        private bool NativeLoginSkills(bool send)
        {
            lock (skillLoginGate)
            {
                if (!skillsLoaded)
                {
                    if (!Database.PullSkills(user, false)) return false;
                    skillsLoaded = true;
                }
                if (send && !skillsSent)
                {
                    foreach (var skill in user.Skills.Values.ToArray()) user.Send(SendSpell.Create(skill));
                    skillsSent = true;
                }
                return true;
            }
        }

        internal static byte[] SecondLoginReply(bool displaced)
        {
            string text = displaced ?
                "Someone is already logged in with this account. If you think it is not you, please change the password. Log in again now." :
                "Please wait a few seconds and log in again.";
            return new TalkPacket("SYSTEM", "ALLUSERS", text, string.Empty, 0xffffff, ChatType.Entrance);
        }

        private void RejectSecondLogin(uint uid)
        {
            bool displaced = false;
            try
            {
                Kernel.TryRunExclusiveItemMutation(() =>
                {
                    Player old = Kernel.SessionLifecycle.ClaimSecondLogin(uid, user, System.Diagnostics.Stopwatch.GetTimestamp());
                    if (old == null) return;
                    try
                    {
                        if (old.Client.Connected)
                            old.Send(new TalkPacket("SYSTEM", "ALLUSERS",
                                "Your account has just logged in from another place. If that was not you, change your password.",
                                string.Empty, 0xffffff, ChatType.Register));
                    }
                    finally
                    {
                        old.Disconnect(old.FinishedLogin);
                        displaced = !old.Client.Connected;
                        if (displaced) Console.WriteLine("PLAY second_login uid={0} old=closed", uid);
                    }
                });
            }
            finally
            {
                // Native Send completes the ordered socket write before returning.
                try { user.Send(SecondLoginReply(displaced)); }
                finally { user.Client.Close(); }
            }
        }

        internal static bool AdvanceNativeCompletion(ref int stage, ushort action)
        {
            int expected = action == 97 ? 1 : action == 251 ? 2 : action == 132 ? 3 : -1;
            return expected > 0 && System.Threading.Interlocked.CompareExchange(ref stage, expected + 1, expected) == expected;
        }

        private void HandleNativeCompletion(byte[] frame)
        {
            ushort action;
            if (!NativeRegistered() || !user.FinishedLogin || user.Map == null ||
                !DataPacket.TryDecodeNativeCompletion(frame, user.UID, out action) ||
                !AdvanceNativeCompletion(ref nativeCompletionStage, action)) return;
            if (action == (ushort)DataAction.GetSynAttr)
            {
                // Native 97 returns before the legacy GetSynAttr case. Send the window
                // response even for an empty membership after a character switch.
                user.GuildAttribute.SendInfoToClient();
                var guild = GuildManager.GetGuild(user.GuildId);
                var master = guild == null ? null : guild.MasterGuild;
                if (master != null)
                {
                    master.SendInfoToClient(user);
                    user.SendGuildName(user.GuildId);
                }
                // The client ignores its own spawn. Replay even unchanged flags.
                GuildWar.Title(user);
                var status = UpdatePacket.Create(user.UID);
                status.AddUpdate(UpdateType.StatusEffect, user.StatusEffect1, user.StatusEffect2, user.StatusEffect3);
                user.Send(status);
            }
            // D31-CLANLOGIN. Native login consumes 97 above and never reaches the
            // legacy clan login. Refresh existing membership once the screen is ready.
            // Publish has no marriage reconciliation or database writes.
            if (action == 132)
            {
                user.RefreshGuildDisplay();
                if (Clans.Ready) Clans.Publish(user);
                user.ReplayTitle();
            }
            if (action != 132)
            {
                // Acknowledge only this authenticated session's observed stage.
                // No guild privileges, rewards, or client-supplied state are applied.
                user.Send(new DataPacket((DataAction)action) { Id = user.UID });
            }
            Console.WriteLine("NATIVE_LOGIN_COMPLETION action={0} stage={1}", action, nativeCompletionStage);
        }
        private int nativeChatRejectTraceCount;
        private int nativeChatTraceCount;

        // FLOWER1: the 5987 client wraps every line of a player with a flower rank in its sign (#64 to #67, Dynarank.ini),
        // so a command arrives as "#67/map 527 328 1762#67". The sign comes off once at each end, only before a "/".
        internal static string StripFlowerSign(string words)
        {
            if (words == null || words.Length < 4 || words[0] != '#' || words[1] != '6' || words[2] < '4' || words[2] > '7' || words[3] != '/')
                return words;
            string sign = words.Substring(0, 3), rest = words.Substring(3);
            if (rest.EndsWith(sign, StringComparison.Ordinal)) rest = rest.Substring(0, rest.Length - 3);
            return rest.TrimEnd();
        }
        private int nativeWhisperReplyTraceCount;
        private uint lastNativeWhisper;
        private bool nativeWhisperSeen;

        internal static string NativeWhisperReply(bool delivered, bool away, bool? exists)
        {
            if (delivered) return away ? "This player is currently away." : null;
            if (!exists.HasValue) return "Player status is temporarily unavailable.";
            return exists.Value ? "This player is offline." : "This character does not exist.";
        }

        internal static bool NativeWhisperNameAllowed(string name)
        {
            return !String.IsNullOrWhiteSpace(name) && name.Length <= 18;
        }

        internal static bool NativeWhisperIntervalAllowed(bool seen, uint now, uint last)
        {
            return !seen || unchecked(now - last) >= 1000;
        }

        private void SendNativeWhisperReply(string message)
        {
            if (message == null) return;
            // The lookup may finish after session shutdown has begun. Never fall back to legacy chat.
            bool sent = false;
            if (NativeRegistered() && user.FinishedLogin && user.CanAcceptSessionInput() &&
                user.Client != null && user.Client.Connected)
                sent = user.TrySendNativeWhisperSystemReply(new TalkPacket("SYSTEM", user.Name, message,
                    String.Empty, 0x00ff0000u, ChatType.System));
            if (System.Threading.Interlocked.Increment(ref nativeWhisperReplyTraceCount) <= 32)
                Console.WriteLine("NATIVE_WHISPER_REPLY result={0}", sent ? "transport_complete" : "not_completed");
        }

        // 5987 Cn_Res.ini STR_SUGGEST_BACEBOOK_BIND, emitted after the friend confirms.
        internal static bool FriendShareRequest(string words)
        {
            return words == "Bind your account to Facebook.";
        }

        private uint shareFriend, shareOpened, shareGuild;

        private static bool CanShareGuild(uint offered, uint current, GuildRank rank)
        {
            return offered != 0 && offered == current && rank >= GuildRank.HonorarySupervisor;
        }

        private static bool FriendShareRecipient(byte option, uint selected, uint uid)
        {
            return option == 233 || option == 234 || selected == uid;
        }

        private static bool TakeGuildApplication(Player applicant, uint recruiter)
        {
            return applicant.FetchApply(ApplyType.JoinGuild, recruiter);
        }

        private void SendGuildInvitation(Player target)
        {
            user.SetApply(ApplyType.InviteJoinGuild, target.UID);
            target.Send(GuildPacket.Create(GuildAction.InviteJoin, user.UID, 0));
        }
        private static readonly Dictionary<uint, DateTime> shareUntil = new Dictionary<uint, DateTime>();

        internal static bool ReserveFriendShare(uint uid, DateTime now)
        {
            lock (shareUntil)
            {
                DateTime until;
                if (shareUntil.TryGetValue(uid, out until) && now < until) return false;
                if (shareUntil.Count >= 1024)
                    foreach (var key in shareUntil.Where(p => p.Value <= now).Select(p => p.Key).ToArray())
                        shareUntil.Remove(key);
                shareUntil[uid] = now.AddSeconds(30);
                return true;
            }
        }

        private static void ReleaseFriendShare(uint uid, DateTime started)
        {
            lock (shareUntil)
            {
                DateTime until;
                if (shareUntil.TryGetValue(uid, out until) && until == started.AddSeconds(30))
                    shareUntil.Remove(uid);
            }
        }

        private void OpenFriendShare(string name)
        {
            lock (nativeNpcGate)
            {
                shareFriend = 0;
                for (int i = 0; i < user.GetFriendAmount(); i++)
                {
                    var friend = user.GetFriendByIndex(i);
                    if (friend == null || !String.Equals(friend.FriendName, name, StringComparison.OrdinalIgnoreCase)) continue;
                    nativeNpcOptions.Clear();
                    nativeNpcReady = false;
                    nativeDialogNpc = null;
                    user.LastNPC = 0;
                    user.Send(NpcReply.Create(255, DialogAction.Text, "Share by whisper with " + friend.FriendName +
                        " or all online friends. You can share once every 30 seconds."));
                    user.Send(NpcReply.Create(231, DialogAction.Link, "My location"));
                    user.Send(NpcReply.Create(232, DialogAction.Link, "My level and rank"));
                    user.Send(NpcReply.Create(233, DialogAction.Link, "Location to all friends"));
                    user.Send(NpcReply.Create(234, DialogAction.Link, "Level and rank to all"));
                    // Albetros SetApply holds one target. Never broadcast this invitation.
                    shareGuild = user.GuildId;
                    if (CanShareGuild(shareGuild, user.GuildId, user.GuildRank))
                        user.Send(NpcReply.Create(235, DialogAction.Link, "Invite friend to my guild"));
                    else shareGuild = 0;
                    user.Send(NpcReply.Create(255, DialogAction.Link, "Cancel"));
                    Handler.Finish(user);
                    shareOpened = Native.timeGetTime();
                    shareFriend = friend.FriendId;
                    return;
                }
                SendNativeWhisperReply("Select someone on your friend list to share.");
            }
        }

        private void AnswerFriendShare(byte option)
        {
            uint selected = shareFriend;
            shareFriend = 0;
            if (option < 231 || option > 235 || !NativeRegistered() || !user.FinishedLogin || !user.Alive ||
                unchecked(Native.timeGetTime() - shareOpened) >= 30000 || user.GetFriend(selected) == null)
            {
                SendNativeWhisperReply("Please open sharing again from your friend list.");
                return;
            }
            string words = option == 231 || option == 233
                ? "I am on map " + user.MapID + " at (" + user.X + ", " + user.Y + ")."
                : "Level " + user.Level + " | Nobility: " + user.Nobility;
            int sent = 0;
            bool reserved = false;
            DateTime started = default(DateTime);
            try
            {
                foreach (Player role in Kernel.Clients.Values)
                {
                    Player current;
                    if (role == null || role.UID == user.UID || !FriendShareRecipient(option, selected, role.UID) ||
                        !role.FinishedLogin || role.Client == null || !role.Client.Connected ||
                        !Kernel.Clients.TryGetValue(role.UID, out current) || !Object.ReferenceEquals(role, current) ||
                        user.GetFriend(role.UID) == null || role.GetFriend(user.UID) == null) continue;
                    if (option == 235)
                    {
                        var guild = user.Guild;
                        if (guild == null || guild.Id != shareGuild || !CanShareGuild(shareGuild, user.GuildId, user.GuildRank))
                        {
                            SendNativeWhisperReply("You cannot invite friends to that guild.");
                            return;
                        }
                        if (role.GuildId != 0 || !guild.CanJoin(role))
                        {
                            SendNativeWhisperReply("Your friend already has a guild or cannot join this guild.");
                            return;
                        }
                        words = "Join my guild, " + guild.Name + "!";
                    }
                    if (!reserved) started = DateTime.UtcNow;
                    if (!reserved && !ReserveFriendShare(user.UID, started))
                    {
                        SendNativeWhisperReply("You can share once every 30 seconds.");
                        return;
                    }
                    reserved = true;
                    if (option == 235 && TakeGuildApplication(role, user.UID))
                    {
                        if (role.GuildAttribute.JoinGuild(shareGuild))
                        {
                            sent++;
                            SendNativeWhisperReply(role.Name + " joined your guild.");
                        }
                        else SendNativeWhisperReply("Your friend could not join your guild.");
                        return;
                    }
                    var message = new TalkPacket(user.Name, role.Name, words, string.Empty, 0xffffffu, ChatType.Whisper);
                    message.SpeakerLookface = user.Mesh;
                    message.HearerLookface = role.Mesh;
                    if (role.UsesNative5987Game)
                    {
                        if (!role.TrySendNativeWhisperDelivery(message)) continue;
                    }
                    else role.Send(message);
                    sent++;
                    if (option == 235) SendGuildInvitation(role);
                    try { Database.LogChat(message); }
                    catch (Exception ex) { Kernel.WriteLine("Share chat log failure: {0}", Kernel.Failure(ex)); }
                }
            }
            finally
            {
                if (reserved && sent == 0) ReleaseFriendShare(user.UID, started);
            }
            SendNativeWhisperReply(sent == 0 ? "No online friend could receive this share." :
                "Friends reached: " + sent + ". " + words);
        }

        private void HandleNativeWhisper(TalkPacket received)
        {
            uint now = Native.timeGetTime();
            if (!NativeWhisperIntervalAllowed(nativeWhisperSeen, now, lastNativeWhisper)) return;
            nativeWhisperSeen = true;
            lastNativeWhisper = now;
            string name = received.Hearer;
            if (!NativeWhisperNameAllowed(name))
            {
                SendNativeWhisperReply(NativeWhisperReply(false, false, false));
                return;
            }

            foreach (Player role in Kernel.Clients.Values)
            {
                Player registered;
                if (role == null || !String.Equals(role.Name, name, StringComparison.OrdinalIgnoreCase) ||
                    !role.FinishedLogin || role.Client == null || !role.Client.Connected ||
                    !Kernel.Clients.TryGetValue(role.UID, out registered) || !Object.ReferenceEquals(role, registered))
                    continue;
                received.Hearer = role.Name;
                received.HearerLookface = role.Mesh;
                received.SpeakerLookface = user.Mesh;
                bool away = role.Away;
                if (role.UsesNative5987Game)
                {
                    if (!role.TrySendNativeWhisperDelivery(received))
                    {
                        SendNativeWhisperReply(NativeWhisperReply(false, false, null));
                        return;
                    }
                }
                else role.Send(received);
                try { Database.LogChat(received); }
                catch (Exception ex) { Kernel.WriteLine("Whisper chat log failure: {0}", Albetros.Game.Kernel.Failure(ex)); }
                SendNativeWhisperReply(NativeWhisperReply(true, away, true));
                return;
            }
            bool? exists = Database.NativeWhisperCharacterExists(name);
            Console.WriteLine("NATIVE_WHISPER_RESULT state={0}", !exists.HasValue ? "unavailable" : exists.Value ? "offline" : "missing");
            SendNativeWhisperReply(NativeWhisperReply(false, false, exists));
        }

        private uint lastNativePing;
        private bool nativePingSeen;
        private bool nativeJumpSeen;
        private bool lastJumpInQuickShape;
        private int nativeWalkRejectCount;
        private bool nativeCorrectionSeen;

        private void TraceNativeWalkShape(byte[] packet)
        {
            if (System.Threading.Interlocked.Increment(ref nativeWalkRejectCount) > 24) return;
            if (packet == null || packet.Length < 13) return;
            Console.WriteLine("NATIVE_WALK_SHAPE len={0} declared={1} direction={2} mode={3} uidMatch={4} ready={5}",
                packet.Length, BitConverter.ToUInt16(packet, 0), packet[4], packet[12],
                BitConverter.ToUInt32(packet, 8) == user.UID, user.FinishedLogin);
        }
        private uint lastNativeCorrection;

        private int nativeSentBack;
        private void CorrectNativePosition(string reason, int toX = -1, int toY = -1)
        {
            if (!NativeRegistered() || !user.FinishedLogin || user.Map == null) return;
            uint now = Native.timeGetTime();
            if (nativeCorrectionSeen && unchecked(now - lastNativeCorrection) < 250) return;
            nativeCorrectionSeen = true;
            lastNativeCorrection = now;
            user.Send(DataPacket.CreateNativePositionCorrection(user.UID, user.MapID, user.X, user.Y, user.Direction));
            user.TraceNativeMovement(reason, user.X, user.Y);
            // The player sees this as being thrown back, so the log says from where, where to and why.
            if (++nativeSentBack <= 300) Handler.PlayJournal.Write(user, "sent_back", reason + " to=" + toX + "," + toY + " since_jump=" + unchecked(now - user.LastServerJump) + " since_walk=" + unchecked(now - user.LastWalk));
        }

        internal static ConquerAction NativeAwayPosture(bool alive, bool wasAway, bool away, ConquerAction current)
        {
            if (!alive) return current;
            if (away) return ConquerAction.Sit;
            return ConquerAction.None; // zf5517 AWAY=false forces STAND (server action).
        }

        private uint lastNativeAwayAck;
        private bool nativeAwayAckSeen;
        internal void SetNativeAway(bool away, bool explicitRequest = false)
        {
            if (!NativeRegistered() || !user.CanAcceptSessionInput() || !user.FinishedLogin || user.Map == null) return;
            away = away && user.Alive;
            bool changed = user.Away != away;
            if (away || user.Away || explicitRequest)
                user.Action = NativeAwayPosture(user.Alive, user.Away, away, user.Action);
            if (!changed)
            {
                if (!explicitRequest) return;
                uint now = Native.timeGetTime();
                if (nativeAwayAckSeen && unchecked(now - lastNativeAwayAck) < 500) return;
                nativeAwayAckSeen = true;
                lastNativeAwayAck = now;
            }
            user.Away = away;
            var action = new DataPacket(DataAction.AwayFromKeyboard) { Id = user.UID,
                Data1 = away ? 1u : 0u, Data3Low = user.X, Data3High = user.Y };
            // The sender must not depend on successful enumeration of the screen.
            user.Send(action);
            if (changed)
            {
                user.SendToScreen(action, false);
                user.TraceNativeMovement(away ? "away_on" : "away_off", user.X, user.Y);
            }
        }

        // Shortest time between two jumps and between two steps. As in the original, Cyclone, Oblivion and the second after
        // Cyclone have no limit of their own; the client was seen to jump every 311 ms and to step every 100 ms then.
        internal static bool FastMoves(bool cyclone, bool oblivion, uint now, uint cycloneEnded)
        {
            return cyclone || oblivion || cycloneEnded != 0 && unchecked(now - cycloneEnded) < 1000;
        }
        internal static uint JumpPause(bool fast) { return fast ? 200u : 400u; }
        internal static uint StepPause(bool fast) { return fast ? 60u : 150u; }
        private bool FastNow(uint now)
        {
            // BladeFlurry: the client itself moves 50 percent faster with status 146.
            return FastMoves(user.ContainsFlag1(Effect1.Cyclone) || user.ContainsFlag3(Effect3.BladeFlurry), user.ContainsFlag2(Effect2.Oblivion), now, user.CycloneEnded);
        }

        internal static bool NativeJumpAllowed(int x, int y, int originX, int originY, int targetX, int targetY,
            bool seen, uint now, uint last, uint clientNow, uint clientLast, uint pause = 400)
        {
            int distance = Math.Max(Math.Abs(targetX - x), Math.Abs(targetY - y));
            return originX == x && originY == y && distance > 0 && distance < 18 &&
                (!seen || (unchecked(now - last) >= pause &&
                    unchecked(clientNow - clientLast) >= pause && unchecked(clientNow - clientLast) < 0x80000000u));
        }

        private int nativeReviveTraceCount;
        private void HandleNativeCityRevive(byte[] packet)
        {
            if (!NativeRegistered() || !user.FinishedLogin || user.Map == null ||
                !DataPacket.TryDecodeNativeCityRevive(packet, user.UID))
            {
                if (System.Threading.Interlocked.Increment(ref nativeReviveTraceCount) <= 12)
                    Console.WriteLine("NATIVE_REVIVE_REJECT shape len={0} mode={1}", packet.Length,
                        packet.Length >= 16 ? BitConverter.ToUInt32(packet, 12) : UInt32.MaxValue);
                return;
            }
            if (!user.TryNativeCityRevive())
            {
                if (System.Threading.Interlocked.Increment(ref nativeReviveTraceCount) <= 12)
                    Console.WriteLine("NATIVE_REVIVE_REJECT state hp={0} dead={1} ghost={2} transform={3} elapsed={4:F1}",
                        user.Health, user.ContainsFlag1(Effect1.Dead), user.ContainsFlag1(Effect1.Ghost),
                        user.Transformation, (DateTime.Now - user.KilledAt).TotalSeconds);
                return;
            }
            Console.WriteLine("NATIVE_CITY_REVIVE uid={0} map={1} x={2} y={3} hp={4}",
                user.UID, user.MapID, user.X, user.Y, user.Health);
        }

        // A double step passes one of the two tiles in between; for a straight or a diagonal step they are the same tile.
        internal static bool RidePassable(int width, int height, int x, int y, int toX, int toY, Func<int, int, bool> check)
        {
            int halfX = (toX - x) / 2, halfY = (toY - y) / 2;
            return IsWalkableSpawn(width, height, x + halfX, y + halfY, check) || IsWalkableSpawn(width, height, toX - halfX, toY - halfY, check);
        }
        // As in the original: half of the distance and a half more.
        internal static ushort RideJumpCost(ushort x, ushort y, ushort toX, ushort toY)
        { return (ushort)(1.5F * (Calculations.Movement.GetDistance(x, y, toX, toY) / 2)); }

        private void HandleNativeJump(byte[] packet)
        {
            DataPacket jump;
            if (!NativeRegistered() || !user.FinishedLogin || user.Map == null || !user.Alive || !user.NativeMovementStateAllowed() ||
                !DataPacket.TryDecodeNativeJump(packet, user.UID, out jump))
            { CorrectNativePosition("jump_rejected_shape"); return; }
            user.TraceNativeMovement("jump_received", jump.Data1Low, jump.Data1High);
            user.TraceNativeMovement("jump_origin", jump.Data3Low, jump.Data3High);
            uint now = Native.timeGetTime(); bool fast = FastNow(now);
            // Albetros monsterinfos for 1280 and 1350. The 5987 trace reaches 270 ms.
            // Allow the last interval started in that shape to finish after it expires.
            ushort look = user.Transformation;
            bool quickShape = user.Shaped && (look == 213 || look == 273 || look == 373 || look == 207 || look == 267);
            uint pause = !fast && (quickShape || (look == 0 && lastJumpInQuickShape)) ? 270u : JumpPause(fast);
            if (!NativeJumpAllowed(user.X, user.Y, jump.Data3Low, jump.Data3High, jump.Data1Low, jump.Data1High,
                    nativeJumpSeen, now, user.LastServerJump, jump.Timestamp, user.LastClientJump, pause) ||
                (user.LastWalk != 0 && unchecked(now - user.LastWalk) < StepPause(fast)))
            { CorrectNativePosition("jump_rejected_state client_at=" + jump.Data3Low + "," + jump.Data3High + " client_pause=" + unchecked(jump.Timestamp - user.LastClientJump), jump.Data1Low, jump.Data1High); return; }
            ushort ride = user.ContainsFlag1(Effect1.Riding) ? RideJumpCost(user.X, user.Y, jump.Data1Low, jump.Data1High) : (ushort)0;
            if (ride > user.Vigor)
            { user.RemoveFlag1(Effect1.Riding); CorrectNativePosition("jump_out_of_vigor", jump.Data1Low, jump.Data1High); return; }
            DMapLoader.DMap map;
            if (!Kernel.DmapHandler.Maps.TryGetValue((int)user.MapID, out map) || map == null ||
                !IsWalkableSpawn(map.Width, map.Height, jump.Data1Low, jump.Data1High, map.Check) ||
                !Kernel.NativeJumpHeight((int)user.MapID, user.X, user.Y, jump.Data1Low, jump.Data1High, user.ContainsFlag1(Effect1.Fly)) ||
                !MoveWithPortalHistory(new Point(jump.Data1Low, jump.Data1High)))
            { CorrectNativePosition("jump_rejected_map", jump.Data1Low, jump.Data1High); return; }
            if (ride != 0) { user.Vigor -= ride; user.Send(Packet.SteedVigor.Create(user.Vigor)); }
            SetNativeAway(false); nativeJumpSeen = true;
            lastJumpInQuickShape = quickShape;
            user.LastJump = now; user.LastServerJump = now; user.LastClientJump = jump.Timestamp;
            if (user.StatusSet.ContainsKey(StatusType.ReviveProtection)) user.DetachStatus(StatusType.ReviveProtection);
            if (!user.ContainsFlag1(Effect1.Vortex)) user.AttackPacket = null;
            user.Action = ConquerAction.None;
            user.Direction = (byte)jump.Direction;
            user.SendToScreen(jump, true);
            user.UpdateBroadcastSet();
            user.TraceNativeMovement("jump_accepted", user.X, user.Y);
        }

        private readonly object nativeNpcGate = new object();
        private readonly HashSet<byte> nativeNpcOptions = new HashSet<byte>();
        private ILocatableObject nativeDialogNpc;
        private bool nativeNpcReady;
        private bool nativeNpcPublicationFailed;
        private int nativeNpcDispatchThread;

        // Only the already opened nearby normal warehouse may be queried.
        private bool NativeWarehouseAuthorized(uint npc)
        {
            if (Structures.Warehouse.WhToPos(npc) != 0 && nativeDialogNpc != null && nativeDialogNpc.UID == npc &&
                user.LastNPC == npc && NativeNpcNearby(nativeDialogNpc)) return true;
            string refusal = RemoteWarehouseRefusal(npc);
            if (refusal == null) return true;
            RefuseVip("warehouse npc=" + npc, refusal);
            return false;
        }

        // 5987 VipTrans.ini IDs, Canyon cq_viptranspoint map/x/y. IDs 1-5 are cities.
        private static readonly ushort[,] VipPoints = {
            {0,0,0}, {1002,300,278}, {1011,184,275}, {1020,567,567}, {1000,502,655}, {1015,725,574},
            {1002,300,278}, {1002,513,747}, {1002,568,570}, {1002,74,274}, {1002,379,485},
            {1011,184,275}, {1011,380,31}, {1011,785,472}, {1011,369,568}, {1011,924,560},
            {1011,648,567}, {1011,452,820}, {1020,567,567}, {1020,699,640}, {1020,624,337},
            {1020,200,224}, {1020,322,621}, {1015,725,574}, {1015,400,303}, {1015,520,730},
            {1015,572,370}, {1015,329,375}, {1000,502,655}, {1000,758,750}, {1000,291,450}, {1000,87,321}
        };
        private readonly DateTime[] vipReady = new DateTime[4];

        // 5987 file 393184 clears the buffer (348571), writes size 32, byte mode +4
        // and DWORD place +8. Both travel dialogs and consent (1D8078) use it.
        private static bool VipRequest(byte[] frame)
        {
            if (frame.Length < 25 || BitConverter.ToUInt16(frame, 0) != frame.Length - 8 ||
                BitConverter.ToUInt16(frame, 2) != 1128) return false;
            if (frame.Length == 40 && frame[16] == 0)
            {
                for (int i = 12; i < 32; ++i)
                    if (frame[i] != 0) return false;
                return true;
            }
            return frame.Length == 25 + frame[16]; // Canyon MsgVipUserHandle
        }

        internal static int PersonalVipPoint(byte[] frame, byte level)
        {
            if (!VipRequest(frame) || BitConverter.ToInt32(frame, 4) != 0) return 0;
            int id = BitConverter.ToInt32(frame, 8);
            return VipPlace(id) && level >= VipTravelLevel(false, id) ? id : 0;
        }

        private static bool VipPlace(int id) { return id > 0 && id < VipPoints.GetLength(0); }

        // Cn_Res.ini 5987: STR_VIP_BACK 2, STR_VIP_TRANSPORT 3, STR_VIP_BACK_TEAM 3, STR_VIP_TRANSPORT_TEAM 6 (flag 0x10 of 1129).
        internal static byte VipTravelLevel(bool team, int id)
        {
            return (byte)(id <= 5 ? (team ? 3 : 2) : (team ? 6 : 3));
        }

        internal static string VipTravelName(bool team, int id)
        {
            return (id <= 5 ? "City Teleport" : "Portal Teleport") + (team ? " (Team)" : "");
        }

        internal static string VipLevelRefusal(string service, byte need, byte level)
        {
            return level >= need ? null : service + " needs VIP level " + need + ". Your VIP level is " + level + ".";
        }

        // Null when the time is over.
        internal static string VipWait(string service, TimeSpan left)
        {
            if (left <= TimeSpan.Zero) return null;
            int all = (int)Math.Ceiling(left.TotalSeconds), minutes = all / 60, seconds = all % 60;
            string time = minutes == 0 ? "" : minutes + (minutes == 1 ? " minute" : " minutes");
            if (seconds != 0) time += (time == "" ? "" : " ") + seconds + (seconds == 1 ? " second" : " seconds");
            return service + " is not ready yet: " + time + " left.";
        }

        private string vipTold;
        private DateTime vipToldAt;
        // Every refusal of a VIP button: a line in the log and a sentence. One click can ask twice (warehouse items and silver).
        private void RefuseVip(string what, string refusal)
        {
            Handler.PlayJournal.Write(user, "vip", what + " refused level=" + user.VipLevel + ": " + refusal);
            var now = DateTime.UtcNow;
            if (refusal == vipTold && Math.Abs((now - vipToldAt).TotalMilliseconds) < 300) return;
            vipTold = refusal;
            vipToldAt = now;
            user.TellAlways(refusal);
        }

        internal static byte[] VipQuestion(int point, string name)
        {
            byte[] bytes = System.Text.Encoding.GetEncoding(1252).GetBytes(name);
            // 5987 receiver 393200 passes +16 directly to the invitation text as a C string.
            byte[] frame = new byte[40];
            BitConverter.GetBytes((ushort)(frame.Length - 8)).CopyTo(frame, 0);
            BitConverter.GetBytes((ushort)1128).CopyTo(frame, 2);
            BitConverter.GetBytes(2).CopyTo(frame, 4);
            BitConverter.GetBytes(point).CopyTo(frame, 8);
            BitConverter.GetBytes(30).CopyTo(frame, 12);
            Buffer.BlockCopy(bytes, 0, frame, 16, Math.Min(15, bytes.Length));
            return frame;
        }

        // D29-INTERACT (X29-08): Kiss, Hug and Hold Hands are 1022 actions 46 to 50, Canyon's CoupleActionRequest, Confirm,
        // Refuse, Start and End (MsgInteract.cs 454-590). Canyon keeps the consent on the server: a request is stored on the
        // one asked, only he can confirm or refuse it, once, and only a confirmed pair can start or end. The routing of
        // each answer stays as Albetros sent it for 5987; only the consent is new. The data after the action (Canyon Data,
        // Albetros Effect) carries the action that was asked [UNVERIFIED for 5987].
        internal enum CoupleRoute { None, Other, Screen, Both }
        // Direct partner and invitation links are changed together. No socket, map search or DB work under this gate.
        // Only players in an interaction carry a state. The movement path otherwise reads one volatile reference.
        private static readonly object coupleGate = new object();
        internal sealed class CoupleState
        {
            internal Player Asker, Target, Partner;
            internal uint Asked, Action;
            // Until ClearLinks, displaced dialogs may still answer. Null marks conflicting actions.
            internal Dictionary<uint, uint?> Redirects;
            internal ushort AskerX, AskerY, OwnX, OwnY;
            internal bool Started;
        }

        internal static CoupleState Couple(Player p) { return p.InteractionState ?? new CoupleState(); }

        private static CoupleState Attach(Player p)
        {
            return p.InteractionState ?? (p.InteractionState = new CoupleState());
        }

        private static void ReleaseIdle(Player p, CoupleState c)
        {
            if (c.Asker == null && c.Target == null && c.Partner == null &&
                (c.Redirects == null || c.Redirects.Count == 0)) p.InteractionState = null;
        }

        private static void CancelRequest(Player asker, Player target)
        {
            if (asker == null || target == null) return;
            var a = asker.InteractionState;
            var b = target.InteractionState;
            if (a != null && ReferenceEquals(a.Target, target))
            {
                a.Target = null;
                ReleaseIdle(asker, a);
            }
            if (b != null && ReferenceEquals(b.Asker, asker))
            {
                b.Asker = null;
                b.Asked = 0;
                ReleaseIdle(target, b);
            }
        }

        private static void ClearLinks(Player p)
        {
            var c = p.InteractionState;
            if (c == null) return;
            CancelRequest(c.Asker, p);
            CancelRequest(p, c.Target);
            var partner = c.Partner;
            if (partner != null && partner.InteractionState != null && ReferenceEquals(partner.InteractionState.Partner, p))
                partner.InteractionState = null;
            p.InteractionState = null;
        }

        internal static void CoupleClear(Player p)
        {
            if (p == null || p.InteractionState == null) return;
            lock (coupleGate) ClearLinks(p);
        }

        // Even when no link is visible yet, a request may already be inside the gate.
        // Publish session end and unlink both players in the same critical section.
        internal static bool BeginCoupleDisconnect(Player player, ref int disconnectStarted)
        {
            lock (coupleGate)
            {
                if (!Player.TryBeginDisconnect(ref disconnectStarted)) return false;
                ClearLinks(player);
                return true;
            }
        }

        internal static int CoupleDistance(Entity one, Entity other)
        {
            return Math.Max(Math.Abs((int)one.X - other.X), Math.Abs((int)one.Y - other.Y));
        }

        internal static bool InteractInReach(Entity one, Entity other)
        {
            return one != null && other != null && one.Map != null && ReferenceEquals(one.Map, other.Map) && CoupleDistance(one, other) < 18;
        }

        // 5987 Effect echo is UNVERIFIED. Keep the stored action when the echo is absent.
        private static bool CoupleSameAction(uint bound, uint data) { return data == 0 || data == bound; }

        internal static CoupleRoute CoupleDecide(Player user, Player other, int action, uint data)
        {
            if (user == null || other == null || ReferenceEquals(user, other)) return CoupleRoute.None;
            lock (coupleGate)
            {
                if (user.SessionEnding || other.SessionEnding)
                {
                    if (user.SessionEnding) ClearLinks(user);
                    if (other.SessionEnding) ClearLinks(other);
                    return CoupleRoute.None;
                }
                var me = user.InteractionState;
                var peer = other.InteractionState;
                bool paired = me != null && peer != null && ReferenceEquals(me.Partner, other) && ReferenceEquals(peer.Partner, user);
                switch ((InteractAction)action)
                {
                    case InteractAction.InteractRequest:
                        if (!InteractInReach(user, other) || (me != null && me.Partner != null) ||
                            (peer != null && peer.Partner != null)) return CoupleRoute.None;
                        if (me != null && ReferenceEquals(me.Target, other))
                            return peer != null && ReferenceEquals(peer.Asker, user) && peer.Asked == data
                                ? CoupleRoute.Other : CoupleRoute.None;
                        // A -> B, A -> C, A -> B can leave two different dialogs on B.
                        var requester = Attach(user);
                        var redirects = requester.Redirects ?? (requester.Redirects = new Dictionary<uint, uint?>());
                        uint? previous;
                        redirects[other.UID] = redirects.TryGetValue(other.UID, out previous) && previous != data
                            ? (uint?)null : data;
                        if (me != null) CancelRequest(user, me.Target);
                        if (peer != null) CancelRequest(peer.Asker, other);
                        requester.Target = other;
                        var requested = Attach(other);
                        requested.Asker = user;
                        requested.Asked = data;
                        requested.AskerX = user.X; requested.AskerY = user.Y;
                        requested.OwnX = other.X; requested.OwnY = other.Y;
                        return CoupleRoute.Other;

                    case InteractAction.InteractConfirm:
                    case InteractAction.Interact:
                        if (me == null || peer == null || !ReferenceEquals(me.Asker, other) || !ReferenceEquals(peer.Target, user))
                            return CoupleRoute.None;
                        uint asked = me.Asked;
                        uint? prior;
                        bool ambiguous = data == 0 && (InteractAction)action == InteractAction.InteractConfirm &&
                            peer.Redirects != null && peer.Redirects.TryGetValue(user.UID, out prior) && !prior.HasValue;
                        CancelRequest(other, user);
                        if (!InteractInReach(user, other) || ambiguous || !CoupleSameAction(asked, data) ||
                            me.AskerX != other.X || me.AskerY != other.Y || me.OwnX != user.X || me.OwnY != user.Y)
                            return CoupleRoute.None;
                        if ((InteractAction)action == InteractAction.Interact)
                        {
                            if (peer.Redirects != null) peer.Redirects.Remove(user.UID);
                            ReleaseIdle(other, peer);
                            return CoupleRoute.Other;
                        }
                        // Also discard reverse invites and outstanding invitations involving a third player.
                        ClearLinks(user);
                        ClearLinks(other);
                        user.InteractionState = new CoupleState { Partner = other, Action = asked };
                        other.InteractionState = new CoupleState { Partner = user, Action = asked };
                        return CoupleRoute.Screen;

                    case InteractAction.InteractUnknown:
                        if (!paired || me.Started || !CoupleSameAction(me.Action, data)) return CoupleRoute.None;
                        if (!InteractInReach(user, other) || CoupleDistance(user, other) > 1)
                        {
                            ClearLinks(user);
                            return CoupleRoute.None;
                        }
                        me.Started = peer.Started = true;
                        return CoupleRoute.Both;

                    case InteractAction.InteractStop:
                        if (!paired)
                        {
                            CancelRequest(user, other);
                            CancelRequest(other, user);
                            return CoupleRoute.None;
                        }
                        ClearLinks(user);
                        return user.Map != null && ReferenceEquals(user.Map, other.Map) ? CoupleRoute.Both : CoupleRoute.None;
                }
                return CoupleRoute.None;
            }
        }

        internal static void DeliverCouple(Player user, Player other, InteractPacket packet, CoupleRoute route,
            Action<Player, InteractPacket, bool> deliver)
        {
            if (route == CoupleRoute.None || other == null) return;
            packet.SenderId = user.UID;
            packet.TargetId = other.UID;
            if (route == CoupleRoute.Other) deliver(other, packet, false);
            else if (route == CoupleRoute.Screen) deliver(user, packet, true);
            else if (route == CoupleRoute.Both)
            {
                deliver(user, packet, false);
                packet.SenderId = other.UID;
                packet.TargetId = user.UID;
                deliver(other, packet, false);
            }
        }

        private static void SendCouple(Player recipient, InteractPacket packet, bool screen)
        {
            if (screen) recipient.SendToScreen(packet, false);
            else recipient.Send(packet);
        }

        // One journal line per couple action, with what the server decided, so a real try on both clients shows it.
        internal static string InteractLine(int action, uint sender, uint target, uint effect, CoupleRoute route)
        {
            string name = action == 46 ? "request" : action == 47 ? "confirm" : action == 48 ? "refuse" :
                action == 49 ? "start" : action == 50 ? "end" : "other";
            return "couple action=" + action + " " + name + " sender=" + sender + " target=" + target + " effect=" + effect + " route=" + route.ToString().ToLowerInvariant();
        }
        private static void InteractJournal(Player user, InteractPacket receive, CoupleRoute route)
        {
            try { Handler.PlayJournal.Write(user, "interact", InteractLine((int)receive.Action, receive.SenderId, receive.TargetId, receive.Effect, route)); }
            catch { }
        }

        private void VipTravel(byte[] frame)
        {
            lock (vipReady)
            {
                if (!VipRequest(frame))
                {
                    RefuseVip("travel size=" + frame.Length, "The teleport request could not be read. Please choose a destination again.");
                    return;
                }
                if (user.Jailed) Handler.PlayJournal.Write(user, "vip", "travel refused: in jail");
                if (user.RefuseJailed()) return;
                int mode = BitConverter.ToInt32(frame, 4), point = BitConverter.ToInt32(frame, 8);
                string what = "travel mode=" + mode + " place=" + point, refusal;
                if (mode != 0 && mode != 1 && mode != 3) // 0 alone, 1 with the team, 3 yes to the question; nothing else is proven
                {
                    RefuseVip(what, "This teleport option is unknown.");
                    return;
                }
                if (!VipPlace(point)) refusal = "This place is not in the list of the teleport.";
                else if (mode != 0)
                {
                    var team = user.Team;
                    refusal = team == null ? "You are not in a team." :
                        team.VipTravel(user, mode, point, vipReady, destination => VipMove(destination, frame));
                }
                else
                {
                    int timer = point <= 5 ? 0 : 1;
                    if (PersonalVipPoint(frame, user.VipLevel) == 0)
                        refusal = VipLevelRefusal(VipTravelName(false, point), VipTravelLevel(false, point), user.VipLevel);
                    else refusal = VipWait(VipTravelName(false, point), vipReady[timer] - DateTime.UtcNow) ?? VipMove(point, frame);
                    if (refusal == null) vipReady[timer] = DateTime.UtcNow.AddSeconds(180);
                }
                if (refusal == null) Handler.PlayJournal.Write(user, "vip", what + " done");
                else RefuseVip(what, refusal);
            }
        }

        // Null when the player has arrived.
        private string VipMove(int point, byte[] frame)
        {
            // The sentences of the client: STR_VIP_BACK_FORBIDDEN_GHOST, STR_VIP_TRANSPORT_FORBIDDEN_GHOST and _MAP.
            const string noMap = "You can't teleport in this map.";
            bool visitor = user.MapID == 6000 && !user.Jailed;
            string refusal = RemoteRefusal(point <= 5 ? "Ghosts cannot go to the cities." : "Ghosts cannot be teleported.", noMap, visitor);
            if (refusal != null) return refusal;
            if (!visitor && Kernel.CQMAP[user.MapID].ContainsFlag(MapTypeFlags.TeleportDisable)) return noMap;
            if (!user.ChangeMap(VipPoints[point,1], VipPoints[point,2], VipPoints[point,0]))
                return "You cannot be taken there now. Please try again in a moment.";
            user.Send(frame);
            return null;
        }

        // Why a VIP service from afar is closed here and now, or null.
        private string RemoteRefusal(string ghost, string wrongMap, bool jailVisit = false)
        {
            Structures.MapStatus info;
            if (!user.UsesNative5987Game || !NativeRegistered() || !user.CanAcceptSessionInput() || !user.FinishedLogin || user.Map == null)
                return "This cannot be done now. Please try again in a moment.";
            if (!user.Alive) return ghost;
            string state = Player.NpcStateRefusal(true, user.Trade != null, user.Shop != null && user.Shop.Vending, true);
            if (state != null) return state;
            if (user.QualifierMatch != null) return "Finish your fight first.";
            if (user.EventTeam != null || user.CtfTeam != null || user.Tournament != TournamentType.None ||
                Kernel.EventMaps.Any(e => e.MapID == user.MapID)) return "You are in an event. Leave it first.";
            if (user.Map.DynamicID != user.Map.ID || user.Map.ID != user.MapID ||
                user.MapID == 700 || user.MapID == 1038 || user.MapID == 2060 ||
                !Kernel.CQMAP.TryGetValue(user.MapID, out info) || !jailVisit && (info.ContainsFlag(MapTypeFlags.PrisonMap) ||
                info.ContainsFlag(MapTypeFlags.GuildMap) || info.ContainsFlag(MapTypeFlags.PkGame))) return wrongMap;
            return null;
        }

        // Canyon MsgPackage checks the keeper's city, independent of the player's location.
        private string RemoteWarehouseRefusal(uint npc)
        {
            byte need = 0;
            if (Structures.Warehouse.WhToPos(npc) != 0)
                foreach (uint id in warehouseCities)
                {
                    Map city;
                    if (!Kernel.Maps.TryGetValue(id, out city) || !(city.Search(npc) is Npc)) continue;
                    need = WarehouseLevel(id);
                    break;
                }
            if (need == 0) return "This warehouse cannot be opened from here.";
            string refusal = VipLevelRefusal("The Remote Warehouse of this city", need, user.VipLevel);
            if (refusal != null) return refusal + " Without it, go to the warehouse keeper.";
            return RemoteRefusal("You are dead. Revive first.", "The Remote Warehouse cannot be used on this map.");
        }

        // The lowest VIP level for the warehouse of this city, 0 if there is none.
        internal static byte WarehouseLevel(uint city)
        {
            for (byte level = 1; level <= 6; level++) if (VipWarehouseCity(level, city)) return level;
            return 0;
        }

        private static readonly uint[] warehouseCities = { 1002, 1036, 1000, 1020, 1015, 1011, 1213 };
        internal static bool VipWarehouseCity(byte level, uint city)
        {
            int index = Array.IndexOf(warehouseCities, city);
            return level >= 1 && level <= 6 && index >= 0 && index <= level;
        }

        // Recheck access on every deposit and withdrawal.
        internal Database.ItemMoveResult DispatchNativeWarehouseMutation(byte[] frame)
        {
            uint npc, uid;
            bool deposit;
            if (!Packet.Items.Warehouse.TryDecodeNativeMove(frame, out npc, out uid, out deposit))
                return Database.ItemMoveResult.Rejected;
            var result = Database.ItemMoveResult.Rejected;
            Kernel.TryRunExclusiveItemMutation(() =>
            {
                lock (nativeNpcGate)
                {
                    if (NativeWarehouseAuthorized(npc))
                        result = user.Warehouses.MoveNative(npc, uid, deposit);
                }
            });
            if (result == Database.ItemMoveResult.Indeterminate)
                user.Disconnect(false);
            return result;
        }

        private void HandleNativeWarehouseView(byte[] frame)
        {
            lock (nativeNpcGate)
            {
                uint npc;
                if (Packet.Items.Warehouse.TryDecodeNativeView(frame, out npc) &&
                    NativeWarehouseAuthorized(npc))
                    user.Warehouses.ShowNative(npc);
            }
        }

        private void HandleNativeWarehouseMoneyQuery(byte[] frame)
        {
            lock (nativeNpcGate)
            {
                uint npc;
                if (!ItemPacket.TryDecodeNativeWarehouseMoneyQuery(frame, out npc) ||
                    !NativeWarehouseAuthorized(npc)) return;
                user.Send(new ItemPacket { Id = npc, Action = ItemAction.QueryMoneySaved,
                    Data1 = user.WarehouseMoney });
            }
        }


        // Original 1009 rules, used by both client families.
        private void UnequipItem(ItemPacket item)
        {
            if (!user.Alive)
                return;
            Structures.ItemInfo z = user.Equipment.GetItemBySlot((ItemLocation)item.Data1);
            if (z != null)
            {
                if (z == user._disguiseGarment)
                    return;
                user.Equipment.UnequipItem((ItemLocation)item.Data1);
               // z.Unequip(user);
               // user.Recalculate();
            }
        }

        private void UseOrEquipItem(ItemPacket item)
        {
            if (!user.Alive)
                return;
            if (user.Map.ID == 2060)
                return;
            if (user.Map.ID == 700)
                return;
            ItemLocation equipTo = (ItemLocation)item.Data1;
            if (!user.Inventory.ContainsKey(item.Id))
                return;
            var itm = user.Inventory[item.Id];
            if (user.UsesNative5987Game && Calculations.Items.IsOneHand(itm.StaticID) &&
                (equipTo == ItemLocation.WeaponL || equipTo == ItemLocation.WeaponR))
            {
                // 5987 Use may select slot 5 even for Archer 45. Decide under the item lock.
                user.Equipment.TryMoveNativeEquipment(itm, equipTo, true);
                return;
            }
            if (user.UsesNative5987Game && (equipTo == ItemLocation.WeaponL || equipTo == ItemLocation.ALTWeaponL))
            {
                user.Equipment.MoveRefusal = Structures.Equipment.OffhandClassRefusal(itm.StaticID, user.ProfessionSort, user.ProfessionLevel);
                if (user.Equipment.MoveRefusal != null || Calculations.Items.IsTwoHand(itm.StaticID)) return;
            }
            else if (equipTo == ItemLocation.WeaponL)
            {
                //We want to eq to second hand.
                if (Calculations.Items.IsOneHand(itm.StaticID))//is one hand wep in OFFHAND! Only if ninja/tro/monk AND promoted past 40
                    if (user.ProfessionSort == ProfessionSort.Trojan || user.ProfessionSort == ProfessionSort.Monk || user.ProfessionSort == ProfessionSort.Ninja)
                    {
                        if (user.ProfessionLevel < 2)
                            return;
                    }
                    else
                        return;
                if (Calculations.Items.IsTwoHand(itm.StaticID))
                    return;
            }
            if (equipTo != ItemLocation.Inventory && equipTo <= ItemLocation.ALTSteed && Calculations.Items.ItemPosition(itm.StaticID) > ItemLocation.Inventory && Calculations.Items.CanEquip(user, itm) && Calculations.Items.TalismanReady(user, itm))
                user.Equipment.EquipItem(user.Inventory[item.Id], equipTo);                                              
            else
                Handler.UseItem(item, user);
        }

        private void HandleNativeItem(byte[] frame)
        {
            ItemPacket request;
            if (!ItemPacket.TryDecodeNativeRequest(frame, out request) || !user.FinishedLogin ||
                !user.CanAcceptSessionInput() || user.Map == null) return;
            if (request.Action == ItemAction.QueryMoneySaved) { HandleNativeWarehouseMoneyQuery(frame); return; }
            if (request.Action == ItemAction.RequestItemTooltip) { ShowItemDetails(request.Id); return; }
            Structures.ItemInfo known;
            uint type = user.Inventory.TryGetValue(request.Id, out known) || user.Inventory.TryGetValue(request.Data1, out known) ? known.StaticID : 0;
            Handler.PlayJournal.Item(user, "item action=" + request.Action + " id=" + request.Id + " type=" + type + " data=" + request.Data1 + "," + request.Data2,
                () => RunNativeItem(request, frame));
        }

        // The details of an item that somebody named in the chat, also when it lies on the ground by now. The request (0x6BB49D) carries the uid of
        // the item, not of the ground object (log of 2026-12-23: dropped as 171, asked as 171). Original: Database.PullItemTooltip, never written; Canyon: 1008 kind 9.
        private void ShowItemDetails(uint uid)
        {
            Structures.ItemInfo item;
            if (uid == 0) return;
            if (!user.Inventory.TryGetValue(uid, out item) && (item = user.Equipment.GetItemByUID(uid)) == null)
            {
                var map = user.Map as Map;
                var ground = map == null ? null : map.Objects.OfType<GroundItem>().FirstOrDefault(g => g.MoneyValue == 0 && g.Information != null && g.Information.UniqueID == uid);
                item = ground != null ? ground.Information : Database.ItemDetails(uid);
            }
            if (item == null) return;
            user.Send(ItemInfoPacket.Create(item, ItemInfoPacket.Details));
            if (item.RefineryData != null || item.ArtifactData != null) user.Send(RefineryInfoPacket.Create(item));
        }

        private void RepairWornEquipment()
        {
            string refusal = VipLevelRefusal("Remote Repair", 2, user.VipLevel) ??
                RemoteRefusal("You are dead. Revive first.", "Remote Repair cannot be used on this map.") ?? user.NativeRepairAll();
            if (refusal != null) { RefuseVip("repair", refusal); return; }
            Handler.PlayJournal.Write(user, "vip", "repair done");
            user.TellAlways("All eligible worn equipment has been repaired.");
        }

        private void RunNativeItem(ItemPacket request, byte[] frame)
        {
            switch (request.Action)
            {
                case ItemAction.SaveMoney: MoveNativeWarehouseMoney(request, true); return;
                case ItemAction.DrawMoney: MoveNativeWarehouseMoney(request, false); return;
                case ItemAction.Unequip:
                    var place = (ItemLocation)request.Data1;
                    // Unequip works by slot. Never let the team look take off the real garment.
                    if (place == ItemLocation.Garment && user._disguiseGarment != null)
                    {
                        user.Equipment.DisplayGears();
                        return;
                    }
                    var before = user.Equipment.GetItemBySlot(place);
                    user.Equipment.MoveRefusal = null;
                    UnequipItem(request);
                    if (before != null && !object.ReferenceEquals(before, user.Equipment.GetItemBySlot(place))) return;
                    if (user.Equipment.MoveRefusal != null) user.SendSystemMsg(user.Equipment.MoveRefusal);
                    user.Equipment.ShowNativeItem(request.Id, place, true);
                    user.Equipment.DisplayGears();
                    return;
                case ItemAction.Use:
                    Structures.ItemInfo worn;
                    bool had = user.Inventory.TryGetValue(request.Id, out worn), inBag = user.Alive && had;
                    user.Equipment.MoveRefusal = null;
                    UseOrEquipItem(request);
                    string refusal = user.Equipment.MoveRefusal;
                    if (had && (request.Data1 == 0 && refusal == null || !user.Inventory.ContainsKey(request.Id))) return;
                    if (inBag) user.SendSystemMsg(refusal ?? "You cannot wear that there.");
                    // Refused, or the client shows it in the bag although it is worn: both sides show the same again.
                    user.Equipment.ShowNativeItem(request.Id, (ItemLocation)request.Data1, false);
                    user.Equipment.DisplayGears();
                    return;
                case ItemAction.Drop: DropNativeItem(request.Id); return;
                case ItemAction.SocketEquipment: OpenNativeSocket(request.Id, ItemPacket.NativeMaterials(frame)); return;
                case ItemAction.Enchant: EnchantNativeItem(request.Id, request.Data1); return;
                case (ItemAction)ItemPacket.RedeemDetained: user.UseConfiscator(request.Id, true); return;
                case (ItemAction)ItemPacket.ClaimDetained: user.UseConfiscator(request.Id, false); return;
                case (ItemAction)ItemPacket.GemCompose: ComposeNativeGems(request.Id); return;
                case (ItemAction)ItemPacket.BlessItem: BlessNativeItem(request.Id, ItemPacket.NativeMaterials(frame)); return;
                case (ItemAction)ItemPacket.ForgeBuy:
                case ItemAction.Buy: if (user.Alive) Handler.BuyFromShop(request, user); return;
                case ItemAction.Sell: if (user.Alive) Handler.SellToShop(request, user); return;
                case ItemAction.RepairAll:
                    if (Kernel.ExclusiveItemWorldBoundaryHeld) RepairWornEquipment();
                    else if (!Kernel.TryRunExclusiveItemMutation(RepairWornEquipment))
                        RefuseVip("repair", "This cannot be done now. Please try again in a moment.");
                    return;
                case ItemAction.Repair: user.TryNativeRepair(request.Id); return;
                case ItemAction.BoothQuery: ShowNativeBooth(request.Id); return;
                case ItemAction.BoothBuy: // the item and the booth
                    var seller = user.Map.QueryScreen(user).OfType<Player>().FirstOrDefault(p => p != user && p.Shop != null && p.Shop.Vending && p.Shop.ShopID == request.Data1);
                    string refused = user.BuyFromNativeBooth(seller, request.Data1, request.Id);
                    if (refused != null) user.SendSystemMsg(refused);
                    return;
                case ItemAction.BoothAdd: case ItemAction.BoothAddCP: AddToNativeBooth(request); return;
                case ItemAction.BoothDelete:
                    if (user.Shop == null || !user.Shop.Vending) return;
                    lock (user.Shop.Items) { if (!user.Shop.Items.ContainsKey(request.Id)) return; user.Shop.Items.Remove(request.Id); }
                    user.Send(new ItemPacket { Action = ItemAction.BoothDelete, Id = request.Id, Data1 = user.Shop.ShopID });
                    return;
            }
            user.TraceHandshake("native_item_unsupported", (int)request.Action, frame.Length);
        }

        // The rules of the original booth (1009 below), with a message for every refusal.
        private void AddToNativeBooth(ItemPacket request)
        {
            Structures.ItemInfo goods;
            if (user.Shop == null || !user.Shop.Vending || !user.Inventory.TryGetValue(request.Id, out goods)) return;
            string refusal = goods.Free || goods.Locked || goods.Suspicious ? "This item cannot be sold in a booth." :
                request.Data1 == 0 || request.Data1 > (uint)Common.MAX_USERMONEY ? "Please give a price between 1 and " + (uint)Common.MAX_USERMONEY + "." : null;
            if (refusal != null) { user.SendSystemMsg(refusal); return; }
            lock (user.Shop.Items) // closing takes the flag away first and empties the goods after that
            {
                if (!user.Shop.Vending || user.Shop.Items.ContainsKey(goods.UniqueID)) return;
                user.Shop.Items.Add(goods.UniqueID, new SaleItem(goods, request.Data1, request.Action == ItemAction.BoothAddCP));
            }
            user.Send(new ItemPacket { Action = request.Action, Id = goods.UniqueID, Data1 = request.Data1 });
            Handler.PlayJournal.Write(user, "booth", "add item=" + goods.StaticID + " price=" + request.Data1 + " goods=" + user.Shop.Items.Count);
        }

        private void ShowNativeBooth(uint booth)
        {
            foreach (var o in user.Map.QueryScreen(user))
            {
                var owner = o as Player;
                if (owner == null || owner.Shop == null || !owner.Shop.Vending || owner.Shop.ShopID != booth) continue;
                SaleItem[] goods;
                lock (owner.Shop.Items) goods = owner.Shop.Items.Values.ToArray();
                foreach (var sale in goods)
                {
                    if (!owner.Inventory.ContainsKey(sale.Item.UniqueID)) { lock (owner.Shop.Items) owner.Shop.Items.Remove(sale.Item.UniqueID); continue; }
                    var shown = Packet.ViewItem.Create(booth, sale.Item);
                    shown.Price = sale.Price;
                    shown.ViewType = (ushort)(sale.CpCost ? 3 : 1);
                    user.Send(shown);
                    user.SendItemBonuses(sale.Item);
                }
            }
        }

        // 5987 builder 0x7C25F0: player 8, item 12, gem 16, socket 20, action 22 (0 insert, 1 remove).
        // 5987 GUI 229: Remove (1687, 46E777) checks the selected socket's installed
        // flag before STR_TACK_OFF_GEM_CONFIRM and the 46D6FC callback. Embed (46D600)
        // never sets those flags. Double-clicking equipment (1688, 46D5F1) clears it.
        // Selecting it again reads both gems from ItemInfo (46DD14 and 46DDFA).
        internal static string NativeGemNotice(bool remove, byte slot, byte first)
        {
            if (!remove)
                return "Gem embedded. Before using Remove, double-click the equipment in Embed and select it again. Removing a gem destroys it.";
            if (slot == 1 && first != 0 && first != 255)
                return "Gem removed. The second gem moved to socket 1. Double-click the equipment in Embed and select it again to refresh the sockets.";
            return "Gem removed from socket " + slot + ".";
        }

        // Canyon MsgGodExp query and claims. Albetros Player.UpStam credits XP
        // directly every ten minutes. Neither training balance is banked.
        internal static byte[] TrainingExpReply(byte[] request)
        {
            if (request == null || request.Length != 28 || BitConverter.ToUInt16(request, 0) != 20 ||
                BitConverter.ToUInt16(request, 2) != 1036 || BitConverter.ToUInt32(request, 8) > 2)
                return null;
            var reply = new byte[28];
            Buffer.BlockCopy(request, 0, reply, 0, 8); // header and timestamp only
            return reply;
        }

        internal static bool TryDecodeNativeGem(byte[] frame, uint player, out uint item, out uint gem, out byte socket, out bool remove)
        {
            item = gem = 0; socket = 0; remove = false;
            if (frame == null || frame.Length != 32 || BitConverter.ToUInt16(frame, 0) != 24 ||
                BitConverter.ToUInt16(frame, 2) != 1027 || player == 0 || BitConverter.ToUInt32(frame, 8) != player) return false;
            ushort slot = BitConverter.ToUInt16(frame, 20), action = BitConverter.ToUInt16(frame, 22);
            if (slot < 1 || slot > 2 || action > 1) return false;
            item = BitConverter.ToUInt32(frame, 12);
            gem = BitConverter.ToUInt32(frame, 16);
            socket = (byte)slot;
            remove = action == 1;
            // 5987 removal at 745365 pushes EBX (zero at 745309) as the minor UID.
            return item != 0 && remove == (gem == 0);
        }

        // Same rules, chances and messages as the original upgrade; the item and the material change in one transaction.
        // Returns true only when the attempt was made and failed, so that the next material may be tried.
        internal void EndUpgrade(uint uid, bool quality, bool success)
        {
            if (!user.FinishedLogin || !user.CanAcceptSessionInput()) return;
            // 5987 75AB4B -> 75ADEB: both actions forward +12 to UI message 0xE92.
            user.Send(new ItemPacket { Action = quality ? ItemAction.Improve : ItemAction.Uplev, Id = uid, Data1 = success ? 1u : 0u });
        }

        internal bool UpgradeNativeItem(uint uid, uint[] materials, bool quality)
        {
            var item = user.NativeForgeItem(uid);
            if (!user.Alive || item == null)
            {
                user.ForgeRefusal = item == null ? "item not in the bag and not worn, or suspicious" : "the player is dead";
                user.SendSystemMsg(item == null ? "Please select your equipment again." : "Revive before upgrading equipment.");
                return false;
            }
            uint before = item.StaticID; byte gem1 = item.Gem1, gem2 = item.Gem2;
            string name = item.ItemtypeData.Value.Name;
            if (!user.TryNativeUpgrade(uid, materials, quality))
            {
                if (!user.CanAcceptSessionInput()) user.Disconnect(false);
                else user.SendSystemMsg(quality && before % 10 == 9 ? "This item already has the best quality." :
                    user.ForgeRefusal == "no higher level" ? "This equipment has no higher level available." :
                    user.ForgeRefusal == "material not in the bag" ? "Please select materials from your bag again." :
                    "Check the equipment, materials and free space in your bag.");
                return false;
            }
            if (item.Gem1 != gem1) Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " is so lucky to make the first socket in his/her " + name));
            else if (item.Gem2 != gem2) Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " is so lucky to make the second socket in his/her " + name));
            user.SendMessage("SYSTEM", user.Name, item.StaticID == before ? "Failure! Your item failed to upgrade" :
                quality ? "SUCCESS! Your item's quality has been upgraded" : "Success! Your item's level has been upgraded", uint.MaxValue, ChatType.System);
            return item.StaticID != before;
        }

        private void OpenNativeSocket(uint uid, uint[] materials)
        {
            var item = user.NativeForgeItem(uid);
            if (item == null) return;
            // Of the two drills the one that the player put in the window; without a list the one he has.
            uint[] kinds = NativeKinds(materials);
            bool tough = kinds.Contains(Handler.ToughDrill) || kinds.Length == 0 && !user.HasItem(Handler.StarDrill, 7);
            string text; uint material; int count;
            bool second = item.Gem1 != 0, opened = false;
            if (item.Gem2 != 0) text = "This item already has dual sockets!";
            else if (!Handler.TryPlanNativeSocket(item, tough, out material, out count)) text = "This item cannot have sockets!";
            else if (kinds.Length > 0 && !kinds.Contains(material)) text = "Please put the right items in the window first!";
            else if (!user.HasItem(material, count)) text = "You must have at least " + count + " " + (material == Handler.DragonBall ? "DragonBall" : tough ? "ToughDrill" : "StarDrill") + (count > 1 ? "s!" : "!");
            else if (user.TryNativeOpenSocket(uid, tough, out opened)) text = !opened ? "The ToughDrill broke. A StarDrill is left of it." :
                second ? "You have added a second socket successfully!" : "You have added your first socket successfully!";
            else text = null;
            EndNativeForge(ItemAction.SocketEquipment, uid, opened, text);
        }

        // What the player put in the window. Only a kind that is really there may be used up.
        private uint[] NativeKinds(uint[] materials)
        {
            Structures.ItemInfo item;
            return materials.Select(m => user.Inventory.TryGetValue(m, out item) ? item.StaticID : 0u).ToArray();
        }

        // The client waits for the result of its Forging window: 1 for done, 0 for not done.
        private void EndNativeForge(ItemAction action, uint id, bool done, string text)
        {
            if (!user.CanAcceptSessionInput()) { user.Disconnect(false); return; }
            user.Send(new ItemPacket { Action = action, Id = id, Data1 = done ? 1u : 0u });
            user.SendMessage("SYSTEM", user.Name, text ?? "That could not be done now.", uint.MaxValue, ChatType.MessageBox);
        }

        private void ComposeNativeGems(uint gem)
        {
            uint price; string text = null; bool done = false;
            if (!user.Alive || !Handler.TryPlanNativeGems(gem, out price)) return;
            if (!user.HasItem(gem, Player.NativeGemCount)) text = "You must have " + Player.NativeGemCount + " gems of the same kind!";
            else if (user.Money < price) text = "You must have " + price + " silver!";
            else if (done = user.TryNativeComposeGems(gem, price)) text = "You have composed a " + Kernel.Itemtypes[gem + 1].Name + "!";
            EndNativeForge((ItemAction)ItemPacket.GemCompose, gem, done, text);
        }

        private void BlessNativeItem(uint uid, uint[] materials)
        {
            var item = user.NativeForgeItem(uid);
            if (!user.Alive || item == null) return;
            byte next; int gems; string text = null; bool done = false;
            if (!Handler.TryPlanNativeBless(item, out next, out gems)) text = item.Bless >= 7 ? "This item already has the highest blessing!" : "This item cannot be blessed!";
            else if (item.CurrentDura / 100 != item.MaximumDura / 100) text = "Please repair the item first!";
            else if (materials.Length > 0 && !NativeKinds(materials).Contains(Handler.SuperTortoise)) text = "Please put Super Tortoise Gems in the window first!";
            else if (!user.HasItem(Handler.SuperTortoise, gems)) text = "You must have at least " + gems + " Super Tortoise Gem" + (gems > 1 ? "s!" : "!");
            else if (done = user.TryNativeBless(uid)) text = "The damage you take is now reduced by " + next + "% more with this item!";
            if (done) user.SendToScreen(StringPacket.Create(StringAction.RoleEffect, "Aegis" + (next + 1) / 2, user.UID), true);
            EndNativeForge((ItemAction)ItemPacket.BlessItem, uid, done, text);
        }

        private void EnchantNativeItem(uint uid, uint gemUid)
        {
            var item = user.NativeForgeItem(uid); Structures.ItemInfo gem; int least, most;
            if (!user.Alive || item == null || !user.Inventory.TryGetValue(gemUid, out gem)) return;
            string text = !Handler.IsNativeForgeGear(item.StaticID) ? "This item cannot be enchanted!" : item.Enchant == 255 ? "This item already has the most HP!" :
                !Handler.TryNativeEnchantRange(gem.StaticID, out least, out most) ? "Please use a gem!" :
                item.CurrentDura / 100 != item.MaximumDura / 100 ? "Please repair the item first!" :
                user.TryNativeEnchant(uid, gemUid, Kernel.RandomNext(least, most + 1)) ? null : "That could not be done now.";
            if (!user.CanAcceptSessionInput()) user.Disconnect(false);
            else if (text != null) user.SendMessage("SYSTEM", user.Name, text, uint.MaxValue, ChatType.MessageBox);
        }

        // Original rules: a locked or suspicious item stays, a bound item is destroyed, anything else falls on the ground.
        private void DropNativeItem(uint uid)
        {
            Structures.ItemInfo item;
            if (!user.Alive || !user.Inventory.TryGetValue(uid, out item)) return;
            if (item.Suspicious || item.Locked) { user.SendSystemMsg("That item is locked."); return; }
            if (item.Free) user.RemoveItem(item);
            else if (!user.TryNativeGroundDrop(item, 0, false)) user.SendSystemMsg("You cannot drop that here.");
        }

        private void HandleNativePickup(byte[] frame)
        {
            uint uid;
            if (!Packet.GroundItem.TryDecodeNativePickup(frame, out uid) || !NativeRegistered() ||
                !user.FinishedLogin || !user.CanAcceptSessionInput() || user.Map == null) return;
            if (!user.ContainsFlag1(Effect1.Vortex)) user.AttackPacket = null;
            var ground = user.Map.Search<GroundItem>(uid);
            if (ground == null || ground.SettlementPending || ground.TrapLook != 0) return;
            if (!ground.CanLoot(user.UID))
            {
                user.SendMessage("SYSTEM", user.Name, "This item is not yours. Please wait a while before picking it up.", 0xffffff, ChatType.System);
                return;
            }
            if (Calculations.Movement.Distance(user.X, user.Y, ground.X, ground.Y) > 1) return;
            if (user.Inventory.Count > 39 && ground.MoneyValue < 1)
            {
                user.SendMessage("SYSTEM", user.Name, "Your inventory is full", 0xffffff, ChatType.System);
                return;
            }
            if (ground.MoneyValue < 1 && ground.Information != null && Structures.ClosedClasses.Item(ground.Information.StaticID) && !Structures.ClosedClasses.Open(user))
            { user.SendSystemMsg("This item belongs to a class that this server does not have."); return; }
            if (!user.TryNativeGroundPickup(ground)) return;
            user.SendMessage("SYSTEM", user.Name, ground.MoneyValue > 0 ? "Looted " + ground.MoneyValue + " silvers" :
                "You received a(n) " + ground.Information.PickupName + " ", uint.MaxValue, ChatType.System);
        }

        private void MoveNativeWarehouseMoney(ItemPacket request, bool deposit)
        {
            lock (nativeNpcGate)
                if (NativeWarehouseAuthorized(request.Id)) user.TryNativeWarehouseMoney(request.Data1, deposit);
            if (!user.CanAcceptSessionInput()) user.Disconnect(false);
        }

        private bool NativeNpcNearby(ILocatableObject npc)
        {
            return npc != null && NativeRegistered() && user.CanAcceptSessionInput() &&
                user.FinishedLogin && user.Alive && user.Map != null &&
                Player.NativeDialogRole(npc) && object.ReferenceEquals(npc.Map, user.Map) &&
                object.ReferenceEquals(user.Map.Search(npc.UID), npc) &&
                Math.Abs((long)npc.Location.X - user.X) <= 18 && Math.Abs((long)npc.Location.Y - user.Y) <= 18;
        }

        // Only a fully published dialog from this synchronous NPC invocation
        // may accept answers. A failed frame invalidates this invocation.
        internal void RecordNativeDialogOutput(byte[] frame, bool sent)
        {
            if (System.Threading.Volatile.Read(ref nativeNpcDispatchThread) !=
                System.Threading.Thread.CurrentThread.ManagedThreadId || nativeDialogNpc == null) return;
            if (!sent || frame == null || frame.Length < 28)
            {
                nativeNpcPublicationFailed = true;
                nativeNpcOptions.Clear();
                nativeNpcReady = false;
                return;
            }
            if (nativeNpcPublicationFailed) return;
            var action = (DialogAction)frame[15];
            if ((action == DialogAction.Link || action == DialogAction.Edit) && frame[14] != 255)
                nativeNpcOptions.Add(frame[14]);
            if (action == DialogAction.Create) nativeNpcReady = true;
        }

        private void DispatchNativeNpc(ILocatableObject npc, byte option, string input)
        {
            nativeNpcOptions.Clear();
            nativeNpcReady = false;
            nativeNpcPublicationFailed = false;
            nativeDialogNpc = npc;
            user.NpcInputBox = input;
            System.Threading.Volatile.Write(ref nativeNpcDispatchThread,
                System.Threading.Thread.CurrentThread.ManagedThreadId);
            try { Handler.Npc(user, npc.UID, option); }
            finally { System.Threading.Volatile.Write(ref nativeNpcDispatchThread, 0); }
        }

        // 5987 VIP Rights sends 2031 for 12 even away from any NPC (27 Dec, maps 1000 and 1004).
        internal static bool VipWindowOpen(uint uid, bool near)
        {
            return uid == 12 && !near;
        }

        private void HandleNativeNpcOpen(byte[] frame)
        {
            lock (nativeNpcGate)
            {
                shareFriend = 0;
                nativeNpcOptions.Clear();
                nativeNpcReady = false;
                nativeDialogNpc = null;
                uint uid;
                if (user.Map == null || !RequestNpc.TryDecodeNativeOpen(frame, out uid))
                { Console.WriteLine("NATIVE_NPC open_not_understood size={0}", frame.Length); return; }
                var npc = user.Map.Search(uid);
                bool near = NativeNpcNearby(npc);
                Console.WriteLine("NATIVE_NPC open uid={0} map={1} near={2}", uid, user.MapID, near);
                if (VipWindowOpen(uid, near) && NativeRegistered() && user.FinishedLogin && user.CanAcceptSessionInput())
                {
                    user.ShowVip();
                    user.TellVipTime();
                    return;
                }
                if (!near) return;
                DispatchNativeNpc(npc, 0, string.Empty);
            }
        }

        // 5987 0x748905 builds 2219, 0x748A9A reads time, stage and group.
        // Canyon ElitePkGroupTournament.SendRankingAsync and MsgElitePKGameRankInfo.
        // Only the tournament finalizer supplies these arrays, in finishing order.
        internal static byte[] EliteStandings(int group, uint[] ids, uint[] meshes, string[] names)
        {
            if (group < 0 || group > 3 || ids.Length > 8 ||
                meshes.Length != ids.Length || names.Length != ids.Length)
                throw new ArgumentException();
            var seen = new HashSet<uint>();
            var data = new byte[32 + 8 * 36 + 8];
            using (var writer = new BinaryWriter(new MemoryStream(data)))
            {
                writer.Write((ushort)(data.Length - 8));
                writer.Write((ushort)2223);
                writer.Write(0);
                writer.Write(group);
                writer.Write(0);
                writer.Write(8);
                for (int i = 0; i < 8; i++)
                {
                    writer.BaseStream.Position = 32 + 36 * i;
                    writer.Write(i);
                    if (i >= ids.Length) continue;
                    if (ids[i] == 0 || !seen.Add(ids[i]) || string.IsNullOrEmpty(names[i]))
                        throw new ArgumentException();
                    var name = System.Text.Encoding.GetEncoding(1252).GetBytes(names[i]);
                    if (name.Length > 16) throw new ArgumentException();
                    writer.Write(name);
                    writer.BaseStream.Position = 52 + 36 * i;
                    writer.Write(meshes[i]);
                    writer.Write(ids[i]);
                }
            }
            return data;
        }

        internal static void SaveEliteStandings(string directory, int group, uint[] ids, uint[] meshes, string[] names)
        {
            if (ids.Length == 0) throw new ArgumentException();
            var data = EliteStandings(group, ids, meshes, names);
            var path = Path.Combine(directory, "ElitePk-" + group + ".rank");
            var temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(temp, data);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { File.Delete(temp); }
        }

        internal static byte[] ReadEliteStandings(string directory, byte[] request)
        {
            if (request == null || request.Length < 40 || BitConverter.ToUInt16(request, 0) != request.Length - 8 ||
                BitConverter.ToUInt16(request, 2) != 2223 || BitConverter.ToInt32(request, 4) != 0)
                return null;
            int group = BitConverter.ToInt32(request, 8);
            if (group < 0 || group > 3) return null;
            var empty = EliteStandings(group, new uint[0], new uint[0], new string[0]);
            var path = Path.Combine(directory, "ElitePk-" + group + ".rank");
            try
            {
                if (!File.Exists(path)) return empty;
                var saved = File.ReadAllBytes(path);
                if (saved.Length != empty.Length) return null;
                for (int i = 0; i < 32; i++)
                    if (saved[i] != empty[i]) return null;
                return saved;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // Canyon MsgPkEliteMatchInfo.RequestInformation between tournaments.
        internal static byte[] IdleElitePkStatus(byte[] request)
        {
            if (request == null || request.Length != 132 || BitConverter.ToUInt16(request, 0) != 124 ||
                BitConverter.ToUInt16(request, 2) != 2219 || BitConverter.ToUInt16(request, 4) != 4 ||
                BitConverter.ToUInt16(request, 14) > 3)
                return null;

            var reply = new byte[132];
            Buffer.BlockCopy(request, 0, reply, 0, 6);
            reply[14] = request[14]; // Top8Ranking (0), no countdown or matches
            return reply;
        }

        // 5987 builders 74D9DD/74E116, action 3 readers 74DB79/74E280.
        internal static byte[] IdleTeamPkStatus(byte[] request)
        {
            if (request == null || request.Length != 186 || BitConverter.ToUInt16(request, 0) != 178 ||
                BitConverter.ToUInt16(request, 4) != 3 || BitConverter.ToUInt16(request, 14) > 3)
                return null;
            ushort type = BitConverter.ToUInt16(request, 2);
            if (type != 2232 && type != 2252) return null;

            var reply = new byte[186];
            Buffer.BlockCopy(request, 0, reply, 0, 6);
            reply[14] = request[14]; // Empty bracket, no countdown
            return reply;
        }

        // 5987 file 362FE0 builds 1063, 3636F9 reads action 10: page 10, count 14, total 18.
        // Canyon MsgSelfSynMemAwardRank returns an event it does not have (3, Cross-Server CTF) without entries.
        internal static byte[] NoCrossServerRewards(byte[] request)
        {
            if (request == null || request.Length != 100 || BitConverter.ToUInt16(request, 0) != 92 ||
                BitConverter.ToUInt16(request, 2) != 1063 || BitConverter.ToUInt16(request, 4) != 10 ||
                BitConverter.ToUInt32(request, 6) != 3)
                return null;
            var reply = new byte[100];
            Buffer.BlockCopy(request, 0, reply, 0, 14);
            return reply;
        }

        internal static string GuildRelationError(int action, bool allied, bool reciprocal, bool enemy)
        {
            switch ((GuildAction)action)
            {
                case GuildAction.SetAlly:
                case GuildAction.Unknown23:
                    if (allied && reciprocal) return "Your guilds are already allies.";
                    break;
                case GuildAction.ClearAlly:
                    if (!allied && !reciprocal) return "Your guilds are not allies.";
                    break;
                case GuildAction.SetEnemy:
                    if (enemy) return "That guild is already on your enemy list.";
                    if (allied || reciprocal) return "End the alliance before adding this enemy.";
                    break;
            }
            return null;
        }

        // 5987 file 1BDA30 requests event 1/action 9. 363681 reads count at 14,
        // rows at 30, stride 36. 32FF24 and Canyon StaticRewardUI agree on fields.
        // Called under Settlement. Keep only wire values after a win, never player references.
        internal static byte[] CtfStandings(Capture_The_Flag.Handler match)
        {
            var teams = new[] { match.Red, match.Blue, match.White, match.Black }
                .Where(t => t != null).OrderByDescending(t => t.Score).ToArray();
            var reply = new byte[30 + teams.Length * 36 + 8];
            BitConverter.GetBytes((ushort)(reply.Length - 8)).CopyTo(reply, 0);
            BitConverter.GetBytes((ushort)1063).CopyTo(reply, 2);
            reply[4] = 9;
            reply[6] = 1;
            BitConverter.GetBytes(teams.Length).CopyTo(reply, 14);
            int offset = 30;
            foreach (var team in teams)
            {
                Encoding.ASCII.GetBytes(team.TeamName.ToString()).CopyTo(reply, offset);
                BitConverter.GetBytes(team.Score).CopyTo(reply, offset + 16);
                BitConverter.GetBytes(team.Members.Count).CopyTo(reply, offset + 20);
                // Albetros pays EXP, so the silver and CP fields stay zero.
                offset += 36;
            }
            return reply;
        }

        internal static byte[] LocalCtfList(byte[] request, Capture_The_Flag.Handler match)
        {
            if (request == null || request.Length != 100 || BitConverter.ToUInt16(request, 0) != 92 ||
                BitConverter.ToUInt16(request, 2) != 1063 || BitConverter.ToUInt32(request, 6) != 1)
                return null;
            switch (BitConverter.ToUInt16(request, 4))
            {
                case 9:
                    if (match != null)
                        lock (match.Settlement)
                            if (!match.Ended && !match.WaitingPeriod && match.Red != null && match.Blue != null)
                                return CtfStandings(match);
                    var last = Capture_The_Flag.Handler.LastStandings;
                    if (last != null) return (byte[])last.Clone();
                    break;
                // Canyon SubmitSetMeed, SubmitMeedHistory and current guild exploits:
                // no guild pool or guild contributions in the Albetros team event.
                case 0: case 1: case 8: break;
                default: return null;
            }
            var empty = new byte[100];
            Buffer.BlockCopy(request, 0, empty, 0, 10);
            return empty;
        }

        // Canyon MsgSelfSynMemAwardRank event 1. Albetros Finish pays teams directly.
        internal static string LocalGuildRewards(byte[] request, string winner)
        {
            if (request == null || request.Length != 100 || BitConverter.ToUInt16(request, 0) != 92 ||
                BitConverter.ToUInt16(request, 2) != 1063 || BitConverter.ToUInt32(request, 6) != 1)
                return null;
            switch (BitConverter.ToUInt16(request, 4))
            {
                case 0: case 1: case 8: case 9:
                    return "CTF awards EXP directly: 1 ExpBall for winners, half for other players. No guild prize pool. " +
                        (string.IsNullOrEmpty(winner) ? "Guild War has no winner yet." :
                         "Guild War winner: " + winner + ". Its leader and deputies receive titles.");
                case 3: case 4: case 5:
                    return "CTF awards EXP directly. You cannot pledge guild silver or CPs. No funds were taken.";
                default: return null;
            }
        }

        // Canyon MsgRank: 30000002 red roses, then 100 more for each kind; 400 more are the gifts for men, which this server does not have.
        internal const uint FirstFlowerRank = 30000002;
        internal static int FlowerKind(uint rank)
        {
            for (int kind = 0; kind < 8; kind++) if (rank == FirstFlowerRank + (uint)kind * 100) return kind;
            return -1;
        }

        // Canyon MsgRank.Encode. 5987 file 3719CD reads mode 4, rank 8, count 16 and entries of 56 bytes from 24.
        internal static byte[] RankFrame(byte mode, uint rank, int total, byte page, int first, int count, uint[] ids, long[] amounts, string[] names)
        {
            var data = new byte[24 + count * 56 + 8];
            BitConverter.GetBytes((ushort)(data.Length - 8)).CopyTo(data, 0);
            BitConverter.GetBytes((ushort)1151).CopyTo(data, 2);
            data[4] = mode;
            BitConverter.GetBytes(rank).CopyTo(data, 8);
            BitConverter.GetBytes((ushort)total).CopyTo(data, 12);
            data[14] = page;
            BitConverter.GetBytes(count).CopyTo(data, 16);
            for (int i = 0; i < count; i++)
            {
                int at = 24 + i * 56, row = first + i;
                string name = names[row].Substring(0, Math.Min(15, names[row].Length));
                BitConverter.GetBytes(mode == 1 ? (long)row + 1 : 1L).CopyTo(data, at);
                BitConverter.GetBytes(amounts[row]).CopyTo(data, at + 8);
                BitConverter.GetBytes(ids[row]).CopyTo(data, at + 16);
                BitConverter.GetBytes(ids[row]).CopyTo(data, at + 20);
                Packets.WriteString(name, at + 24, data);
                Packets.WriteString(name, at + 40, data);
            }
            return data;
        }

        // The answers to one 1151: a page of ten (mode 1), or at login the own places (mode 2) between two mode 5.
        internal static List<byte[]> FlowerRankReplies(byte[] request, uint self, Func<int, Database.FlowerRank> ranking)
        {
            var replies = new List<byte[]>();
            if (request == null || request.Length != 88 || BitConverter.ToUInt16(request, 0) != 80 ||
                BitConverter.ToUInt16(request, 2) != 1151) return replies;
            if (request[4] == 1)
            {
                uint rank = BitConverter.ToUInt32(request, 8);
                int kind = FlowerKind(rank);
                if (kind < 0) return replies;
                var list = kind > 3 ? new Database.FlowerRank() : ranking(kind);
                if (list == null) return replies;
                int first = request[14] * 10, count = Math.Max(0, Math.Min(10, list.Ids.Length - first));
                replies.Add(RankFrame(1, rank, list.Ids.Length, request[14], first, count, list.Ids, list.Amounts, list.Names));
            }
            else if (request[4] == 2)
            {
                replies.Add(RankFrame(5, 0, 0, 0, 0, 0, null, null, null));
                for (int kind = 0; kind < 4; kind++)
                {
                    var list = ranking(kind);
                    int place = list == null ? -1 : Array.IndexOf(list.Ids, self);
                    if (place >= 0) replies.Add(RankFrame(2, FirstFlowerRank + (uint)kind * 100, 0, 0, place, 1, list.Ids, list.Amounts, list.Names));
                }
                replies.Add(RankFrame(5, 0, 0, 0, 0, 0, null, null, null));
            }
            return replies;
        }

        // NewGeneration 0x7C0A54 builds 44 bytes, 0x7C1360 reads honor and points.
        // Canyon TeamArenaQualifier.GetInitialPoints, before the first team match.
        internal static byte[] InitialTeamQualifierStats(byte[] request, int level, uint totalHonor, uint currentHonor)
        {
            if (request == null || request.Length != 52 || BitConverter.ToUInt16(request, 0) != 44 ||
                BitConverter.ToUInt16(request, 2) != 2245)
                return null;
            int points = level < 70 ? 0 : level < 90 ? 1500 : level < 100 ? 2200 :
                         level < 110 ? 2700 : level < 120 ? 3200 : 4000;
            var reply = new byte[52];
            Buffer.BlockCopy(request, 0, reply, 0, 4);
            // Unranked, not signed up. Only honor is shared with solo arena.
            BitConverter.GetBytes(totalHonor).CopyTo(reply, 28);
            BitConverter.GetBytes(currentHonor).CopyTo(reply, 32);
            BitConverter.GetBytes(points).CopyTo(reply, 36);
            return reply;
        }

        // 5987 0x7310D8 sends action 11 via 0x7B8B41. Branch 0x7B8F82 reads one byte.
        internal static byte[] NativeFlagStatus(byte[] request, bool active)
        {
            if (request == null || request.Length != 64 || BitConverter.ToUInt16(request, 0) != 56 ||
                BitConverter.ToUInt16(request, 2) != 2224 || BitConverter.ToUInt16(request, 4) != 11)
                return null;
            var reply = new byte[64];
            Buffer.BlockCopy(request, 0, reply, 0, 6);
            if (active) reply[8] = 1;
            return reply;
        }

        private void HandleNativeNpcAnswer(byte[] frame)
        {
            lock (nativeNpcGate)
            {
                byte option;
                string input;
                if (NpcReply.TryDecodeNativeInvitation(frame, out option))
                {
                    shareFriend = 0;
                    // Only the invitation to an event is open here; its script (8589) checks that one is about to start.
                    Handler.PlayJournal.Write(user, "invitation", "npc=" + user.LastNPC + " option=" + option + " event=" + Kernel.EventInProgress);
                    Handler.DispatchMatchInvitation(user, option, () =>
                    {
                        if (!user.Alive || !user.FinishedLogin || user.MapID == 1616 || user.JailEvent ||
                            !Handlers.WayBack.Jail(user.MapID) && user.RefuseJailed()) return;
                        nativeNpcOptions.Clear(); nativeNpcReady = false; nativeDialogNpc = null;
                        try { Handler.Npc(user, Handler.EventInvitation, option); }
                        finally { user.LastNPC = 0; }
                    });
                    return;
                }
                uint task;
                if (NpcReply.TryDecodeNativeTask(frame, out task, out input))
                {
                    // ini\ControlAction.ini of the client: 31100 is the button that removes a guild member (0x62EB6C).
                    Handler.PlayJournal.Write(user, "task", "id=" + task + " guild=" + user.GuildId);
                    if (task == 31100 && user.FinishedLogin) user.GuildAttribute.NativeKick(input);
                    return;
                }
                if (!NpcReply.TryDecodeNativeAnswer(frame, out option, out input))
                { Console.WriteLine("NATIVE_NPC answer_not_understood size={0} {1}", frame.Length, BitConverter.ToString(frame, 0, Math.Min(17, frame.Length))); return; }
                // The client sends 255 after every answer, before it has the next page, and when a page is closed.
                // Sharing has only one page. Preserve any newly offered NPC page.
                if (option == 255)
                {
                    shareFriend = 0;
                    return;
                }
                if (shareFriend != 0)
                {
                    AnswerFriendShare(option);
                    return;
                }
                Console.WriteLine("NATIVE_NPC answer uid={0} option={1} offered={2}", user.LastNPC, option,
                    nativeNpcReady && nativeNpcOptions.Contains(option));
                if (!NativeNpcNearby(nativeDialogNpc) ||
                    user.LastNPC != nativeDialogNpc.UID)
                {
                    nativeNpcOptions.Clear();
                    nativeNpcReady = false;
                    nativeDialogNpc = null;
                    return;
                }
                if (!nativeNpcReady || !nativeNpcOptions.Contains(option)) return;
                uint asked = nativeDialogNpc.UID; string before = Handler.NpcState(user);
                DispatchNativeNpc(nativeDialogNpc, option, input);
                Handler.PlayJournal.Write(user, "npc", "uid=" + asked + " option=" + option + (before == Handler.NpcState(user) ? " talked" : " CHANGED") + " job=" + user.Profession +
                    " level=" + user.Level + " money=" + user.Money + " cp=" + user.CP + " bag=" + user.Inventory.Count + " skills=" + user.Skills.Count);
            }
        }


        // Canyon MsgRank.QueryInfo -> MsgFlower.Encode, with the receiver's UID.
        internal static byte[] ReceivedFlowerFrame(uint owner, uint[] totals)
        {
            var data = new byte[68];
            BitConverter.GetBytes((ushort)60).CopyTo(data, 0);
            BitConverter.GetBytes((ushort)1150).CopyTo(data, 2);
            BitConverter.GetBytes(2u).CopyTo(data, 4);
            BitConverter.GetBytes(owner).CopyTo(data, 8);
            Buffer.BlockCopy(totals, 0, data, 16, 32);
            Packets.WriteString("TQServer", 60, data);
            return data;
        }

        internal static string FlowerSummary(string name, uint[] totals)
        {
            return name + " received (total/today): red roses " + totals[0] + "/" + totals[1] +
                ", white roses " + totals[2] + "/" + totals[3] + ", orchids " + totals[4] + "/" + totals[5] +
                ", tulips " + totals[6] + "/" + totals[7] + ".";
        }

        private uint flowerView;
        private DateTime flowerViewUntil;

        private void ShowReceivedFlowers(Player target)
        {
            if (target.Body / 1000 != 2) return;
            // Gear and status requests may accompany the same inspection.
            if (flowerView == target.UID && DateTime.UtcNow < flowerViewUntil) return;
            flowerView = target.UID;
            flowerViewUntil = DateTime.UtcNow.AddSeconds(2);
            var totals = Database.ReceivedFlowers(target.UID);
            if (totals == null) { user.TellAlways("Flower totals are unavailable. Please try again."); return; }
            if (target == user) user.Send(ReceivedFlowerFrame(target.UID, totals));
            else user.TellAlways(FlowerSummary(target.Name, totals));
        }

        internal static byte[] BouquetNotice(uint recipient, uint item, string from, string to, uint amount, uint kind)
        {
            // Canyon MsgFlower.Encode, SendFlower mode.
            byte[] data = new byte[68];
            BitConverter.GetBytes((ushort)60).CopyTo(data, 0);
            BitConverter.GetBytes((ushort)1150).CopyTo(data, 2);
            BitConverter.GetBytes(recipient).CopyTo(data, 8);
            BitConverter.GetBytes(item).CopyTo(data, 12);
            Packets.WriteString(from.Substring(0, Math.Min(16, from.Length)), 16, data);
            Packets.WriteString(to.Substring(0, Math.Min(16, to.Length)), 32, data);
            BitConverter.GetBytes(amount).CopyTo(data, 48);
            BitConverter.GetBytes(kind).CopyTo(data, 52);
            BitConverter.GetBytes(kind + 1u).CopyTo(data, 56);
            Packets.WriteString("TQServer", 60, data);
            return data;
        }

        internal static byte[] FlowerRain(uint anchor, uint kind, uint amount)
        {
            if (kind > 3 || (amount != 9 && amount != 99 && amount != 999)) return null;
            // 5987 ini/3DEffect.ini, in MsgFlower type order.
            string effect = new[] { "red", "white", "NEW", "tulip" }[kind] + "-flower-rain";
            return StringPacket.Create(StringAction.RoleEffect, effect, anchor);
        }

        private void ShowFlowerRain(Player target, uint kind, uint amount)
        {
            // A remote gift can have two separate audiences. Anchor the effect
            // on a visible character and show it once where the screens overlap.
            var shown = new HashSet<uint>();
            foreach (var anchor in new[] { target, user })
            {
                byte[] rain = FlowerRain(anchor.UID, kind, amount);
                if (rain == null) return;
                if (shown.Add(anchor.UID)) anchor.Send((byte[])rain.Clone());
                var map = anchor.Map;
                if (map == null) continue;
                foreach (var viewer in map.QueryScreen(anchor).OfType<Player>())
                    if (viewer.FinishedLogin && viewer.UsesNative5987Game && shown.Add(viewer.UID))
                        viewer.Send((byte[])rain.Clone());
            }
        }

        private void SendBouquet(uint recipient, uint item)
        {
            Player target;
            uint kind, amount;
            if (!Kernel.Clients.TryGetValue(recipient, out target) || !user.GiveBouquet(target, item, out kind, out amount))
            {
                Console.WriteLine("NATIVE_FLOWER refused sender={0} recipient={1} item={2}", user.UID, recipient, item);
                bool spent = item == 0 && Database.JournalCount(user.UID, "dailyroses:", Lottery.Today()) > 0;
                user.TellAlways(spent ? "You already sent today's free roses. Try again tomorrow." :
                    item == 0 ? "Cannot send free roses. Level 50+ men can send once a day to an online woman." : "Cannot send flowers. Choose an online female character and a valid bouquet. Sender must be male and level 50 or higher.");
                return;
            }
            Console.WriteLine("NATIVE_FLOWER done sender={0} recipient={1} item={2} kind={3} amount={4}", user.UID, recipient, item, kind, amount);
            if (item == 0) user.Send(Player.DailyRoseFrame(user.VipLevel, 1));
            string name = new[] { "red roses", "white roses", "orchids", "tulips" }[kind];
            byte[] notice = BouquetNotice(recipient, item, user.Name, target.Name, amount, kind);
            target.Send(notice);
            user.Send((byte[])notice.Clone());
            var flowerBefore = Player.NativeFlowerRankKeys(); // FLOWER2
            Database.RefreshFlowerRank((int)kind);
            var flowerAfter = Player.NativeFlowerRankKeys();
            var flowerMoved = new System.Collections.Generic.HashSet<uint>(flowerBefore.Keys); flowerMoved.UnionWith(flowerAfter.Keys);
            foreach (uint moved in flowerMoved)
            {
                uint was, now; flowerBefore.TryGetValue(moved, out was); flowerAfter.TryGetValue(moved, out now);
                Player shown;
                if (was != now && Kernel.Clients.TryGetValue(moved, out shown)) shown.RefreshFlowerRankAppearance();
            }
            var totals = Database.ReceivedFlowers(recipient);
            if (totals != null) target.Send(ReceivedFlowerFrame(recipient, totals));
            long total = totals == null ? Database.FlowerCount(recipient, "flower:" + kind + ":") : totals[kind * 2];
            target.SendSystemMsg(user.Name + " sent you " + amount + " " + name + (total >= amount ? ". Total " + name + ": " + total : "."));
            user.TellAlways("Sent " + amount + " " + name + " to " + target.Name + ".");
            if (item != 0)
            {
                if (amount == 999)
                    Kernel.SendToServer(new TalkPacket(ChatType.Center, user.Name + " sent 999 " + name + " to " + target.Name + "!"));
                ShowFlowerRain(target, kind, amount);
            }
        }

        internal static void CloseNativeBooth(PlayerShop shop, System.Action refresh)
        {
            if (shop == null || !shop.Vending) return;
            shop.StopVending();
            refresh(); // Rebuild the seller's view without the removed carpet.
        }

        // 5987 MsgName 0x7682B2 / 0x7685B4. Only the server supplies the name in the reply.
        private const uint DiceKing = 9999;
        // D30-DICELEDGER: where the faces come from. A regression may put fixed faces here; the server never does.
        internal static Func<int> DiceFace = () => CasinoOdds.Die();
        internal static bool IsDiceRequest(byte[] frame)
        {
            return frame != null && frame.Length >= 25 && BitConverter.ToUInt16(frame, 0) + 8 == frame.Length &&
                BitConverter.ToUInt16(frame, 2) == 1015 && BitConverter.ToUInt32(frame, 8) == DiceKing &&
                (frame[12] == (byte)StringAction.AddDicePlayer || frame[12] == (byte)StringAction.DeleteDicePlayer) &&
                frame[13] == 1 && frame[14] > 0 && frame[14] <= 16 && frame.Length == 25 + frame[14];
        }

        internal static Npc HallDiceKing(Map hall, Npc original)
        {
            if (hall.ID != 1858 || hall.DynamicID != hall.ID || original == null ||
                original.UID != DiceKing || hall.Search<Npc>(DiceKing) != null) return null;
            // Next free machine position on the CA3 entrance aisle. Keep the native window UID.
            return new Npc(69, 61, hall, DiceKing, original.ID, original.Mesh)
                { Flag = original.Flag, Name = original.Name };
        }

        private uint diceMap;
        private bool NearDiceKing()
        {
            if (!user.Alive || user.Map == null || user.Map.ID != user.Map.DynamicID ||
                (user.MapID != 1036 && user.MapID != 1858) || user.Map.ID != user.MapID ||
                (diceMap != 0 && diceMap != user.MapID)) return false;
            var npc = user.Map.Search<Npc>(DiceKing) as Npc;
            return npc != null && Calculations.Movement.Distance(user.X, user.Y, npc.Location.X, npc.Location.Y) <= 18;
        }

        // MsgDice 0x7CF63E, receive switch 0x7CF716. Start uses seconds at +5,
        // result reads the three faces at +16..18 and the client announces Big or Small.
        internal static byte[] DiceFrame(byte action, byte seconds, byte first, byte second, byte third)
        {
            var frame = new byte[28];
            frame[0] = 20;
            BitConverter.GetBytes((ushort)1113).CopyTo(frame, 2);
            frame[4] = action;
            frame[5] = seconds;
            BitConverter.GetBytes(DiceKing).CopyTo(frame, 8);
            frame[16] = first;
            frame[17] = second;
            frame[18] = third;
            return frame;
        }

        private static readonly object diceTable = new object();
        private static DateTime diceEnd;
        private static byte[] lastRoll;
        private readonly object diceSeat = new object();
        private DateTime watchingUntil;
        private bool sendCountdown;
        // Chips are promises only. A restart drops them without a debit or a refund to replay.
        // Only SettleDiceResult commits the net change after checking the full stake again.
        private sealed class DiceStake
        {
            internal readonly uint MapId;
            internal readonly uint[] Chips = new uint[2];
            internal DiceStake(uint mapId) { MapId = mapId; }
        }
        private static readonly Dictionary<PacketHandler, DiceStake> diceBets = new Dictionary<PacketHandler, DiceStake>();
        private static bool settlingDice;

        // Called under the same player currency lock as BetDice. Keep the chips
        // reserved until the round finishes, including while its SQL writes run.
        internal bool AllowsSilverSpin(uint afterLoss, uint afterJackpot)
        {
            lock (diceTable)
            {
                DiceStake stake;
                if (!diceBets.TryGetValue(this, out stake)) return true;
                var chips = stake.Chips;
                return DiceFunds(afterLoss, chips[0], chips[1]) && DiceFunds(afterJackpot, chips[0], chips[1]);
            }
        }

        // GUI.ini 262-1413/1414, 5987 VA 45EDE7/45EE48. Small through 10 (7D03FC).
        // Even money: https://co.99.com/facebook/guides/gamble.shtml
        private static bool DiceFunds(uint money, uint small, uint big)
        {
            // Require the full stake and room for either outcome, even at settlement.
            return (long)small + big <= money && money + Math.Abs((long)small - big) <= Common.MAX_USERMONEY;
        }

        internal static long DiceBalance(uint money, uint small, uint big, int first, int second, int third)
        {
            if (first < 1 || first > 6 || second < 1 || second > 6 || third < 1 || third > 6 ||
                !DiceFunds(money, small, big)) return -1;
            return money + CasinoOdds.DiceNet(small, big, first, second, third);
        }

        // MsgDice constructor 7D023E, place 768F66, retract 768C84 (5987 VAs).
        internal static bool DiceChip(byte[] frame)
        {
            if (frame == null || frame.Length != 28 || BitConverter.ToUInt16(frame, 0) != 20 ||
                BitConverter.ToUInt16(frame, 2) != 1113 || BitConverter.ToUInt32(frame, 8) != DiceKing ||
                frame[5] != 1 || frame[12] > 1) return false;
            uint amount = BitConverter.ToUInt32(frame, 16);
            return frame[4] == 2 ? amount != 0 :
                frame[4] == 0 && (amount == 100 || amount == 1000 || amount == 10000);
        }

        private void DiceNotice(string text)
        {
            user.SendMessage("SYSTEM", user.Name, text, uint.MaxValue, ChatType.System);
        }

        // Only a round result must get through even during the 500 ms message cooldown.
        private void DiceSettlementNotice(string text)
        {
            user.Send(new TalkPacket("SYSTEM", user.Name, text, string.Empty, uint.MaxValue, ChatType.System));
            user.lastTalk = Native.timeGetTime();
        }

        private void BetDice(byte[] frame)
        {
            lock (diceSeat)
            {
                if (!DiceChip(frame)) { DiceNotice("Use 100, 1000 or 10000 silver chips on Small or Big."); return; }
                if (!NearDiceKing() || !user.CanAcceptSessionInput() || user.Trade != null ||
                    (user.Shop != null && user.Shop.Vending))
                { DiceNotice("Stand near DiceKing while alive and finish trading first."); return; }
                string refusal = null;
                lock (user.DiceCurrencyGate)
                lock (diceTable)
                {
                    DiceStake stake;
                    if (!diceBets.TryGetValue(this, out stake)) stake = new DiceStake(diceMap);
                    var bets = stake.Chips;
                    byte side = frame[12];
                    uint amount = BitConverter.ToUInt32(frame, 16);
                    if (settlingDice || sendCountdown || watchingUntil != diceEnd || DateTime.UtcNow >= diceEnd)
                        refusal = "Wait for the next DiceKing countdown.";
                    else if (frame[4] == 2)
                    {
                        if (bets[side] != amount) refusal = "That stake has changed.";
                        else bets[side] = 0;
                    }
                    else
                    {
                        bets[side] += amount;
                        if (!DiceFunds(user.Money, bets[0], bets[1]))
                        {
                            bets[side] -= amount;
                            refusal = "Keep enough silver for all chips and room for the winnings.";
                        }
                        else diceBets[this] = stake;
                    }
                }
                // D29-DICE: side 0 is settled as Small and side 1 as Big; the log lets an owner report be checked.
                Handler.PlayJournal.Write(user, "dice", (frame[4] == 2 ? "cancel" : "bet") + " side=" + frame[12] +
                    " amount=" + BitConverter.ToUInt32(frame, 16) + " money=" + user.Money + (refusal != null ? " refused" : " done"));
                if (refusal != null) { DiceNotice(refusal); return; }
                // Receive actions 1 and 3 update both personal and table counters.
                var reply = DiceFrame((byte)(frame[4] + 1), 1, 0, 0, 0);
                reply[12] = frame[12];
                Buffer.BlockCopy(frame, 16, reply, 16, 4);
                user.Send(reply);
            }
        }

        // Close all bets before rolling. Never hold the table lock during persistence or sends.
        private static void CloseDiceRound()
        {
            KeyValuePair<PacketHandler, DiceStake>[] entries;
            byte[] roll;
            lock (diceTable)
            {
                if (settlingDice || diceEnd == DateTime.MinValue || DateTime.UtcNow < diceEnd) return;
                entries = diceBets.ToArray();
                roll = DiceFrame(6, 0, (byte)DiceFace(), (byte)DiceFace(), (byte)DiceFace());
                settlingDice = true;
            }
            int first = roll[16], second = roll[17], third = roll[18];
            int sum = first + second + third;
            var settled = new Dictionary<PacketHandler, Database.ItemMoveResult>();
            try
            {
                foreach (var entry in entries)
                {
                    var seat = entry.Key;
                    var b = entry.Value.Chips;
                    if (CasinoOdds.DiceNet(b[0], b[1], first, second, third) == 0) continue;
                    if (seat.NativeRegistered() && seat.user.MapID == entry.Value.MapId && seat.NearDiceKing())
                        settled[seat] = seat.user.SettleDiceResult(b[0], b[1], first, second, third);
                }
            }
            finally
            {
                lock (diceTable)
                {
                    diceBets.Clear();
                    lastRoll = roll;
                    diceEnd = DateTime.UtcNow.AddSeconds(30);
                    settlingDice = false;
                }
            }
            foreach (var entry in entries)
            {
                var seat = entry.Key;
                if (!seat.NativeRegistered()) continue;
                long net = CasinoOdds.DiceNet(entry.Value.Chips[0], entry.Value.Chips[1], first, second, third);
                Database.ItemMoveResult result;
                string outcome = DiceOutcome(net, settled.TryGetValue(seat, out result) ? (Database.ItemMoveResult?)result : null);
                bool staked = entry.Value.Chips[0] + entry.Value.Chips[1] != 0;
                // Only a known balance is sent: paid, even and rejected rounds; an unknown save sends nothing.
                bool shown = staked && DicePublishes(outcome) && seat.user.PublishDiceMoney();
                Handler.PlayJournal.Write(seat.user, "dice", "roll=" + first + "-" + second + "-" + third + " sum=" + sum +
                    " small=" + entry.Value.Chips[0] + " big=" + entry.Value.Chips[1] + " net=" + net + " money=" + seat.user.Money +
                    " " + outcome + (shown ? " shown" : " not_shown"));
                if (outcome == "unknown") { seat.DiceSettlementNotice("DiceKing could not confirm settlement. Check your balance."); continue; }
                if (outcome == "rejected") { seat.DiceSettlementNotice("DiceKing could not settle this round. Your silver did not change."); continue; }
                if (staked)
                    seat.DiceSettlementNotice("DiceKing rolled " + first + "-" + second + "-" + third +
                        " (" + sum + "). Silver change: " + net + ".");
            }
        }

        // D29-DICE: paid = the new balance is saved; even = nothing to save; rejected = nothing was saved;
        // unknown = the save may have happened, the session is quarantined and keeps its last shown balance.
        internal static string DiceOutcome(long net, Database.ItemMoveResult? result)
        {
            if (result == Database.ItemMoveResult.Committed) return "paid";
            if (net == 0) return "even";
            if (result == Database.ItemMoveResult.Indeterminate) return "unknown";
            return "rejected";
        }
        internal static bool DicePublishes(string outcome) { return outcome != "unknown"; }

        private void DiceRequest(bool join)
        {
            CloseDiceRound();
            lock (diceSeat)
            {
                if (!join || !NearDiceKing())
                {
                    lock (diceTable) if (!settlingDice) diceBets.Remove(this);
                    diceMap = 0;
                    watchingUntil = DateTime.MinValue;
                    sendCountdown = false;
                    user.Send(StringPacket.Create(StringAction.DeleteDicePlayer, user.Name, DiceKing));
                    if (join) user.SendMessage("SYSTEM", user.Name, "Stand near DiceKing in the Market or Poker Room while alive.", uint.MaxValue, ChatType.System);
                    return;
                }
                if (watchingUntil != DateTime.MinValue) return;
                diceMap = user.MapID;
                user.Send(StringPacket.Create(StringAction.AddDicePlayer, user.Name, DiceKing));
                DiceNotice("Small 4-10, Big 11-17. Triples lose both bets. Wins pay 1:1. Keep your silver and stay at the table. Leaving cancels bets.");
                ShowDiceRound();
            }
        }

        internal void TickDice()
        {
            lock (diceSeat) if (watchingUntil == DateTime.MinValue) return;
            CloseDiceRound();
            lock (diceSeat)
            {
                if (watchingUntil == DateTime.MinValue) return;
                if (!NativeRegistered() || !user.FinishedLogin || !NearDiceKing())
                {
                    DiceRequest(false);
                    return;
                }
                if (sendCountdown || DateTime.UtcNow >= watchingUntil) ShowDiceRound();
            }
        }

        private void ShowDiceRound()
        {
            byte[] result;
            byte seconds;
            lock (diceTable)
            {
                var now = DateTime.UtcNow;
                if (diceEnd == DateTime.MinValue) diceEnd = now.AddSeconds(30);
                if (settlingDice || now >= diceEnd)
                {
                    if (watchingUntil == DateTime.MinValue) { watchingUntil = now; sendCountdown = true; }
                    return;
                }
                result = watchingUntil != DateTime.MinValue && watchingUntil < diceEnd && !sendCountdown ? lastRoll : null;
                watchingUntil = diceEnd;
                seconds = (byte)Math.Ceiling((diceEnd - now).TotalSeconds);
            }
            // Starting the countdown clears the client's dice. Leave the result visible until the next tick.
            sendCountdown = result != null;
            if (result != null)
            {
                user.Send(DiceFrame(5, 0, 0, 0, 0));
                user.Send(result);
                return;
            }
            user.Send(DiceFrame(4, seconds, 0, 0, 0));
        }

        private bool NativeRegistered()
        {
            Player registered;
            return user.UID != 0 && Kernel.Clients.TryGetValue(user.UID, out registered) &&
                object.ReferenceEquals(registered, user);
        }
        internal static bool IsQualifiedPortalRequest(Player player, ushort x, ushort y)
        {
            return player != null && player.Map != null && player.FinishedLogin &&
                player.Alive && player.CanAcceptSessionInput() &&
                Calculations.Movement.Distance(player.X, player.Y, x, y) <= 2;
        }
        internal static bool IsWalkableSpawn(int width, int height, int x, int y, Func<int,int,bool> check)
        {
            if (width <= 0 || height <= 0 || x < 0 || y < 0 || x >= width || y >= height || check == null) return false;
            // Legacy DMap.Check indexes x * Width + y; reject invalid index as well.
            if ((long)x * width + y >= (long)width * height) return false;
            return check(x, y);
        }
        internal static bool TryBeginWorldInitialization(ref int state)
        {
            return System.Threading.Interlocked.CompareExchange(ref state, 1, 0) == 0;
        }
        // Resolve a dead character's city from server-side map metadata, never
        // from the login packet or the saved death tile.
        internal static bool TryResolveGuildWarDeath(uint sourceMap, out uint mapId, out ushort x, out ushort y)
        {
            if (sourceMap != 1038 || !GuildWar.Running)
                return TryResolveNativeDeathSpawn(sourceMap, out mapId, out x, out y);

            // Only the button and dead login reach here. A Water revives in place.
            Structures.MapStatus war;
            mapId = Handlers.WayBack.Out(6001, 0, out x, out y);
            return mapId == 6001 && Kernel.CQMAP.TryGetValue(sourceMap, out war) &&
                war.RebornMap == mapId && IsNativeRecoveryTile(mapId, x, y);
        }

        internal static bool TryResolveNativeDeathSpawn(uint sourceMap, out uint mapId, out ushort x, out ushort y)
        {
            Structures.MapStatus source, target;
            var maps = Kernel.CQMAP;
            if (sourceMap == 1010)
            {
                mapId = 1002; x = 300; y = 278;
                return maps.ContainsKey(mapId) && IsNativeRecoveryTile(mapId, x, y);
            }
            if (maps.TryGetValue(sourceMap, out source) && source.RebornMap != 0 &&
                maps.TryGetValue(source.RebornMap, out target) && target.MapID == source.RebornMap &&
                !target.ContainsFlag(MapTypeFlags.RecordDisable) &&
                (target.MapID == sourceMap || (target.MapID != 6000 && target.MapID != 6001 &&
                    !target.ContainsFlag(MapTypeFlags.PrisonMap))) &&
                target.StartX != 0 && target.StartY != 0 && IsNativeRecoveryTile(target.MapID, target.StartX, target.StartY))
            {
                mapId = target.MapID; x = target.StartX; y = target.StartY;
                return true;
            }
            mapId = Handlers.WayBack.Find(0, out x, out y);
            return maps.ContainsKey(mapId) && IsNativeRecoveryTile(mapId, x, y);
        }

        private static bool IsNativeRecoveryTile(uint mapId, ushort x, ushort y)
        {
            DMapLoader.DMap map;
            return mapId <= Int32.MaxValue &&
                Kernel.DmapHandler.Maps.TryGetValue((int)mapId, out map) && map != null &&
                IsWalkableSpawn(map.Width, map.Height, x, y, map.Check);
        }

        private static bool RecoverNativeDeathOnLogin(Player player)
        {
            if (!player.UsesNative5987Game || player.Health != 0) return true;
            if (player.FinishedLogin) return false;
            uint mapId; ushort x, y;
            if (player.Jailed)
            {
                mapId = Handlers.WayBack.Out(player.MapID, player.PreviousMap, out x, out y);
                if (!Handlers.WayBack.Jail(mapId) || !IsNativeRecoveryTile(mapId, x, y)) return false;
            }
            else if (!TryResolveGuildWarDeath(player.MapID, out mapId, out x, out y)) return false;
            player.MapID = mapId; player.X = x; player.Y = y;
            player.Health = 1;
            Console.WriteLine("NATIVE_DEATH_RELOG uid={0} map={1} x={2} y={3} hp={4}",
                player.UID, mapId, x, y, player.Health);
            return true;
        }

        private static string InvalidLoginPlace(uint mapId, ushort x, ushort y, bool savedLogin = false)
        {
            // D2. Elite signup belongs to the session, even on recordable room maps.
            if (mapId >= 2075 && mapId <= 2078) return "elite-waiting-room";
            if (mapId == 1616) return "waiting-room";
            if (mapId == 2060 || Kernel.EventMaps.Any(e => e.MapID == mapId)) return "event";
            Structures.MapStatus info;
            if (!Kernel.CQMAP.TryGetValue(mapId, out info)) return "unknown-map";
            if (info.ContainsFlag(MapTypeFlags.RecordDisable) && !(savedLogin && mapId == 1004))
                return "record-disabled";
            return IsNativeRecoveryTile(mapId, x, y) ? null : "unwalkable";
        }

        private static bool ResolveLoginPlace(ref uint mapId, ref ushort x, ref ushort y, uint previous, out string reason)
        {
            // D31-LOGIN1004. Only the saved login tile may override RecordDisable on 1004.
            // Death recovery runs first. Event exits and fallback destinations stay strict.
            reason = InvalidLoginPlace(mapId, x, y, true);
            if (reason == null) return true;
            if (reason == "elite-waiting-room") previous = Handlers.NewTwinCity.MapId;
            if (Handlers.WayBack.Prisoner(mapId, previous))
            {
                mapId = Handlers.WayBack.Out(mapId, previous, out x, out y);
                return Handlers.WayBack.Jail(mapId) && InvalidLoginPlace(mapId, x, y) == null;
            }
            mapId = Handlers.WayBack.Find(previous, out x, out y);
            if (InvalidLoginPlace(mapId, x, y) != null)
            {
                mapId = Handlers.NewTwinCity.MapId;
                x = 300; y = 278;
                if (InvalidLoginPlace(mapId, x, y) != null) return false;
            }
            return true;
        }

        internal static bool TrainingRoomAvailable()
        {
            return Kernel.CQMAP.ContainsKey(601) && IsNativeRecoveryTile(601, 61, 54);
        }

        private static bool ValidateWorldSpawn(Player player)
        {
            if (player.InTrainingRoom) return TrainingRoomAvailable();
            uint mapId = player.MapID;
            ushort x = player.X, y = player.Y;
            string reason;
            if (!ResolveLoginPlace(ref mapId, ref x, ref y, player.PreviousMap, out reason)) return false;
            if (reason == null) return true;
            Console.WriteLine("WORLD_SPAWN_RECOVERED uid={0} map={1} x={2} y={3} reason={4} to={5},{6},{7}",
                player.UID, player.MapID, player.X, player.Y, reason, mapId, x, y);
            player.LoginLocationNotice = string.Format("Your saved location was unavailable. You are now at {0} ({1}, {2}).",
                mapId == Handlers.NewTwinCity.MapId ? "Twin City" : "map " + mapId, x, y);
            player.MapID = mapId; player.X = x; player.Y = y;
            return true;
        }
        // Replay only the location decision, without loading accounts or changing saved positions.
        internal static void CheckTestLoginPlaces()
        {
            try
            {
                using (var connection = Database.OpenGroundConnection())
                {
                    if (connection.Database != "ce_cp03_native5987_test") return;
                    connection.Open();
                    int rows = 0, failed = 0, recovered = 0;
                    using (var query = connection.CreateCommand())
                    {
                        query.CommandText = "SELECT UID,Map,X,Y,PreviousMap FROM characters";
                        using (var reader = query.ExecuteReader())
                        while (reader.Read())
                        {
                            rows++;
                            uint map = Convert.ToUInt32(reader[1]);
                            ushort x = Convert.ToUInt16(reader[2]), y = Convert.ToUInt16(reader[3]);
                            string reason;
                            bool valid = ResolveLoginPlace(ref map, ref x, ref y, Convert.ToUInt32(reader[4]), out reason)
                                && InvalidLoginPlace(map, x, y, reason == null) == null;
                            if (!valid) failed++;
                            else if (reason != null) recovered++;
                            if (!valid || Convert.ToUInt32(reader[0]) == 10000044)
                                Console.WriteLine("LOGIN_PLACE_CHECK uid={0} valid={1} to={2},{3},{4}", reader[0], valid, map, x, y);
                        }
                    }
                    Console.WriteLine("LOGIN_PLACES_CHECKED rows={0} recovered={1} failed={2}", rows, recovered, failed);
                }
            }
            catch (Exception ex) { Console.WriteLine("LOGIN_PLACES_CHECK_FAILED " + ex.GetType().Name); }
        }

        internal static bool WaitingRoomExit(Player player, out uint map, out ushort x, out ushort y)
        {
            map = player.PreviousMapUSEINTOURNIES;
            x = player.PreviousX;
            y = player.PreviousY;
            if (Handlers.WayBack.Jail(map))
            {
                if (InvalidLoginPlace(map, x, y) == null) return true;
                map = Handlers.WayBack.Out(map, 0, out x, out y);
                return map == player.PreviousMapUSEINTOURNIES && InvalidLoginPlace(map, x, y) == null;
            }
            if (map != 1036 && !Handler.NativeMeetMapClosed(map) && InvalidLoginPlace(map, x, y) == null) return true;
            uint previous = map == 1036 ? (player.BeforeEventMarket ?? player.PreviousMap) : player.PreviousMap;
            map = Handlers.WayBack.Find(previous == 1036 ? 0u : previous, out x, out y);
            if (map != 1036 && InvalidLoginPlace(map, x, y) == null) return true;
            map = Handlers.NewTwinCity.MapId;
            x = 300; y = 278;
            return InvalidLoginPlace(map, x, y) == null;
        }

        // A portal request cannot choose a new tile. Retrace up to three accepted moves.
        private readonly Queue<Point> portalTrail = new Queue<Point>();
        private IMap trailMap;
        private ushort trailX, trailY;

        private bool MoveWithPortalHistory(Point destination)
        {
            var origin = new Point(user.X, user.Y);
            var map = user.Map;
            if (!user.TryTranslateNative(destination)) return false;
            if (trailMap != map || trailX != origin.X || trailY != origin.Y) portalTrail.Clear();
            portalTrail.Enqueue(origin);
            if (portalTrail.Count > 3) portalTrail.Dequeue();
            trailMap = map; trailX = user.X; trailY = user.Y;
            return true;
        }

        private bool RetreatFromPortal()
        {
            if (user.Map == trailMap && user.X == trailX && user.Y == trailY)
            {
                while (portalTrail.Count > 0)
                {
                    Point back = portalTrail.Dequeue();
                    ushort px, py;
                    if ((back.X == user.X && back.Y == user.Y) ||
                        !IsNativeRecoveryTile(user.MapID, (ushort)back.X, (ushort)back.Y) ||
                        Handlers.Portal.FindNearby(user.MapID, (ushort)back.X, (ushort)back.Y, out px, out py) ||
                        !user.TryTranslateNative(back)) continue;
                    break;
                }
            }
            portalTrail.Clear();
            return user.ReloadNativePlace(); // with or without a way back, the client shows its loading screen
        }

        internal static bool CanReadCreationFrame(byte[] packet)
        {
            return packet != null && packet.Length >= 100 &&
                BitConverter.ToUInt16(packet, 0) >= 92 &&
                BitConverter.ToUInt16(packet, 0) + 8 == packet.Length &&
                BitConverter.ToUInt16(packet, 2) == 1001 && packet[4] == 0;
        }
        // After ANSWER_OK the 5987 client sends its login request (1052) once more on the same connection
        // (0x60D7FF calls 0x7490FC) and shows "Loading" until that is answered. This connection has already used its
        // one-time handoff; nothing is taken from the repeated request, the account stays the one of the connection.
        internal static bool IsLoginAfterCreation(int state, bool exchanging, byte[] packet)
        {
            return state == 3 && CanDispatchGameFrame(0, exchanging, packet);
        }
        internal static bool TryConsumeCreation(ref int state)
        {
            return System.Threading.Interlocked.CompareExchange(ref state, 2, 1) == 1;
        }
        public PacketHandler(Player _user)
        {
            user = _user;
        }
        public void Split(byte[] packet)
        {
            if (packet == null)
                return;
            if (user == null)
                return;
        roleAgain:
            ushort Length = BitConverter.ToUInt16(packet, 0);
        if ((Length + 8) == packet.Length)
            {
                Packets.WriteString("TQServer", (packet.Length - 8), packet);
                Handle(packet);
                return;
            }
        else if ((Length + 8) > packet.Length)
            {
                return;
            }
            else
            {
                byte[] Packet = new byte[(Length + 8)];
                Buffer.BlockCopy(packet, 0, Packet, 0, (Length + 8));
                byte[] _buffer = new byte[(packet.Length - (Length + 8))];
                Buffer.BlockCopy(packet, (Length + 8), _buffer, 0, (packet.Length - (Length + 8)));
                packet = _buffer;
                Packets.WriteString("TQServer", (Packet.Length - 8), Packet);
                Handle(Packet);
                goto roleAgain;
            }
        }
        // Legacy 1052 envelope established by existing ConnectPacket and private handoff fixture.
        // Before a handoff only the exact legacy connection frame can reach the dispatcher.
        internal static bool CanDispatchGameFrame(uint uid, bool exchanging, byte[] packet)
        {
            if (exchanging || packet == null || packet.Length < 12) return false;
            int length = BitConverter.ToUInt16(packet, 0);
            if (length < 4 || length + 8 != packet.Length) return false;
            ushort type = BitConverter.ToUInt16(packet, 2);
            // Existing InteractPacket reader consumes bytes 0..39 of the declared body.
            // Reject truncated bodies before unsafe dispatch or interaction side effects.
            if (type == 1022 && length < 40) return false;
            return uid == 0 ? type == 1052 && length == 28 : type != 1052;
        }

        public unsafe void Handle(byte[] packet)
        {
            var combatScope = CombatDiagnostic.Begin(user, packet);
            try
            {
                if (!user.CanAcceptSessionInput() || !user.Client.Connected)
                    { CombatDiagnostic.Mark("RX", "session_gate_rejected"); return; }

                if (!user.FinishedLogin && packet.Length >= 4) user.TraceHandshake("frame_dispatch", BitConverter.ToUInt16(packet, 2), packet.Length);
                bool loginAfterCreation = user.UsesNative5987Game && user.UID != 0 && !user.FinishedLogin &&
                    IsLoginAfterCreation(System.Threading.Volatile.Read(ref characterCreationState), user.Exchanging, packet);
                if (!loginAfterCreation && !CanDispatchGameFrame(user.UID, user.Exchanging, packet))
                {
                    CombatDiagnostic.Mark("RX", "generic_frame_gate_rejected");
                    if (!user.FinishedLogin) user.TraceHandshake("frame_gate_rejected", packet.Length);
                    if (user.UID == 0) user.Client.Close();
                    return;
                }
                CombatDiagnostic.Mark("RX", "generic_frame_gate_passed");
                if (user.UsesNative5987Game && BitConverter.ToUInt16(packet, 2) == 1022)
                {
                    byte[] legacy = NativeRegistered() && user.FinishedLogin ? InteractPacket.DecodeNative(packet, user.UID) : null;
                    if (legacy == null)
                    {
                        CombatDiagnostic.Mark("DECODE", "native_frame_rejected");
                        if (packet.Length >= 26)
                            Console.WriteLine("NATIVE_1022_REFUSED size={0} action={1}", packet.Length, BitConverter.ToUInt16(packet, 24));
                        return;
                    }
                    packet = legacy;
                }

                fixed (byte* ptr = packet)
                {
                    var type = *((ushort*)(ptr + 2));
                    if (System.Threading.Volatile.Read(ref characterCreationState) != 0 && type != 1001 && !loginAfterCreation)
                    { CombatDiagnostic.Mark("RX", "character_creation_gate_rejected"); return; }
                    switch (type)
                    {
                        case 1128:
                            VipTravel(packet);
                            return;
                        #region 1001 Character creation
                        case 1001:
                            {
                                if (user.UID == 0 || user.FinishedLogin ||
                                    System.Threading.Volatile.Read(ref characterCreationState) != 1 || packet.Length < 13)
                                    return;
                                byte PacketType = packet[4];
                                switch (PacketType)
                                {
                                    case 0:
                                        {
                                            /// <summary>
                                            /// this is where the create button is clicked 
                                            /// </summary>
                                            #region Create
                                            try
                                            {
                                                if (!CanReadCreationFrame(packet)) return;
                                                CreatePlayerPacket msg = ptr;
                                                ushort asked = msg.Job;
                                                if (user.UsesNative5987Game) msg.Job = CreatePlayerPacket.NativeClass(asked);
                                                Console.WriteLine("CHARACTER_CREATION_REQUEST model={0} job={1} class={2}", msg.Model, asked, msg.Job);
                                                string requestedName = msg.FirstName;
                                                if (!Kernel.ValidChars.IsMatch(requestedName) || requestedName.Length < 3 || requestedName.Length >= 16 || Database.ReservedName(requestedName))
                                                {
                                                    user.SendPopupMsg("Invalid name!");
                                                    break;
                                                }

                                                if (!(msg.Model == 1003 || msg.Model == 1004 || msg.Model == 2001 || msg.Model == 2002))
                                                {
                                                    user.SendPopupMsg("Invalid model!");
                                                    break;
                                                }

                                                if (!(msg.Job == 10 || msg.Job == 20 || msg.Job == 40 || msg.Job == 50 || msg.Job == 60 || msg.Job == 100) || Structures.ClosedClasses.Job(msg.Job))
                                                {
                                                    user.SendPopupMsg(user.UsesNative5987Game ? "This server has Trojan, Warrior, Archer, Ninja and Taoist. Please choose one of them." : "Invalid job!");
                                                    break;
                                                }

                                                if (Database.NameExists(requestedName))
                                                {
                                                    user.SendPopupMsg("Name is in use!");
                                                    break;
                                                }
                                                // Reuse the earlier staged registration/re-login contract.
                                                if (!TryConsumeCreation(ref characterCreationState)) return;
                                                uint creationUid=user.UID;
                                                if(!Kernel.SessionLifecycle.TryBeginAdmission(creationUid,user)){user.Disconnect(false);return;}
                                                bool created = false;
                                                try
                                                {
                                                    created = user.Create(msg) && Database.CreatePlayer(user);
                                                    if (!created) user.SendPopupMsg("Character creation failed. Please log in again.");
                                                }
                                                finally
                                                {
                                                    Kernel.SessionLifecycle.EndAdmission(creationUid,user);
                                                    if (!created) user.Disconnect(false);
                                                }
                                                if (!created) return;
                                                if (user.UsesNative5987Game) System.Threading.Volatile.Write(ref characterCreationState, 3);
                                                user.Send(new TalkPacket("SYSTEM", "ALLUSERS", "ANSWER_OK", string.Empty, 0xffffff, ChatType.Register));
                                                if (!user.UsesNative5987Game) user.Disconnect(false);
                                                return;
                                            }
                                            catch (Exception X) { Console.WriteLine(X); }
                                            break;
                                            #endregion
                                        }
                                    case 1:
                                        {
                                            /// <summary>
                                            /// Disconnect/Remove the client 
                                            /// </summary>
                                            #region Disconnect if the client Clicked the back button
                                            if (TryConsumeCreation(ref characterCreationState)) user.Disconnect(false);
                                            return;
                                            #endregion
                                        }
                                }
                                break;
                            }
//                        case 1001: // character creation
//                            {
//                                CreatePlayerPacket msg = ptr;
//                                if (!new Regex("^[a-zA-Z0-9]{4,16}$").IsMatch(msg.FirstName)) // TODO: replace with _static_ regular expression
//                                {
//                                    user.SendPopupMsg("Invalid name!");
//                                    break;
//                                }

//                                if (!(msg.Model == 1003 || msg.Model == 1004 || msg.Model == 2001 || msg.Model == 2002))
//                                {
//                                    user.SendPopupMsg("Invalid model!");
//                                    break;
//                                }

//                                if (!(msg.Job == 10 || msg.Job == 20 || msg.Job == 40 || msg.Job == 50 || msg.Job == 60 || msg.Job == 100))
//                                {
//                                    user.SendPopupMsg("Invalid job!");
//                                    break;
//                                }

//                                if (Database.NameExists(msg.FirstName))
//                                {
//                                    user.SendPopupMsg("Name is in use!");
//                                    break;
//                                }

//                                if (user.Create(msg))
//                                {
//                                    if (Database.CreatePlayer(user))
//                                    {
//#warning CODE TO LOGIN AFTER CHARACTER CREATION GOES HERE
//                                        //user.DelayedActions.AddAction(DelayedActionType.ContinueLogin, new Action(() => user.Login()), 1000);
//                                        //Need to figure out what packet we are missing. Right now I'm sending Hero info, map enter, datetime. (the delay was because there was time gap between adding to db and being able to pull
//                                        //If it loads all data correctly (delay is added such as this), it logs in fine but shows no game interface. There must be another packet/subtype somewhere.

//                                        user.JustCreated = true;
//                                        user.Disconnect(false);//Should be able to just send Answer_OK and hero info packet to continue login!
//                                    }
//                                    else
//                                    {
//                                        Kernel.WriteLine("Failed to create character in database: id[{0}] name[{1}]",
//                                                         user.UID, user.Name);
//                                        user.Disconnect(false);
//                                    }
//                                }

//                                break;
//                            }
                        #endregion
                        #region 1004: Chat
                        case 1004:
                            {
                                TalkPacket received;
                                if (user.UsesNative5987Game)
                                {
                                    if (!NativeRegistered() || !user.FinishedLogin ||
                                        !TalkPacket.TryDecodeNativeGameplayChat(packet, out received))
                                    {
                                        if (System.Threading.Interlocked.Increment(ref nativeChatRejectTraceCount) <= 16)
                                            Console.WriteLine("NATIVE_CHAT_REJECT len={0} count={1} type={2}", packet.Length,
                                                packet.Length > 28 ? packet[28] : 0, packet.Length > 13 ? BitConverter.ToUInt16(packet, 12) : 0);
                                        return;
                                    }
                                    if (String.IsNullOrEmpty(received.Words)) return;
                                    received.Words = StripFlowerSign(received.Words); // FLOWER1
                                    if (System.Threading.Interlocked.Increment(ref nativeChatTraceCount) <= 32)
                                        Console.WriteLine("NATIVE_CHAT_RX type={0} slash={1}", (uint)received.Type, received.Words.StartsWith("/"));
                                    received.Speaker = user.Name;
                                    SetNativeAway(false);
                                    if (received.Words.StartsWith("/service ", StringComparison.OrdinalIgnoreCase))
                                    {
                                        received.Words = received.Words.Substring(9).Trim();
                                        received.Type = ChatType.Service;
                                    }
                                    else if (received.Words.StartsWith("/"))
                                    {
                                        var command = received.Words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                                        Handler.HandleNativeGmCommand(user, command, received.Type == ChatType.Talk || received.Type == ChatType.Ghost);
                                        break;
                                    }
                                }
                                else
                                {
                                    received = ptr;
                                    if (received.Words.StartsWith("/"))
                                    {
                                        Handler.HandleCommand(user, received.Words.Split(' '));
                                        break;
                                    }
                                }

                                if (user.UsesNative5987Game && received.Type == ChatType.Whisper && FriendShareRequest(received.Words))
                                {
                                    if (user.Alive) OpenFriendShare(received.Hearer);
                                    else SendNativeWhisperReply("Revive before sharing with friends.");
                                    return;
                                }
                                if (user.Health == 0 && received.Type != ChatType.Team && received.Type != ChatType.Service) // ghost
                                {
                                    received.Type = ChatType.Ghost;
                                    user.SendToScreen(received, false);
                                    return;
                                }

                                switch (received.Type)
                                {
                                    case ChatType.Talk:
                                        {
                                            user.SendToScreen(received, false);
                                            break;
                                        }
                                    case ChatType.Service:
                                        {
                                            if (string.IsNullOrWhiteSpace(received.Words)) break;
                                            bool delivered = false;
                                            foreach (var gm in Kernel.Clients.Values)
                                                if (gm.FinishedLogin && gm.Permission == PlayerPermission.GM)
                                                {
                                                    gm.Send(new TalkPacket(user.Name, gm.Name, received.Words, string.Empty, 0xffffffu, ChatType.Service));
                                                    delivered = true;
                                                }
                                            user.SendSystemMsg(delivered ? "Service message sent to the GM." : "No GM is online.");
                                            break;
                                        }
                                    case ChatType.World:
                                        {
                                            Kernel.SendToServer(received, user);
                                            if (Kernel.IrcBot.IsConnected) Kernel.SendIrcMessage("#HellmouthRevival", "{0}: {1}", received.Speaker, received.Words);
                                            user.NextWorldMsg = Native.timeGetTime().AddSeconds(15);
                                            Database.LogChat(received);
                                            break;
                                        }
                                    case ChatType.HawkMessage:
                                        if (user.Shop != null && user.Shop.Vending)
                                        { user.Shop.HawkMsg = received; user.SendToScreen(received, true); }
                                        break;
                                    case ChatType.Whisper:
                                        {
                                            if (user.UsesNative5987Game)
                                            {
                                                HandleNativeWhisper(received);
                                                break;
                                            }

                                            foreach (Player role in Kernel.Clients.Values)
                                                if (role != null && String.Equals(role.Name, received.Hearer, StringComparison.OrdinalIgnoreCase) && !String.IsNullOrEmpty(received.Hearer))
                                                {
                                                    received.HearerLookface = role.Mesh;
                                                    received.SpeakerLookface = user.Mesh;
                                                    Database.LogChat(received);
                                                    role.Send(received);

                                                    break;
                                                }

                                            break;
                                        }
                                    case ChatType.Friend:
                                        {
                                            user.SendToFriends(received);
                                            break;
                                        }
                                    case ChatType.Team:
                                        {
                                            var talking = user.Team;
                                            if (talking != null)
                                            {
                                                foreach (Player role in talking.All) // the leader too; the client of the speaker shows his own line itself
                                                    if (role != user) role.Send(received);
                                            }
                                            else if (user.EventTeam != null)
                                                foreach (Player role in user.EventTeam.Members)
                                                {
                                                    role.Send(received);
                                                }
                                            break;
                                        }
                                    case ChatType.Clan: Clans.Talk(user, received); break;
                                    case ChatType.Guild:
                                        {
                                            var guildId = user.GuildId;
                                            var guild = GuildManager.GetGuild(guildId);
                                            if (guild != null)
                                            {
                                                guild.BroadcastGuildMsg(received, user);
                                            }
                                            break;
                                        }
                                    default:
                                        {
                                            Kernel.WriteLine("unhandled chat type: " + received.Type);
                                            break;
                                        }
                                }
                                break;
                            }
                        #endregion
                        #region 1009: item usage/ping
                        case 1009:
                            {
                                if (user.UsesNative5987Game)
                                {
                                    byte[] reply;
                                    if (!NativeRegistered()) return;
                                    if (!ItemPacket.TryCreateNativePingReply(packet, user.UID, out reply))
                                    {
                                        HandleNativeItem(packet);
                                        return;
                                    }
                                    uint now = (uint)Environment.TickCount;
                                    if (nativePingSeen && unchecked(now - lastNativePing) < 500) return;
                                    nativePingSeen = true;
                                    lastNativePing = now;
                                    user.Send(reply);
                                    user.TraceHandshake("native_ping_reply", 27, packet.Length);
                                    return;
                                }
                                ItemPacket item = ptr;
                                switch (item.Action)
                                {
                                    #region Activate Weapon Accessory
                                    case ItemAction.ActivateAccessory:
                                        user.Send(item);
                                        break;
                                    #endregion
                                    #region Player Shops
                                    #region Add to Booth
                                    #region Gold Item
                                    case ItemAction.BoothAdd:
                                        {
                                            if (user.Shop == null || !user.Shop.Vending)
                                                return;
                                            if (user.Shop.Items.ContainsKey(item.Id))
                                                return;
                                            if (user.Inventory.ContainsKey(item.Id))
                                            {
                                                var toAdd = user.Inventory[item.Id];
                                                var saleItem = new SaleItem(toAdd, item.Data1, false);
                                                user.Shop.Items.Add(toAdd.UniqueID, saleItem);
                                                user.Send(item);
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region CP Item
                                    case ItemAction.BoothAddCP:
                                        {
                                            if (user.Shop == null || !user.Shop.Vending)
                                                return;
                                            if (user.Shop.Items.ContainsKey(item.Id))
                                                return;
                                            if (user.Inventory.ContainsKey(item.Id))
                                            {
                                                var toAdd = user.Inventory[item.Id];
                                                var saleItem = new SaleItem(toAdd, item.Data1, true);
                                                user.Shop.Items.Add(toAdd.UniqueID, saleItem);
                                                user.Send(item);
                                            }
                                            break;
                                        }
                                    #endregion
                                    #endregion
                                    #region Remove From Booth
                                    case ItemAction.BoothDelete:
                                        if (user.Shop != null && user.Shop.Vending)
                                        {
                                            if (user.Shop.Items.ContainsKey(item.Id))
                                            {
                                                user.Shop.Items.Remove(item.Id);
                                                user.Send(item);
                                            }
                                        }
                                        break;
                                    #endregion
                                    #region Buy From Booth
                                    case ItemAction.BoothBuy:
                                        {
                                            if (user.Inventory.Count > 39)
                                                return;
                                            var pts = user.Map.QueryScreen(user);
                                            foreach (var o in pts)
                                            {
                                                if (o is Player)
                                                {
                                                    var role = o as Player;
                                                    if (role == null)
                                                        continue;
                                                    if (role.UsesNative5987Game) continue;
                                                    if (role.Shop == null || role.Shop.Carpet == null)
                                                        continue;
                                                    if (!role.Shop.Items.ContainsKey(item.Id))
                                                        continue;
                                                    if (!role.Inventory.ContainsKey(item.Id))
                                                        continue;
                                                    bool bought = false;
                                                    //select item using what?...
                                                    var vI = role.Shop.Items[item.Id];
                                                    if (vI.CpCost)
                                                    {
                                                        if (user.CP < vI.Price)
                                                            return;
                                                        user.CP -= vI.Price;
                                                        role.CP += vI.Price;
                                                        bought = true;
                                                    }
                                                    else
                                                    {
                                                        if (user.Money < vI.Price)
                                                            return;
                                                        user.Money -= vI.Price;
                                                        role.Money += vI.Price;
                                                        bought = true;
                                                    }
                                                    if (bought)
                                                    {
                                                        user.Inventory.Add(vI.Item.UniqueID, vI.Item);
                                                        user.Send(Packet.ItemInfoPacket.Create(vI.Item, 1));
                                                        user.Send(item);


                                                        item.Action = ItemAction.BoothDelete;
                                                        role.Send(item);
                                                        item.Action = ItemAction.Remove;
                                                        role.Send(item);

                                                        role.Send(new Packet.TalkPacket(ChatType.System, user.Name + " has purchased your " + vI.Item.ItemtypeData.Value.Name + " for " + vI.Price + (vI.CpCost ? "CPs" : "Silvers")));

                                                        role.Shop.Items.Remove(vI.Item.UniqueID);
                                                        role.Inventory.Remove(vI.Item.UniqueID);
                                                        Database.ModifyItem(user.UID, "Owner", vI.Item.UniqueID);
                                                    }
                                                }
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region Request Player Shop
                                    case ItemAction.BoothQuery:
                                        {
                                            var pts = user.Map.QueryScreen(user);
                                            foreach (var o in pts)
                                            {
                                                if (o is Player)
                                                {
                                                    var role = o as Player;
                                                    if (role != null && role.Shop != null && role.Shop.Carpet != null && role.Shop.Carpet.UID == item.Id)
                                                    {
                                                        foreach (SaleItem si in role.Shop.Items.Values)
                                                        {
                                                            if (!role.Inventory.ContainsKey(si.Item.UniqueID))
                                                            { role.Shop.Items.Remove(si.Item.UniqueID); break; }
                                                            var z = Packet.ViewItem.Create(item.Id, si.Item);
                                                            z.Price = si.Price;
                                                            if (si.CpCost)
                                                                z.ViewType = 3;
                                                            else z.ViewType = 1;
                                                            user.Send(z);
                                                            
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                        break;
                                    #endregion
                                    #endregion
                                    #region Warehouses
                                    #region Check Warehouse Money
                                    case ItemAction.QueryMoneySaved:
                                        {
                                            item.Data1 = user.WarehouseMoney;
                                            user.Send(item);
                                            break;
                                        }
                                    #endregion
                                    #region Add Warehouse Money
                                    case ItemAction.SaveMoney:
                                        {
                                            if (user.Money < item.Data1)
                                                return;
                                            user.Money -= item.Data1;
                                            user.WarehouseMoney += item.Data1;
                                            Database.ModifyCharacter(user.Money, "Money", user.UID);
                                            Database.ModifyCharacter(user.WarehouseMoney, "WhMoney", user.UID);
                                            break;
                                        }
                                    #endregion
                                    #region Remove Warehouse Money
                                    case ItemAction.DrawMoney:
                                        {
                                            if (user.WarehouseMoney < item.Data1)
                                                return;
                                            user.WarehouseMoney -= item.Data1;
                                            user.Money += item.Data1;
                                            Database.ModifyCharacter(user.Money, "Money", user.UID);
                                            Database.ModifyCharacter(user.WarehouseMoney, "WhMoney", user.UID);
                                            break;
                                        }
                                    #endregion
                                    #endregion
                                    #region Repair All
                                    case ItemAction.RepairAll:
                                        {
                                            break;
                                        }
                                    #endregion
                                    #region Repair Item
                                    case ItemAction.Repair:
                                        {
                                            if (!user.Inventory.ContainsKey(item.Id))
                                                return;
                                            Structures.ItemInfo torepair = user.Inventory[item.Id];
                                            if (torepair.Suspicious)
                                                return;
                                            if (Calculations.Items.IsArrow(torepair.StaticID))
                                                return;
                                            if (torepair.CurrentDura > 0 && torepair.CurrentDura < torepair.MaximumDura)
                                            {

                                                uint cost = torepair.ItemtypeData.Value.Price;
                                                uint duraCost = (torepair.CurrentDura * cost) / torepair.MaximumDura;
                                                cost -= duraCost;
                                                if (user.Money < cost)
                                                    return;
                                                torepair.CurrentDura = torepair.MaximumDura;
                                                Database.ModifyItem(torepair.CurrentDura, "Dura", torepair.UniqueID);
                                                user.Send(Packet.ItemInfoPacket.Create(torepair, 3));
                                            }
                                            else if (torepair.CurrentDura == 0)
                                            {
                                                if (user.HasItem(1088001, 5))
                                                {
                                                    user.RemoveItem(1088001, 5);
                                                    torepair.CurrentDura = torepair.MaximumDura;
                                                    Database.ModifyItem(torepair.CurrentDura, "Dura", torepair.UniqueID);
                                                    user.Send(Packet.ItemInfoPacket.Create(torepair, 3));
                                                }
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region DB Upgrade
                                    case ItemAction.Improve:
                                        {
                                            if (!user.Alive)
                                                return;
                                            if (!user.Inventory.ContainsKey(item.Id))
                                                return;
                                            if (!user.Inventory.ContainsKey(item.Data1))
                                                return;
                                            Structures.ItemInfo toUpgrade = user.Inventory[item.Id];
                                            Structures.ItemInfo upgrader = user.Inventory[item.Data1];
                                            if (upgrader.StaticID != 1088000)//db
                                                return;
                                            if (toUpgrade.StaticID % 10 == 9)//already super
                                                return;
                                            user.RemoveItem(upgrader);
                                            uint newID = toUpgrade.StaticID;
                                            if (newID % 10 < 5)
                                                newID += 5 - newID % 10;
                                            newID += 1;
                                            if (Calculations.Items.TypeOfItem(newID) != Calculations.Items.TypeOfItem(toUpgrade.StaticID))
                                                return;
                                            if (Calculations.Items.LevelOfItem(newID) != Calculations.Items.LevelOfItem(toUpgrade.StaticID))
                                                return;
                                            if (!Calculations.Damage.PercentSuccess(Calculations.Items.QualityChance(toUpgrade.StaticID)))                                               
                                                {
                                                    toUpgrade.CurrentDura /= 2;
                                                    Database.ModifyItem(toUpgrade.CurrentDura, "Dura", toUpgrade.UniqueID);
                                                    user.Send(Packet.ItemInfoPacket.Create(toUpgrade, 3));
                                                    user.SendMessage("SYSTEM", user.Name, "Failure! Your item failed to upgrade", uint.MaxValue, ChatType.System);
                                                    return;
                                                }
                                            if (Kernel.Itemtypes.ContainsKey(newID))
                                            {
                                                if (toUpgrade.Gem1 == 0 && Calculations.Damage.PercentSuccess(1.5))
                                                {
                                                    toUpgrade.Gem1 = 255;
                                                    Database.ModifyItem(255, "Soc1", toUpgrade.UniqueID);
                                                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " is so lucky to make the first socket in his/her " + toUpgrade.ItemtypeData.Value.Name));
                                                }
                                                else if (toUpgrade.Gem2 == 0 && Calculations.Damage.PercentSuccess(.9))
                                                {
                                                    toUpgrade.Gem2 = 255;
                                                    Database.ModifyItem(255, "Soc2", toUpgrade.UniqueID);
                                                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " is so lucky to make the second socket in his/her " + toUpgrade.ItemtypeData.Value.Name));
                                                }
                                                toUpgrade.StaticID = newID;
                                                toUpgrade.ItemtypeData = Kernel.Itemtypes[newID];
                                                Database.ModifyItem(toUpgrade.StaticID, "ID", toUpgrade.UniqueID);
                                                user.Inventory[toUpgrade.UniqueID] = toUpgrade;
                                                user.Send(Packet.ItemInfoPacket.Create(toUpgrade, 3));
                                                user.SendMessage("SYSTEM", user.Name, "SUCCESS! Your item's quality has been upgraded", uint.MaxValue, ChatType.System); return;
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region Meteor Upgrade
                                    case ItemAction.Uplev:
                                        {
                                            if (!user.Alive)
                                                return;
                                            if (!user.Inventory.ContainsKey(item.Id))
                                                return;
                                            if (!user.Inventory.ContainsKey(item.Data1))
                                                return;
                                            Structures.ItemInfo toUpgrade = user.Inventory[item.Id];
                                            Structures.ItemInfo upgrader = user.Inventory[item.Data1];
                                            if (upgrader.StaticID != 1088001 && upgrader.StaticID != 1088002)//met or met tear
                                                return;
                                            if (toUpgrade.ItemtypeData.Value.Requirements.Level >= 120)
                                            { user.SendMessage("SYSTEM", user.Name, "Cannot upgrade past level 120.", uint.MaxValue, ChatType.System); return; }
                                            user.RemoveItem(upgrader);
                                            if (!Calculations.Damage.PercentSuccess(Calculations.Items.Chance(toUpgrade.StaticID)))
                                            {
                                                toUpgrade.CurrentDura /= 2;
                                                Database.ModifyItem(toUpgrade.CurrentDura, "Dura", toUpgrade.UniqueID);
                                                user.Send(Packet.ItemInfoPacket.Create(toUpgrade, 3));
                                                user.SendMessage("SYSTEM", user.Name, "Failure! Your item failed to upgrade", uint.MaxValue, ChatType.System);
                                                return;
                                            }
                                            uint newID = toUpgrade.StaticID + 10;
                                            int loop = 4;
                                            while (!Kernel.Itemtypes.ContainsKey(newID))
                                            {
                                                newID += 10;
                                                loop--;
                                                if (loop <= 0)
                                                    break;
                                            }
                                            if (Calculations.Items.TypeOfItem(newID) != Calculations.Items.TypeOfItem(toUpgrade.StaticID))
                                                return;
                                            if (Calculations.Items.TypeOfItem(newID) == Calculations.Items.TypeOfItem(toUpgrade.StaticID))
                                            {
                                                toUpgrade.StaticID = newID;
                                                if (toUpgrade.Gem1 == 0 && Calculations.Damage.PercentSuccess(.5))
                                                {
                                                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " is so lucky to make the first socket in his/her " + toUpgrade.ItemtypeData.Value.Name));
                                                    toUpgrade.Gem1 = 255;
                                                    Database.ModifyItem(255, "Soc1", toUpgrade.UniqueID);
                                                }
                                                else if (toUpgrade.Gem2 == 0 && Calculations.Damage.PercentSuccess(.3))
                                                {
                                                    toUpgrade.Gem2 = 255;
                                                    Database.ModifyItem(255, "Soc2", toUpgrade.UniqueID);
                                                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " is so lucky to make the second socket in his/her " + toUpgrade.ItemtypeData.Value.Name));
                                                }
                                                toUpgrade.ChangeItemtype(newID);
                                                user.Inventory[toUpgrade.UniqueID] = toUpgrade;
                                                user.Send(Packet.ItemInfoPacket.Create(toUpgrade, 3));
                                                user.SendMessage("SYSTEM", user.Name, "Sucecess! Your item's level has been upgraded", uint.MaxValue, ChatType.System);
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region Request Item Tooltip
                                    case ItemAction.RequestItemTooltip:
                                        {
                                            //user.Send(Database.PullItemTooltip(item.Id));
                                            break;
                                        }
                                    #endregion
                                    #region Shops
                                    #region Buy from Shop
                                    case ItemAction.Buy:
                                        if (!user.Alive)
                                            return;
                                        Handler.BuyFromShop(item, user);
                                        break;
                                    #endregion
                                    #region Sell to Shop
                                    case ItemAction.Sell:
                                        if (!user.Alive)
                                            return;
                                        Handler.SellToShop(item, user);
                                        break;
                                    #endregion
                                    #endregion
                                    #region Unequip Item
                                    case ItemAction.Unequip:
                                        UnequipItem(item);
                                        break;
                                    #endregion
                                    #region Use/Equip Item
                                    case ItemAction.Use:
                                        UseOrEquipItem(item);
                                        break;
                                    #endregion
                                    #region Drop Item
                                    case ItemAction.Drop:
                                        if (user.Inventory.ContainsKey(item.Id))
                                        {
                                            if (!user.Alive)
                                                return;
                                            Structures.ItemInfo dropItem = user.Inventory[item.Id];
                                            if (dropItem.Suspicious || dropItem.Locked )                                            
                                                return;
                                            if (dropItem.Free)
                                            {
                                                user.RemoveItem(dropItem);
                                                break;
                                            }
                                            
                                                Point toDrop = Calculations.Movement.FindItemLoc(user);
                                                GroundItem gi = new GroundItem(dropItem, (ushort) toDrop.X, (ushort) toDrop.Y, Kernel.Maps[user.Map.ID],0);
                                                user.SendToScreen(Packet.GroundItem.Create(gi, 1), true);                                            
                                            user.RemoveItem(dropItem, user.Inventory[item.Id].Amount);
                                        }
                                        break;
                                    #endregion
                                    #region Ping
                                    case ItemAction.Ping:
                                        user.Send(item);
                                        break;
                                    #endregion
                                    #region Socket Equipment (market)
                                    case ItemAction.SocketEquipment:
                                        {
                                            if (!user.Inventory.ContainsKey(item.Id))
                                                return;
                                            Structures.ItemInfo toUpgrade = user.Inventory[item.Id];
                                            if (toUpgrade.StaticID < 410003 || toUpgrade.StaticID > 610439)
                                            {
                                                user.SendMessage("SYSTEM", user.Name, "You can only socket weapons!", uint.MaxValue, ChatType.MessageBox);
                                                return;
                                            }
                                            if (toUpgrade.Gem1 == 0 && toUpgrade.Gem2 == 0)
                                            {
                                                if (!user.HasItem(1088000))
                                                {
                                                    user.SendMessage("SYSTEM", user.Name, "You must have at least one DragonBall!", uint.MaxValue, ChatType.MessageBox);
                                                    return;
                                                }
                                                user.RemoveItem(1088000, 1);
                                                toUpgrade.Gem1 = 255;
                                                Database.ModifyItem(toUpgrade.Gem1, "Soc1", toUpgrade.UniqueID);
                                                user.Inventory[toUpgrade.UniqueID] = toUpgrade;
                                                user.Send(Packet.ItemInfoPacket.Create(toUpgrade, 3));
                                                user.SendMessage("SYSTEM", user.Name, "You have added your first socket successfully!", uint.MaxValue, ChatType.MessageBox);
                                            }
                                            else if (toUpgrade.Gem2 == 0)
                                            {
                                                if (!user.HasItem(1088000, 5))
                                                {
                                                    user.SendMessage("SYSTEM", user.Name, "You must have at least five DragonBalls!", uint.MaxValue, ChatType.MessageBox);
                                                    return;
                                                }
                                                user.RemoveItem(1088000, 5);
                                                toUpgrade.Gem2 = 255;
                                                Database.ModifyItem(toUpgrade.Gem2, "Soc2", toUpgrade.UniqueID);
                                                user.Inventory[toUpgrade.UniqueID] = toUpgrade;
                                                user.Send(Packet.ItemInfoPacket.Create(toUpgrade, 3));
                                                user.SendMessage("SYSTEM", user.Name, "You have added a second socket successfully!", uint.MaxValue, ChatType.MessageBox);
                                            }
                                            else
                                            {
                                                user.SendMessage("SYSTEM", user.Name, "This item already has dual sockets!", uint.MaxValue, ChatType.MessageBox);
                                                return;
                                            }

                                            user.Send(item);
                                            break;
                                        }
                                    #endregion
                                    #region DEFAULT
                                    default:
                                        Kernel.WriteLine("unknown 1009 subtype: " + item.Action);
                                        break;
                                    #endregion
                                }
                                break;
                            }
                        #endregion
                        #region 1015: String Packet
                        case 1015:
                            {
                                if (user.UsesNative5987Game)
                                {
                                    uint targetUid;
                                    if (!NativeRegistered() || !user.FinishedLogin || user.Map == null) return;
                                    if (IsDiceRequest(packet))
                                    {
                                        DiceRequest(packet[12] == (byte)StringAction.AddDicePlayer);
                                        return;
                                    }
                                    string whisperName;
                                    if (StringPacket.TryDecodeNativeWhisper(packet, out whisperName))
                                    {
                                        var other = Kernel.Clients.Values.FirstOrDefault(p => p.FinishedLogin && p.Name == whisperName);
                                        if (other == null) return; // as in the original: no answer for somebody who is not here
                                        var guild = other.Guild;
                                        var clan = Clans.Of(other.UID);
                                        var details = StringPacket.Create(StringAction.WhisperWindowInfo, other.Name, BitConverter.ToUInt32(packet, 8));
                                        details.Strings.AddString(StringPacket.WhisperDetails(other.UID, other.Level, other.BattlePower,
                                            guild == null ? "" : guild.Name, clan == null ? "" : clan.Name, other.Spouse, (uint)other.Nobility, other.Mesh));
                                        user.Send(details);
                                        return;
                                    }
                                    if (!StringPacket.TryDecodeNativeMate(packet, out targetUid))
                                    {
                                        user.TraceHandshake("native_string_unsupported", packet.Length >= 21 ? packet[12] : 0, packet.Length);
                                        return;
                                    }
                                    var target = targetUid == user.UID ? user : user.Map.Search<Player>(targetUid);
                                    if (target == null) return;
                                    user.Send(StringPacket.Create(StringAction.QueryMate, target.Spouse ?? String.Empty, target.UID));
                                    return;
                                }
                                StringPacket incoming = ptr;
                                switch (incoming.Action)
                                {
                                    case StringAction.QueryMate://Spouse name request. Used in view gear and that's about it lol!
                                        {
                                            var target = user.Map.Search<Player>(incoming.Data);
                                            if (target == null)
                                                break;
                                            incoming.Strings.SetString(0, target.Spouse);
                                            user.Send(incoming);
                                            break;
                                        }
                                    case StringAction.WhisperWindowInfo:
                                        {
                                            Player role = null;
                                            foreach (Player p in Kernel.Clients.Values)
                                                if (p.Name == incoming.Strings.GetString(0))
                                                {
                                                    role = p;
                                                    break;
                                                }
                                            if (role != null)
                                            {
                                                string toAdd = role.UID + " ";
                                                toAdd += role.Level + " ";
                                                toAdd += role.Level + " ";//battle power
                                                toAdd += "# ";//unknown
                                                toAdd += "# ";//unknown
                                                toAdd += role.Spouse + " ";
                                                toAdd += 0 + " ";//unknown
                                                if (role.Mesh % 10 < 3)
                                                    toAdd += "1 ";
                                                else
                                                    toAdd += "0 ";
                                                incoming.Strings.AddString(toAdd);
                                                user.Send(incoming);
                                            }

                                            break;
                                        }
                                    default:
                                        Kernel.WriteLine("Unhandled string request type: {0} from {1}", incoming.Action, user.Name); break;
                                }
                            }
                            break;
                        #endregion
                        #region 1019: Friends

                        case 1019:
                            {
                                if (!user.Alive) break;

                                FriendPacket receive = ptr;
                                switch (receive.Action)
                                {
                                    case FriendAction.Apply:
                                        {
                                            Player target;
                                            Kernel.Clients.TryGetValue(receive.FriendId, out target);
                                            if (target == null) break;

                                            if (Calculations.Movement.Distance(user, target) > 18) break;

                                            if (user.GetFriendAmount() >= Player.FriendLimit(user.VipLevel))
                                            {
                                                user.SendSystemMsg("Your friend list is full.");
                                                break;
                                            }

                                            if (target.GetFriendAmount() >= Player.FriendLimit(target.VipLevel))
                                            {
                                                user.SendSystemMsg("The target's friend list is full.");
                                                break;
                                            }

                                            if (user.GetFriend(receive.FriendId) != null)
                                            {
                                                user.SendSystemMsg("The target has been your friend.");
                                                break;
                                            }

                                            if (target.FetchApply(ApplyType.Friend) != user.UID)
                                            {
                                                user.SetApply(ApplyType.Friend, receive.FriendId);

                                                target.SendSystemMsg("{0} wishes to be friends with you!", user.Name);
                                                user.SendSystemMsg("Request of making friends has been sent out.");
                                            }
                                            else
                                            {
                                                if (user.AddFriend(receive.FriendId, receive.Name) && target.AddFriend(user.UID, user.Name))
                                                {
                                                    user.Send(FriendPacket.Create(FriendAction.GetInfo, target.UID, target.Name, true));
                                                    target.Send(FriendPacket.Create(FriendAction.GetInfo, user.UID, user.Name, true));

                                                    var msg = string.Format("{0} and {1} are friends from now on!", user.Name, target.Name);
                                                    user.SendToScreen(msg, true);
                                                }
                                            }
                                            break;
                                        }
                                    case FriendAction.EnemyDelete:
                                        {
                                            bool known;
                                            if (user.Enemies.TryRemove(receive.FriendId, out known)) user.Send(packet);
                                            break;
                                        }
                                    case FriendAction.Break:
                                        {
                                            Player target;
                                            Kernel.Clients.TryGetValue(receive.FriendId, out target);

                                            var friend = user.GetFriend(receive.FriendId);
                                            if (friend == null)
                                            {
                                                if (target != null)
                                                {
                                                    user.SendSystemMsg("{0} is not your friend.", target.Name);
                                                }
                                                break;
                                            }

                                            var friendName = friend.FriendName;
                                            if (user.DeleteFriend(receive.FriendId))
                                            {
                                                var msg = string.Format("{0} broke up friendship with {1}.", user.Name, friendName);
                                                user.SendToScreen(msg, true);

                                                user.Send(packet);
                                            }

                                            if (target != null)
                                            {
                                                if (target.DeleteFriend(user.UID))
                                                {
                                                    target.Send(FriendPacket.Create(FriendAction.Break, user.UID, user.Name));
                                                }
                                            }
                                            else
                                            {
                                                ServerDatabase.Context.Friends.DeleteFriend(receive.FriendId, user.UID);
                                            }
                                            break;
                                        }
                                }

                                break;
                            }

                        #endregion
                        #region 1022: Interaction (melee/magic/interact)
                        case 1022:
                            {
                                CombatDiagnostic.Mark("DECODE", "before_original_parser");
                                if (user.StatusSet.ContainsKey(StatusType.ReviveProtection))
                                    user.DetachStatus(StatusType.ReviveProtection);
                                user.Action = ConquerAction.None;
                                InteractPacket receive = ptr;
                                // Magic uses the session UID to decode the skill below.
                                if (receive.Action != InteractAction.MagicAttack && user.ContainsFlag1(Effect1.Riding))
                                    user.RemoveFlag1(Effect1.Riding);
                                CombatDiagnostic.Mark("DECODE", "original_parser_returned");
                                switch (receive.Action)
                                {
                                    case InteractAction.Court:
                                        {

                                            var role = user.Map.Search<Player>(receive.TargetId);
                                            if (role == null || object.ReferenceEquals(role, user))
                                                return;

                                            if (user.Spouse != "None")
                                            {
                                                user.SendMessage("SYSTEM", user.Name, " you already have a spouse!", uint.MaxValue, ChatType.Center);
                                                return;
                                            }
                                            if (role.Spouse != "None")
                                            {
                                                user.SendMessage("SYSTEM", user.Name, role.Name + " already has a spouse!", uint.MaxValue, ChatType.Center);
                                                return;
                                            }
                                            user.CourtedUid = role.UID;
                                            role.Send(receive);
                                            break;
                                        }
                                    case InteractAction.Marry:
                                        {
                                            var role = user.Map.Search<Player>(receive.TargetId);
                                            if (role == null || object.ReferenceEquals(role, user))
                                                return;

                                            if (user.Spouse != "None")
                                            {
                                                user.SendMessage("SYSTEM", user.Name, " you already have a spouse!", uint.MaxValue, ChatType.Center);
                                                return;
                                            }
                                            if (role.Spouse != "None")
                                            {
                                                user.SendMessage("SYSTEM", user.Name, role.Name + " already has a spouse!", uint.MaxValue, ChatType.Center);
                                                return;
                                            }

                                            // Nobody is married without having asked for it.
                                            if (user.UsesNative5987Game && role.CourtedUid != user.UID) return;
                                            try
                                            {
                                                using (var db = Database.OpenGroundConnection())
                                                    if (!Database.SaveMarriage(db, user.UID, user.Name, role.UID, role.Name)) return;
                                            }
                                            catch (Exception error)
                                            {
                                                Console.WriteLine("MARRIAGE_SAVE_FAIL " + Kernel.WriteFailure(error));
                                                return;
                                            }
                                            role.CourtedUid = user.CourtedUid = 0;
                                            user.Spouse = role.Name;
                                            role.Spouse = user.Name;
                                            Kernel.SendToServer(new Packet.TalkPacket("SYSTEM", "", user.Name + " and " + role.Name + " have been united in marriage!", "", System.Drawing.Color.Azure, ChatType.Center));
                                            user.Send(Packet.StringPacket.Create(StringAction.Mate, user.Spouse, user.UID));
                                            role.Send(Packet.StringPacket.Create(StringAction.Mate, role.Spouse, role.UID));
                                            user.SendToScreen(Packet.StringPacket.Create(StringAction.Fireworks, "", user.UID), true);

                                            break;
                                        }

                                    case InteractAction.Attack:
                                    case InteractAction.MagicAttack:
                                    case InteractAction.Shoot:
                                        {
                                            if (!user.ContainsFlag1(Effect1.Vortex)) 
                                            user.AttackPacket = null;
                                            if (receive.Action == InteractAction.MagicAttack)
                                            {
                                                #region TemporaryDecryption
                                                ushort SkillId = Convert.ToUInt16(((long)packet[24] & 0xFF) | (((long)packet[25] & 0xFF) << 8));
                                                SkillId ^= (ushort)0x915d;
                                                SkillId ^= (ushort)user.UID;
                                                SkillId = (ushort)(SkillId << 0x3 | SkillId >> 0xd);
                                                SkillId -= 0xeb42;
                                                // Canyon MagicDataProcessing 2417, 2478 requires a mounted caster.
                                                if (SkillId != 7002 && SkillId != 7003 && user.ContainsFlag1(Effect1.Riding))
                                                    user.RemoveFlag1(Effect1.Riding);

                                                uint Target = ((uint)packet[12] & 0xFF) | (((uint)packet[13] & 0xFF) << 8) | (((uint)packet[14] & 0xFF) << 16) | (((uint)packet[15] & 0xFF) << 24);
                                                Target = ((((Target & 0xffffe000) >> 13) | ((Target & 0x1fff) << 19)) ^ 0x5F2D2463 ^ user.UID) - 0x746F4AE6;

                                                ushort TargetX = 0;
                                                ushort TargetY = 0;
                                                long xx = (packet[16] & 0xFF) | ((packet[17] & 0xFF) << 8);
                                                long yy = (packet[18] & 0xFF) | ((packet[19] & 0xFF) << 8);
                                                xx = xx ^ (user.UID & 0xffff) ^ 0x2ed6;
                                                xx = ((xx << 1) | ((xx & 0x8000) >> 15)) & 0xffff;
                                                xx |= 0xffff0000;
                                                xx -= 0xffff22ee;
                                                yy = yy ^ (user.UID & 0xffff) ^ 0xb99b;
                                                yy = ((yy << 5) | ((yy & 0xF800) >> 11)) & 0xffff;
                                                yy |= 0xffff0000;
                                                yy -= 0xffff8922;
                                                TargetX = Convert.ToUInt16(xx);
                                                TargetY = Convert.ToUInt16(yy);
                                                // receive.TargetId = Target;
                                                Handler.PlayJournal.Write(user, "skill", "id=" + SkillId + " known=" + user.Skills.ContainsKey(SkillId) +
                                                    " mana=" + user.Mana + " stamina=" + user.Stamina + " target=" + receive.TargetId + " aim=" + TargetX + "," + TargetY);
                                                receive.MagicType = SkillId;
                                                receive.PositionX = TargetX;
                                                receive.PositionY = TargetY;
                                                #endregion

                                            }
                                            if (user.Alive)
                                            {
                                                // Another request during the whirl must not end it; its own next turn checks the flag.
                                                var whirl = user.ContainsFlag1(Effect1.Vortex) ? user.AttackPacket : null;
                                                AttackProcessor.ProcessAttackPacket(receive, user);
                                                if (whirl.HasValue && user.Alive) user.AttackPacket = whirl;
                                            }
                                            else CombatDiagnostic.Mark("VALIDATE", "actor_dead");
                                            break;
                                        }
                                    case InteractAction.CounterKillSwitch:
                                        {
                                            if (receive.SenderId != user.UID)
                                                return;
                                            user.SwitchCounterKill(true);
                                            break;
                                        }
                                    case InteractAction.InteractRequest:
                                    case InteractAction.InteractConfirm:
                                    case InteractAction.Interact:
                                    case InteractAction.InteractUnknown:
                                    case InteractAction.InteractStop:
                                        {
                                            // D29-INTERACT: 46 request, 47 confirm, 48 refuse (Albetros had no case), 49 start, 50 end.
                                            // The sender is always the player of this session.
                                            receive.SenderId = user.UID;
                                            var map = user.Map;
                                            var other = receive.TargetId == user.UID || map == null ? null : map.Search<Player>(receive.TargetId);
                                            var route = CoupleDecide(user, other, (int)receive.Action, receive.Effect);
                                            InteractJournal(user, receive, route);
                                            DeliverCouple(user, other, receive, route, SendCouple);
                                            break;
                                        }
                                    default:
                                        {
                                            Kernel.WriteLine("Unknown interaction type: " + receive.Action);

                                            break;
                                        }
                                }
                                break;
                            }

                        #endregion
                        #region 1027 Socket Gem
                        case 1027:
                            {
                                if (user.UsesNative5987Game)
                                {
                                    uint equipment, stone; byte slot; bool remove;
                                    if (!NativeRegistered() || !TryDecodeNativeGem(packet, user.UID, out equipment, out stone, out slot, out remove))
                                        Handler.PlayJournal.Write(user, "gem", "refused 1027 bytes=" + BitConverter.ToString(packet));
                                    else if (user.TryNativeSocketGem(equipment, stone, slot, remove))
                                    {
                                        // Canyon MsgGemEmbed: acknowledge after ItemInfo Update. 5987's
                                        // 959EB0 vtable ends in 7FCC4C (ret 4), so retain the item refresh.
                                        user.Send(packet);
                                        var refreshed = user.NativeForgeItem(equipment);
                                        Handler.PlayJournal.Write(user, "gem remove=" + remove, "done 1027 item=" + equipment + " slot=" + slot +
                                            (refreshed == null ? " item unavailable" : " sockets=" + refreshed.Gem1 + "/" + refreshed.Gem2));
                                        if (refreshed != null)
                                            user.SendSystemMsg(NativeGemNotice(remove, slot, refreshed.Gem1));
                                    }
                                    else
                                    {
                                        string reason = user.ForgeRefusal ?? "Unable to change this socket now.";
                                        Handler.PlayJournal.Write(user, "gem", "refused 1027 bytes=" + BitConverter.ToString(packet) + " " + reason);
                                        user.SendSystemMsg(reason);
                                    }
                                    if (!user.CanAcceptSessionInput()) user.Disconnect(false);
                                    return;
                                }
                                uint ItemID = BitConverter.ToUInt32(packet, 8);
                                uint GemID = BitConverter.ToUInt32(packet, 12);
                                byte socket = (byte)BitConverter.ToUInt16(packet, 16);
                                byte subtype = packet[18];
                                if (!user.Inventory.ContainsKey(ItemID))
                                    return; Structures.ItemInfo main = user.Inventory[ItemID];
                                if (subtype == 0)//add gem
                                {
                                    if (!user.Inventory.ContainsKey(GemID))
                                        return;
                                    Structures.ItemInfo minor = user.Inventory[GemID];
                                    if (socket == 1)
                                    {
                                        if (main.Gem1 != 255)
                                            return;
                                        main.Gem1 = (byte)(minor.StaticID % 1000);
                                        Database.ModifyItem(main.Gem1, "Soc1", main.UniqueID);
                                        user.RemoveItem(minor);
                                        user.Send(Packet.ItemInfoPacket.Create(main, 3));
                                    }
                                    else
                                    {
                                        if (main.Gem2 != 255)
                                            return;
                                        main.Gem2 = (byte)(minor.StaticID % 1000);
                                        Database.ModifyItem(main.Gem2, "Soc2", main.UniqueID);
                                        user.RemoveItem(minor);
                                        user.Send(Packet.ItemInfoPacket.Create(main, 3));
                                    }
                                }
                                else if (subtype == 1) //remove gem
                                {
                                    if (socket == 1)
                                    {
                                        if (main.Gem1 == 0)
                                            return;
                                        main.Gem1 = 255;
                                        Database.ModifyItem(main.Gem1, "Soc1", main.UniqueID);
                                        user.Send(Packet.ItemInfoPacket.Create(main, 3));
                                    }
                                    else
                                    {
                                        if (main.Gem2 == 0)
                                            return;
                                        main.Gem2 = 255;
                                        Database.ModifyItem(main.Gem2, "Soc2", main.UniqueID);
                                        user.Send(Packet.ItemInfoPacket.Create(main, 3));
                                    }
                                }
                                else
                                    Kernel.WriteLine("Unknown gem action type: " + subtype);
                                break;
                            }
                        #endregion
                        #region 1023: TeamAction
                        case 1023:
                            {
                                if (packet.Length < 12) break;
                                TeamAction receive = ptr;
                                Handler.PlayJournal.Write(user, "team", "action=" + receive.Subtype + " target=" + receive.Target);
                                TeamClass.Handle(user, receive);
                                break;
                            }
                        #endregion
                        #region 1024: AttributePoints
                        case 1024:
                            {
                                if (!user.FinishedLogin) break;
                                uint[] add;
                                bool read = Player.TryDecodeAttributes(packet, user.UID, out add);
                                bool added = read && user.AddAttributes(add, packet);
                                Handler.PlayJournal.Write(user, "attributes", (added ? "done" : "refused") + " size=" + packet.Length +
                                    (read ? " add=" + String.Join(",", add) : " unknown_layout hex=" + BitConverter.ToString(packet, 0, Math.Min(packet.Length, 36))) + " free=" + user.StatPoint +
                                    " life=" + user.Health + "/" + user.MaxHealth + " mana=" + user.Mana + "/" + user.MaxMana);
                                if (!added)
                                {
                                    user.SendAttributes(); // the window shows again what the player has
                                    user.SendSystemMsg("The attribute points could not be added.");
                                }
                                break;
                            }
                        #endregion
                        #region 1040: View Equipment
                        case 1040:
                            {
                                uint targ;
                                if (user.UsesNative5987Game)
                                {
                                    Player seen;
                                    if (!NativeRegistered() || !StatWindow.TryDecodeNativeRequest(packet, out targ)) return;
                                    if (targ == 0 || targ == user.UID) { user.Send(StatWindow.Create(user)); ShowReceivedFlowers(user); }
                                    else if (Kernel.Clients.TryGetValue(targ, out seen) && seen.FinishedLogin && object.ReferenceEquals(seen.Map, user.Map))
                                    { user.Send(StatWindow.Create(seen)); ShowReceivedFlowers(seen); }
                                    break;
                                }
                                targ = BitConverter.ToUInt32(packet, 4);
                                if (targ > 0 && targ != user.UID)
                                {
                                    if (Kernel.Clients.ContainsKey(targ))
                                        Kernel.Clients[targ].Send(StatWindow.Create(Kernel.Clients[targ]));
                                }
                                else
                                    user.Send(StatWindow.Create(user));
                                break;
                            }
                        #endregion
                        #region 1052: Login request
                        case 1052://login request
                            {
                                // right now the player uid/login key well be passed reather than the whatever information that has been sent
                                // the key is the login key | idk about the mesage though you are gonna have to change it or whatever 
                                // the BitConverters needs to be change to whatever is the packet reader 

                                //About our packet reading. Take a look at how our packets are structured. We use implicit operators so you can treat data types as though they are the same. 
                                //In this example we treat the packet pointer as being a structure for the login packet. This populates the variables inside the login packet and lets us use them.
                                //ConnectPacket msg = ptr;
                                //In this case... msg.AccountId == your key variable and msg.Data is the UID variable.

                                //Good work though! I'll just make the couple minor changes

                                //uint key = (uint)BitConverter.ToUInt32(packet, 4); uint UID = (uint)BitConverter.ToUInt32(packet, 8);

                                //We will use this so it can try to pull the hidden user ID from database. This means players cannot simply send an auth response using someone's account ID and log in their character
                                if (packet.Length < 28 || BitConverter.ToUInt16(packet, 0) != 28) { user.Disconnect(false); return; }
                                ConnectPacket msg = ptr;
                                uint authenticatedUid;
                                if (loginAfterCreation)
                                {
                                    if (System.Threading.Interlocked.CompareExchange(ref characterCreationState, 0, 3) != 3) return;
                                    authenticatedUid = user.UID;
                                    Console.WriteLine("LOGIN_AFTER_CREATION same_account={0}", msg.Data == user.UID);
                                }
                                else authenticatedUid = Database.pullKey(user, msg.Data, msg.AccountId);
                                if (authenticatedUid == 0 || user.Permission == PlayerPermission.Banned)
                                {
                                    // Do not assign the existing player's UID to a rejected connection.
                                    user.Client.Close();
                                    return;
                                }
                                if (!Kernel.SessionLifecycle.TryBeginAdmission(authenticatedUid, user))
                                {
                                    user.TraceHandshake("session_admission_rejected");
                                    if (loginAfterCreation) user.Disconnect(false);
                                    else RejectSecondLogin(authenticatedUid);
                                    return;
                                }
                                try
                                {
                                user.TraceHandshake("handoff_accepted");
                                if (loginAfterCreation) Kernel.SessionLifecycle.EndCreation(authenticatedUid, user);
                                user.UID = authenticatedUid;

                                user.Send(Unknown2079Packet.Create(0));
                                // The original sent 0x4e591dba (2011-08-27) to everybody. The place is not known, so the client is not told that it is another one.
                                long loginLine;
                                uint lastLogin = Database.LoginTime(Database.ReadLine(authenticatedUid, Database.LoginLine, out loginLine));
                                user.VipSeen = lastLogin;
                                if (user.UsesNative5987Game) user.LoadCountry();
                                user.Send(Unknown2078Packet.Create(lastLogin, true));

                                // if char loaded than everything is ok 
                                if (Database.PullLogin(user))
                                {
                                    if (!RecoverNativeDeathOnLogin(user)) { Console.WriteLine("NATIVE_DEATH_RELOG_REJECTED"); user.Client.Close(); return; }
                                    if (!ValidateWorldSpawn(user)) { Console.WriteLine("WORLD_SPAWN_REJECTED"); user.Client.Close(); return; }
                                    if (user.UsesNative5987Game) user.PrepareTrainingLogin();
                                    if (!Kernel.SessionLifecycle.TryPublish(authenticatedUid, user)) { user.Client.Close(); return; }
                                    Database.UpdateOnline();
                                    var response = new TalkPacket("SYSTEM", "ALLUSERS", "ANSWER_OK", string.Empty, 0xffffff, ChatType.Entrance);
                                    user.Send(response);
                                    if (user.Health < 1) user.Health = 1;
                                    user.Send(PlayerInfoPacket.CreateForClient(user));
                                    DataPacket mapEnter = new DataPacket(DataAction.EnterMap)
                                    {
                                        Id = user.MapID,
                                        Data1 = user.MapID,
                                        Data3Low = user.X,
                                        Data3High = user.Y
                                    };
                                    // user.Send(mapEnter); //idk why this is blocked 
                                    user.Send(DateTimePacket.Create());
                                    if (!UserManager.LoginUser(user))
                                    {
                                        user.Disconnect(false);
                                        return;
                                    }
                                    user.GuildAttribute.Create();
                                    Database.WriteLine(user.UID, user.Name, Database.LoginLine + Database.UnixNow(), ref loginLine);
                                    // Handoff consumed in repository transaction.
                                }
                                // else if its a new player let him in right away 
                                else if (New_Role.Contains(user.UID))
                                {
                                    New_Role.Remove(user.UID);
                                    if (!Kernel.SessionLifecycle.TryPublish(authenticatedUid, user)) { user.Client.Close(); return; }
                                    var response = new TalkPacket("SYSTEM", "ALLUSERS", "ANSWER_OK", string.Empty, 0xffffff, ChatType.Entrance);
                                    user.Send(response);
                                    Database.UpdateOnline();
                                    if (user.Health < 1) user.Health = 1;
                                    user.Send(PlayerInfoPacket.CreateForClient(user));
                                    DataPacket mapEnter = new DataPacket(DataAction.EnterMap)
                                    {
                                        Id = user.MapID,
                                        Data1 = user.MapID,
                                        Data3Low = user.X,
                                        Data3High = user.Y
                                    };
                                   //  user.Send(mapEnter);//idk why this is blocked 
                                    user.Send(DateTimePacket.Create());
                                    if (!UserManager.LoginUser(user))
                                    {
                                        user.Disconnect(false);
                                        return;
                                    }
                                    user.GuildAttribute.Create();
                                    Database.WriteLine(user.UID, user.Name, Database.LoginLine + Database.UnixNow(), ref loginLine);
                                    // Handoff consumed in repository transaction.
                                }
                                // else if char was not loaded and its a new char creation send him the answer ok packet
                                else
                                {
                                    if (!Kernel.SessionLifecycle.BeginCreation(authenticatedUid, user))
                                    { user.Disconnect(false); return; }
                                    System.Threading.Interlocked.Exchange(ref characterCreationState, 1);
                                    var response = new TalkPacket("SYSTEM", "ALLUSERS", "NEW_ROLE", string.Empty, 0xffffff, ChatType.Entrance);
                                    user.Send(response);
                                    if (!user.Client.Connected) Kernel.SessionLifecycle.EndCreation(authenticatedUid, user);
                                }
                                }
                                finally { Kernel.SessionLifecycle.EndAdmission(authenticatedUid, user); }
                                break;
                            }
                        //case 1052://login request
                        //    {
                        //        ConnectPacket msg = ptr;
                        //        var hash = msg.AccountId;
                        //        uint uid = Database.pullKey(user, hash);
                        //        user.UID = uid;
                        //        if (Kernel.Clients.ContainsKey(user.UID))
                        //        { Kernel.Clients[user.UID].Disconnect(true); user.Client.Disconnect(false); return; }//dc if same uid is logged in! (Checked both login and game server... Do NOT want 2 chars logged!!!)
                        //        if (user.UID == 0 || user.Permission == PlayerPermission.Banned)
                        //        {
                        //            user.Disconnect(false);
                        //            return;
                        //        }
                        //        var reply = "NEW_ROLE";
                        //        if (Database.PullLogin(user))//this is where it hits a problem.
                        //        {
                        //            reply = "ANSWER_OK";
                        //        }
                        //        var response = new TalkPacket("SYSTEM", "ALLUSERS", reply, string.Empty, 0xffffff, ChatType.Entrance);
                        //        user.Send(response);
                        //        if (reply == "ANSWER_OK")
                        //        {
                        //            if (Kernel.Clients.ContainsKey(user.UID))
                        //                Kernel.Clients.Remove(user.UID);
                        //            Kernel.Clients.Add(user.UID, user);
                        //            Database.UpdateOnline();
                        //            if (user.Health < 1) user.Health = 1;
                        //            user.Send(PlayerInfoPacket.CreateForClient(user));
                        //            DataPacket mapEnter = new DataPacket(DataAction.EnterMap)
                        //                                      {
                        //                                          Id = user.MapID,
                        //                                          Data1 = user.MapID,
                        //                                          Data3Low = user.X,
                        //                                          Data3High = user.Y
                        //                                      };
                        //            // user.Send(mapEnter);
                        //            user.Send(DateTimePacket.Create());
                        //            UserManager.LoginUser(user);
                        //            user.GuildAttribute.Create();
                        //        }
                        //        if (user.UID > 0)
                        //        { Database.ModifyAccount(0, "Hash", user.UID); Database.ModifyAccount(0, "Timestamp", user.UID); }
                        //        break;
                        //    }
                        #endregion
                        #region 1056: Trade request
                        case 1056:
                            {
                                if (user.UsesNative5987Game)
                                {
                                    int action = TradePacket.NativeAction(packet);
                                    if (action >= 0 && NativeRegistered() && user.FinishedLogin)
                                        user.NativeTradeWindow(BitConverter.ToUInt32(packet, 4), action);
                                    break;
                                }
                                TradePacket receive = ptr;
                                if (user.Trade == null)
                                {
                                    user.Trade = new Handler.TradeSequence
                                    {
                                        Owner = user
                                    };
                                }
                                user.Trade.ProcessTradePacket(user, receive);
                                //if (Kernel.Clients.ContainsKey(receive.Target))
                                //    Handler.Trade(receive, user, Kernel.Clients[receive.Target]);
                            }
                            break;

                        #endregion
                        #region 1058: Guild Donation Info

                        case 1058:
                            {
                                user.GuildAttribute.SendDonationInfoToClient();
                                break;
                            }

                        #endregion
                        #region 1101: GroundItem

                        case 1101:
                            {
                                if (user.UsesNative5987Game) { Handler.PlayJournal.Item(user, "pickup", () => HandleNativePickup(packet)); return; }
                                Packet.GroundItem receive = ptr;
                                if (receive.Unknown1 == 0)
                                {
                                    if (!user.ContainsFlag1(Effect1.Vortex)) 
                                    user.AttackPacket = null;
                                    var groundItem = user.Map.Search<GroundItem>(receive.UID);
                                    if (groundItem != null)
                                    {
                                        if (groundItem.Escrow != null || groundItem.SettlementPending || groundItem.TrapLook != 0) return;
                                        if(!groundItem.CanLoot(user.UID))                                        
                                        {
                                            user.SendMessage("SYSTEM", user.Name, "This item is not yours. Please wait a while before picking it up.", 0xffffff, ChatType.System);
                                            return;
                                        }
                                        if (Calculations.Movement.Distance(user.X, user.Y, groundItem.X, groundItem.Y) > 1)
                                            return;
                                        if (user.Inventory.Count > 39 && groundItem.MoneyValue < 1)
                                        {
                                            user.SendMessage("SYSTEM", user.Name, "Your inventory is full", 0xffffff, ChatType.System);
                                            return;
                                        }
                                        receive.DropType = 3;
                                        user.SendToScreen(receive, true);
                                        receive.DropType = 2;
                                        user.SendToScreen(receive, true);
                                        if (groundItem.MoneyValue > 0)
                                        {
                                            user.SendMessage("SYSTEM", user.Name, "Looted " + groundItem.MoneyValue + " silvers", uint.MaxValue, ChatType.System);
                                            if (groundItem.IsCP)
                                                user.CP += groundItem.MoneyValue;
                                            else
                                                user.Money += groundItem.MoneyValue;
                                        }
                                        else
                                        {
                                            user.SendMessage("SYSTEM", user.Name, "You received a(n) " + groundItem.Information.PickupName + " ", uint.MaxValue, ChatType.System);
                                            user.AddItem(groundItem.Information);
                                        }
                                        user.Map.Remove(groundItem, false);
                                    }
                                }
                                break;
                            }
                        #endregion
                        #region 1102: Warehouse

                        case 1102:
                            {
                                if (user.UsesNative5987Game)
                                {
                                    if (packet.Length > 8 && packet[8] != Packet.Items.Warehouse.DisplayWH)
                                        Handler.PlayJournal.Item(user, "warehouse mode=" + packet[8], () => DispatchNativeWarehouseMutation(packet));
                                    else HandleNativeWarehouseView(packet);
                                    break;
                                }
                                Packet.Items.Warehouse pack = ptr;
                                switch (pack.Action)
                                {
                                    case 0://view
                                        user.Warehouses.Show(pack.WarehouseID);
                                        break;
                                    case 1://insert
                                        if (!user.Inventory.ContainsKey(pack.Identifier))
                                            return;
                                        var itm = user.Inventory[pack.Identifier];
                                        user.Warehouses.Add(itm, pack.WarehouseID);
                                        break;
                                    case 2://remove
                                        pack.WhTYPE = 10;
                                        pack.Items = new List<Structures.ItemInfo>();
                                        user.Send(pack);
                                        user.Warehouses.Remove(pack.Identifier, pack.WarehouseID);
                                        break;
                                }
                                break;
                            }

                        #endregion
                        #region 1107: Guild

                        case 1107:
                            {
                                GuildPacket received;
                                if (user.UsesNative5987Game)
                                {
                                    if (!user.FinishedLogin || !GuildPacket.TryDecodeNative(packet, out received)) return;
                                    if (received.Action != GuildAction.QuerySyndicateName && received.Action != GuildAction.QuerySyndicateAttribute)
                                        Handler.PlayJournal.Write(user, "guild", "action=" + BitConverter.ToUInt16(packet, 4) + " data=" + received.Data + " guild=" + user.GuildId + " rank=" + (int)user.GuildRank);
                                    if (received.Action == GuildAction.SetAlly || received.Action == GuildAction.ClearAlly ||
                                        received.Action == GuildAction.SetEnemy || received.Action == GuildAction.ClearEnemy ||
                                        received.Action == GuildAction.Unknown23)
                                    {
                                        var own = user.Guild;
                                        if (own == null || user.GuildRank != GuildRank.GuildLeader)
                                        {
                                            user.SendSystemMsg("Only the guild leader can change guild relations.");
                                            return;
                                        }
                                        string relationName;
                                        var other = received.Strings.GetString(0, out relationName) && !string.IsNullOrEmpty(relationName)
                                            ? GuildManager.GetGuildByName(relationName) : null;
                                        if (other == null || other.MasterGuild.Id == own.MasterGuild.Id)
                                        {
                                            user.SendSystemMsg("Enter the name of another existing guild.");
                                            return;
                                        }
                                        other = other.MasterGuild;
                                        var reason = GuildRelationError((int)received.Action, own.IsAllied(other.Id),
                                            other.IsAllied(own.Id), own.IsEnemied(other.Id));
                                        if (reason != null)
                                        {
                                            user.SendSystemMsg(reason);
                                            return;
                                        }
                                    }
                                }
                                else received = ptr;
                                switch (received.Action)
                                {
                                    case GuildAction.ApplyJoin:
                                        {
                                            if (received.Data == 0 || received.Data == user.UID)
                                                return;

                                            var target = UserManager.GetUser(received.Data);
                                            if (target == null)
                                            {
                                                if (user.UsesNative5987Game) user.SendSystemMsg("That player is offline. Your application was not sent.");
                                                return;
                                            }

                                            var guildId = user.GuildId;
                                            var targetGuildId = target.GuildId;
                                            var targetGuildRank = target.GuildRank;

                                            if (guildId != 0 || targetGuildId == 0 || targetGuildRank < GuildRank.HonorarySupervisor)
                                            {
                                                user.SendSystemMsg("Error: failed to join!");
                                                return;
                                            }

                                            var targetGuild = GuildManager.GetGuild(targetGuildId);
                                            if (targetGuild == null) return;

                                            if (!targetGuild.CanJoin(user))
                                            {
                                                if (user.UsesNative5987Game)
                                                {
                                                    // 25: the client names what is missing (0x76FACC).
                                                    var missing = GuildPacket.Create((GuildAction)25, targetGuildId, 0);
                                                    missing.RequiredLevel = targetGuild.RequiredLevel; missing.RequiredMetempsychosis = targetGuild.RequiredMetempsychosis;
                                                    missing.RequiredProfession = targetGuild.RequiredProfession; missing.Strings.AddString(targetGuild.Name);
                                                    user.Send(missing);
                                                }
                                                user.SendSystemMsg("You are unable to join!");
                                                return;
                                            }

                                            if (!target.FetchApply(ApplyType.InviteJoinGuild, user.UID))
                                            {
                                                user.SetApply(ApplyType.JoinGuild, target.UID);
                                                target.Send(GuildPacket.Create(GuildAction.ApplyJoin, user.UID, 0));
                                                return;
                                            }

                                            user.GuildAttribute.JoinGuild(targetGuildId);

                                            break;
                                        }
                                    case GuildAction.InviteJoin:
                                        {
                                            if (received.Data == 0 || received.Data == user.UID)
                                                return;

                                            var target = UserManager.GetUser(received.Data);
                                            if (target == null)
                                            {
                                                if (user.UsesNative5987Game) user.SendSystemMsg("That player is offline. Your invitation was not sent.");
                                                return;
                                            }

                                            var guildId = user.GuildId;
                                            var guildRank = user.GuildRank;
                                            var targetGuildId = target.GuildId;
                                            var targetGuildRank = target.GuildRank;

                                            if (guildId == 0 || guildRank < GuildRank.HonorarySupervisor || targetGuildId != 0)
                                            {
                                                user.SendSystemMsg("Error: failed to join!");
                                                return;
                                            }

                                            var guild = GuildManager.GetGuild(guildId);
                                            if (guild == null) return;

                                            if (user.UsesNative5987Game && !guild.CanJoin(target))
                                            {
                                                // 26: the same for the one who invites, with the numbers of the other player (0x76FE26).
                                                var unfit = GuildPacket.Create((GuildAction)26, target.UID, 0);
                                                unfit.RequiredLevel = target.Level; unfit.RequiredMetempsychosis = target.Reborn;
                                                unfit.RequiredProfession = target.Profession; unfit.Strings.AddString(target.Name);
                                                user.Send(unfit);
                                                return;
                                            }

                                            if (!TakeGuildApplication(target, user.UID))
                                            {
                                                SendGuildInvitation(target);
                                                return;
                                            }

                                            target.GuildAttribute.JoinGuild(guildId);

                                            break;
                                        }
                                    case GuildAction.LeaveSyndicate:
                                        {
                                            var guildId = user.GuildId;
                                            if (guildId == 0) return;

                                            var rank = user.GuildRank;
                                            if (rank == GuildRank.GuildLeader)
                                            {
                                                user.SendSystemMsg(user.UsesNative5987Game
                                                    ? "To quit as leader, appoint another member as leader first or choose Disband my Guild at the Guild Director."
                                                    : "The guild is too big to be disbanded. Please transfer your guild power.");
                                                return;
                                            }

                                            user.GuildAttribute.LeaveGuild();

                                            break;
                                        }
                                    case GuildAction.QuerySyndicateName:
                                        {
                                            user.SendGuildName(received.Data);
                                            break;
                                        }
                                    case GuildAction.SetAlly:
                                        {
                                            if (user.GuildId == 0) return;

                                            string name;
                                            if (!received.Strings.GetString(0, out name)) return;

                                            user.GuildAttribute.AddAlly(name);
                                            break;
                                        }
                                    case GuildAction.ClearAlly:
                                        {
                                            if (user.GuildId == 0) return;

                                            string name;
                                            if (!received.Strings.GetString(0, out name)) return;

                                            var guildId = user.GuildId;
                                            var guild = GuildManager.GetGuild(guildId);
                                            if (guild == null) return;

                                            if (user.GuildRank != GuildRank.GuildLeader)
                                                return;

                                            var targetGuild = GuildManager.GetGuildByName(name);
                                            if (targetGuild == null) return;
                                            targetGuild = targetGuild.MasterGuild;

                                            for (var i = 0; i < 5; i++)
                                            {
                                                var targetId = guild.GetAlly(i);
                                                if (targetId == targetGuild.Id)
                                                {
                                                    guild.SetAlly(i, 0);
                                                    guild.BroadcastGuildMsg(GuildPacket.Create(GuildAction.ClearAlly, targetId, 0));

                                                    guild.BroadcastGuildMsg(string.Format("[rank 1000] {0} has removed Guild {1} from the allies list!", user.Name, targetGuild.Name));
                                                }
                                            }

                                            for (var i = 0; i < 5; i++)
                                            {
                                                var targetId = targetGuild.GetAlly(i);
                                                if (targetId == guild.Id)
                                                {
                                                    targetGuild.SetAlly(i, 0);
                                                    targetGuild.BroadcastGuildMsg(GuildPacket.Create(GuildAction.ClearAlly, targetId, 0));

                                                    targetGuild.BroadcastGuildMsg(string.Format("[rank 1000] {0} has removed Guild {1} from the allies list!", user.Name, targetGuild.Name));
                                                }
                                            }

                                            guild.SynchroInfo();
                                            targetGuild.SynchroInfo();

                                            break;
                                        }
                                    case GuildAction.SetEnemy:
                                        {
                                            if (user.GuildId == 0) return;

                                            string name;
                                            if (!received.Strings.GetString(0, out name)) return;

                                            user.GuildAttribute.AddEnemy(name);
                                            break;
                                        }
                                    case GuildAction.ClearEnemy:
                                        {
                                            if (user.GuildId == 0) return;

                                            string name;
                                            if (!received.Strings.GetString(0, out name)) return;

                                            user.GuildAttribute.RemoveEnemy(name);
                                            break;
                                        }
                                    case GuildAction.DonateMoney:
                                        {
                                            if (user.GuildId == 0) return;

                                            user.GuildAttribute.DonateMoney(received.Data);
                                            break;
                                        }
                                    case GuildAction.QuerySyndicateAttribute:
                                        {
                                            user.GuildAttribute.SendInfoToClient();
                                            break;
                                        }
                                    case GuildAction.DonateEMoney:
                                        {
                                            if (user.GuildId == 0) return;

                                            user.GuildAttribute.DonateEMoney(received.Data);
                                            break;
                                        }
                                    case GuildAction.Unknown23:
                                        {
                                            if (user.GuildId == 0) return;
                                            if (!user.UsesNative5987Game && (received.Data == 0 || received.Data == user.GuildId)) return;

                                            string name;
                                            if (!received.Strings.GetString(0, out name)) return;

                                            var targetGuild = GuildManager.GetGuildByName(name);
                                            if (targetGuild == null) return;

                                            if (user.UsesNative5987Game && received.Data == 0) // 1 is yes (0x5D839D), 0 is no (0x5D7606)
                                            {
                                                var asking = UserManager.GetUser(targetGuild.MasterGuild.LeaderId);
                                                if (asking != null && asking.FetchApply(ApplyType.AllyGuild, user.UID))
                                                {
                                                    asking.SendSystemMsg("{0} has refused.", user.Name);
                                                    user.SendSystemMsg("Alliance request declined.");
                                                }
                                                else user.SendSystemMsg("This alliance request is no longer pending.");
                                                return;
                                            }

                                            if (user.UsesNative5987Game)
                                            {
                                                if (received.Data == 1) user.GuildAttribute.ChangeAlliance(name, true);
                                                else user.SendSystemMsg("Choose Yes or No for the alliance request.");
                                            }
                                            else user.GuildAttribute.AddAlly(name);
                                            break;
                                        }
                                    case GuildAction.SetRequirement:
                                        {
                                            if (user.GuildId == 0) return;

                                            var guild = GuildManager.GetGuild(user.GuildId);
                                            if (guild == null) return;

                                            if (user.GuildRank != GuildRank.GuildLeader)
                                            {
                                                user.SendSystemMsg("You have not been authorized!");
                                                return;
                                            }

                                            guild.SetRequirements(received.RequiredLevel, received.RequiredMetempsychosis, user.UsesNative5987Game ? received.RequiredProfession & 0xFF : received.RequiredProfession);
                                            if (user.UsesNative5987Game) guild.SynchroInfo();
                                            break;
                                        }
                                    case GuildAction.SetAnnounce:
                                        {
                                            if (user.GuildId == 0) return;

                                            var guild = GuildManager.GetGuild(user.GuildId);
                                            if (guild == null) return;

                                            if (user.GuildRank != GuildRank.GuildLeader)
                                            {
                                                user.SendSystemMsg("You have not been authorized!");
                                                return;
                                            }

                                            string announce;
                                            if (!received.Strings.GetString(0, out announce) || string.IsNullOrEmpty(announce))
                                            {
                                                if (user.UsesNative5987Game) user.SendSystemMsg("Enter a guild announcement before posting.");
                                                return;
                                            }

                                            guild.SetAnnounce(announce);
                                            break;
                                        }
                                    case GuildAction.PromoteMember:
                                        {
                                            if (user.GuildId == 0) return;

                                            string name;
                                            if (!received.Strings.GetString(0, out name)) return;

                                            if (user.UsesNative5987Game)
                                            {
                                                // The window offers what SendPromotionInfoToClient lists: leader and deputy leader.
                                                if (received.Data == (uint)GuildRank.GuildLeader) user.GuildAttribute.TransferLeadership(name);
                                                else if (received.Data == (uint)GuildRank.DeputyLeader) user.GuildAttribute.PromoteMember(name, GuildRank.DeputyLeader);
                                                else { user.SendSystemMsg("This server has only the ranks leader, deputy leader and member."); return; }
                                                if (user.Guild != null) user.Guild.SendMemberList(user, 0);
                                                break;
                                            }
                                            user.GuildAttribute.PromoteMember(name, GuildRank.DeputyLeader);
                                            break;
                                        }
                                    case (GuildAction)32: // a deputy leader resigns
                                        {
                                            if (user.UsesNative5987Game) user.GuildAttribute.ResignDeputy();
                                            break;
                                        }
                                    case (GuildAction)48: // no to somebody who wants to join
                                        {
                                            var refused = user.UsesNative5987Game ? UserManager.GetUser(received.Data) : null;
                                            if (refused != null && (refused.FetchApply(ApplyType.JoinGuild, user.UID) || refused.FetchApply(ApplyType.InviteJoinGuild, user.UID)))
                                                refused.SendSystemMsg("{0} has refused.", user.Name);
                                            break;
                                        }
                                    case GuildAction.DischargeMember:
                                    case (GuildAction)36:
                                        {
                                            if (user.GuildId == 0) return;

                                            string name;
                                            if (!received.Strings.GetString(0, out name)) return;

                                            user.GuildAttribute.DemoteMember(name);
                                            if (user.UsesNative5987Game && user.Guild != null) user.Guild.SendMemberList(user, 0);
                                            break;
                                        }
                                    case GuildAction.PromoteInfo:
                                        {
                                            if (user.GuildId == 0) return;

                                            user.GuildAttribute.SendPromotionInfoToClient();
                                            break;
                                        }
                                }
                                break;
                            }

                        #endregion
                        case 1312: if (user.UsesNative5987Game && user.FinishedLogin) Clans.Handle(user, packet); break;
                        case 1313:
                            {
                                if (!user.UsesNative5987Game || !user.FinishedLogin || user.Map == null) break;
                                uint flagUid = ClanPacket.RequestedFlag(packet);
                                if (flagUid == 0) break;
                                var flagNpc = user.Map.Search(flagUid) as Npc;
                                if (flagNpc == null || flagNpc.Flag != 31 || !NativeNpcNearby(flagNpc)) break;
                                var flagMember = Clans.MemberOf(user.UID);
                                var flagReply = ClanPacket.UnoccupiedFlag(flagUid, flagNpc.MapID, flagNpc.Mesh,
                                    flagMember == null ? (ushort)0 : flagMember.Rank);
                                if (flagReply == null) break;
                                if (BitConverter.ToUInt16(packet, 4) == 0) Clans.Challenge(user);
                                else user.Send(flagReply);
                                break;
                            }
                        #region 1130: Title

                        case 1113:
                            if (user.UsesNative5987Game && NativeRegistered() && user.FinishedLogin)
                                BetDice(packet);
                            return;
                        case 1130:
                            {
                                TitlePacket receive = ptr;
                                switch (receive.Action)
                                {
                                    case TitleAction.SelectTitle:
                                        {
                                            user.SelectTitle(receive.Title);
                                            break;
                                        }
                                    case TitleAction.QueryTitle:
                                        {
                                            user.SendAllTitles();
                                            break;
                                        }
                                }
                                break;
                            }

                        #endregion
                        #region 1134: Quest
                        case 1134:
                            {
                                // Original handler is a diagnostic stub; no native quest wire or progression contract.
                                if(user.UsesNative5987Game) break;
                                QuestPacket receive = ptr;
                                //Console.WriteLine("QuestPacket from {0}: {1} {2}", user.Character.Name, receive.Action, receive.Amount);
                                switch (receive.Action)
                                {
                                    case QuestAction.Begin:
                                        {
                                            var data = receive.GetData(0);
                                            Console.WriteLine("QuestPacket {0} began quest[{1},{2},{3}]",
                                                             user.Name, data.MissionId, data.Unknown2, data.Unknown1);
                                            break;
                                        }
                                    case QuestAction.List:
                                        {
                                            for (var i = 0; i < receive.Amount; i++)
                                            {
                                                var data = receive.GetData(i);
                                                //   Console.WriteLine("QuestPacket({0}) [{1},{2},{3}]", receive.Action,
                                                //                     data.MissionId, data.Unknown1, data.Unknown2);

                                                data.Unknown1 = 2;

                                            }
                                            user.Send(receive);
                                            break;
                                        }
                                    default:
                                        {
                                            // Console.WriteLine("Unhandled QuestPacket action: {0} {1}", receive.Action, receive.Amount);
                                            break;
                                        }
                                }
                                break;
                            }

                        #endregion
                        #region 1135: Quest
                        case 1135:
                            { break; }
                        #endregion
                        #region 2031:2032: Npc Usage
                        case 2031:
                            {
                                if (user.UsesNative5987Game) { HandleNativeNpcOpen(packet); break; }
                                RequestNpc npc = ptr;
                                user.NpcInputBox = "";
                                if (packet[10] != 255)
                                    Handler.Npc(user, npc.NpcID, packet[10]);
                                if (user.Permission > PlayerPermission.Helper) 
                                user.SendMessage("SYSTEM", user.Name, "using NPC ID: " + npc.NpcID, 0xffffff, ChatType.Center);
                                break;
                            }

                        case 2032:
                            {
                                if (user.UsesNative5987Game) { HandleNativeNpcAnswer(packet); break; }
                                NpcReply npc = ptr;
                                switch (npc.Action)
                                {
                                    case DialogAction.Popup:
                                        {
                                            if (npc.TaskIndex != 255)
                                            {
                                                user.NpcInputBox = npc.Strings.GetString(0);
                                                Handler.Npc(user, user.LastNPC, npc.TaskIndex);
                                            }
                                            break;
                                        }
                                    case DialogAction.Answer:
                                        {
                                            if (npc.TaskIndex != 255)
                                            {
                                                user.NpcInputBox = npc.Strings.GetString(0);
                                                Handler.Npc(user, user.LastNPC, npc.TaskIndex);
                                            }
                                            break;
                                        }
                                    case DialogAction.TaskId:
                                        {
                                            switch (npc.TaskId)
                                            {
                                                case 31100: // kick guild member
                                                    {
                                                        string name;
                                                        if (!npc.Strings.GetString(0, out name)) return;

                                                        var guildId = user.GuildId;
                                                        var guildRank = user.GuildRank;
                                                        if (guildId == 0 || guildRank < GuildRank.GuildLeader)
                                                            return;
                                                        if (name == user.Name)
                                                            return;

                                                        var guild = GuildManager.GetGuild(guildId);
                                                        var target = UserManager.GetUser(name);
                                                        // NOTE: if (target == null) return false;

                                                        //if (!guild.ApplyKickoutMember(user, target))
                                                        //    return false;

                                                        var msg = string.Format("{0} did not abide by the rules of the guild and was driven out of the guild.", name);
                                                        guild.BroadcastGuildMsg(msg);

                                                        if (target != null)
                                                        {
                                                            target.SendSystemMsg("You have been dispelled from the guild by {0}.", user.Name);
                                                            if (target.GuildId == guildId)
                                                            {
                                                                target.GuildAttribute.LeaveGuild();
                                                                return;
                                                            }
                                                        }
                                                        else
                                                        {
                                                            user.GuildAttribute.KickoutMember(name);
                                                            return;
                                                        }

                                                        //GuildPacket msgUnknown;
                                                        //if (GuildPacket.Create(GuildAction.Unknown44, 0, 0, out msgUnknown))
                                                        //    user.Send(msgUnknown);

                                                        break;
                                                    }
                                                default:
                                                    {
                                                        Console.WriteLine("Unprocessed client task: {0}", npc.TaskId);
                                                        break;
                                                    }
                                            }
                                            break;
                                        }
                                }
                                break;
                            }
                        #endregion
                        #region 2036 Composition
                        case 2036:
                            {
                                Handler.PlayJournal.Item(user, "compose", () => Handler.CompositionHandler(packet, user));
                                break;
                            }
                        #endregion
                        case 2044:
                            if (user.UsesNative5987Game && NativeRegistered() && user.FinishedLogin)
                                user.HandleOfflineTraining(packet);
                            break;
                        case 2045:
                            if (user.UsesNative5987Game && NativeRegistered() && user.FinishedLogin)
                                TeamClass.AutoInvite(user, packet);
                            break;
                        #region 2048 Lock
                        case 2048:
                            {
                                uint id = BitConverter.ToUInt32(packet, 4);
                                if (user.Inventory.ContainsKey(id))
                                {
                                    Structures.ItemInfo item = user.Inventory[id];
                                    item.Locked = !item.Locked;
                                    user.Send(Packet.ItemInfoPacket.Create(item, 3));
                                    if (item.Locked)
                                        Database.ModifyItem(1, "Locked", item.UniqueID);
                                    else
                                        Database.ModifyItem(0, "Locked", item.UniqueID);
                                }
                            }
                            break;
                        #endregion
                        #region 2050 Broadcast
                        case 2050:
                            {                            
                                if (!user.UsesNative5987Game || (NativeRegistered() && user.FinishedLogin && user.CanAcceptSessionInput()))
                                    Threads.Broadcast.Handle(user, packet);
                                break;
                            } 
                        #endregion
                        #region 2080: Name change (window 489)
                        case 2080:
                            {
                                if (user.UsesNative5987Game && packet.Length >= 26) user.NativeNameWindow((NameChangePacket)ptr);
                                break;
                            }
                        #endregion
                        #region 2064: Nobility
                        case 2064://nobility
                            {
                                if (user.UsesNative5987Game)
                                {
                                    Nobility2Packet request;
                                    if (!NativeRegistered() || !user.FinishedLogin || user.Map == null) return;
                                    if (Nobility2Packet.TryDecodeNative(packet, out request)) HandleNobility(request);
                                    else user.TraceHandshake("native_nobility_unsupported", packet.Length >= 14 ? packet[4] : 0, packet.Length);
                                    break;
                                }
                                HandleNobility(ptr);
                                break;
                            }
                        #endregion
                        case 1063:
                            if (user.UsesNative5987Game && user.FinishedLogin && NativeRegistered())
                            {
                                var noRewards = NoCrossServerRewards(packet);
                                if (noRewards != null) user.Send(noRewards);
                                else
                                {
                                    var winner = GuildWar.CurrentWinner;
                                    var notice = LocalGuildRewards(packet, winner == null ? null : winner.Name);
                                    if (notice == null) Handler.PlayJournal.Unknown(user, type, packet);
                                    else
                                    {
                                        var list = LocalCtfList(packet, Kernel.CaptureTheFlag);
                                        if (list != null) user.Send(list);
                                        user.SendSystemMsg(notice);
                                        Handler.PlayJournal.Write(user, "guild", "1063 event=1 action=" + BitConverter.ToUInt16(packet, 4) + " reply=" + notice);
                                    }
                                }
                            }
                            break;
                        case 1151:
                            if (user.UsesNative5987Game && user.FinishedLogin && NativeRegistered())
                            {
                                var ranks = FlowerRankReplies(packet, user.UID, Database.FlowerRanking);
                                if (ranks.Count != 0 && packet[4] == 2) ShowReceivedFlowers(user);
                                foreach (var reply in ranks) user.Send(reply);
                                if (ranks.Count == 0) Handler.PlayJournal.Unknown(user, type, packet);
                            }
                            break;
                        case 2219:
                            if (user.UsesNative5987Game && user.FinishedLogin && NativeRegistered())
                            {
                                var eliteStatus = IdleElitePkStatus(packet);
                                if (eliteStatus != null) user.Send(eliteStatus);
                            }
                            break;
                        case 2223:
                            if (user.UsesNative5987Game && user.FinishedLogin && NativeRegistered())
                            {
                                var ranks = ReadEliteStandings(AppDomain.CurrentDomain.BaseDirectory, packet);
                                if (ranks != null) user.Send(ranks);
                            }
                            break;
                        case 2232:
                        case 2252:
                            if (user.UsesNative5987Game && user.FinishedLogin && NativeRegistered())
                            {
                                var teamStatus = IdleTeamPkStatus(packet);
                                if (teamStatus != null) user.Send(teamStatus);
                            }
                            break;
                        case 2245:
                            if (user.UsesNative5987Game && user.FinishedLogin && NativeRegistered() && user.ArenaStats != null)
                            {
                                var stats = InitialTeamQualifierStats(packet, user.Level,
                                    user.ArenaStats.TotalHonor, user.ArenaStats.CurrentHonor);
                                if (stats != null) user.Send(stats);
                            }
                            break;
                        case 2224:
                            if (user.UsesNative5987Game && user.FinishedLogin && NativeRegistered())
                            {
                                var match = Kernel.CaptureTheFlag;
                                bool joining = match != null && match.WaitingPeriod && Kernel.EventInProgress;
                                var status = NativeFlagStatus(packet, joining || (match != null && match.Red != null));
                                if (status == null) break;
                                user.Send(status);
                                if (joining && user.Alive && user.MapID != 1616 && user.MapID != 2060 &&
                                    user.CtfTeam == null)
                                    Handler.OfferFlagInvitation(user, match);
                            }
                            break;
                        case 2430:
                            if (user.UsesNative5987Game && user.FinishedLogin && NativeRegistered() &&
                                packet.Length >= 10 && BitConverter.ToUInt16(packet, 0) == 10)
                            {
                                ushort choice = BitConverter.ToUInt16(packet, 8);
                                Action saveCountry = () => user.SetCountry(choice);
                                if (Kernel.ExclusiveItemWorldBoundaryHeld) saveCountry();
                                else Kernel.TryRunExclusiveItemMutation(saveCountry);
                            }
                            break;
                        case 1150:
                            if (user.UsesNative5987Game && user.FinishedLogin && NativeRegistered() && packet.Length >= 16 &&
                                BitConverter.ToUInt16(packet, 0) >= 16 && BitConverter.ToUInt32(packet, 4) == 0)
                            {
                                Action give = () => SendBouquet(BitConverter.ToUInt32(packet, 8), BitConverter.ToUInt32(packet, 12));
                                if (Kernel.ExclusiveItemWorldBoundaryHeld) give();
                                else if (!Kernel.TryRunExclusiveItemMutation(give))
                                {
                                    Console.WriteLine("NATIVE_FLOWER refused busy sender={0} recipient={1} item={2}", user.UID, BitConverter.ToUInt32(packet, 8), BitConverter.ToUInt32(packet, 12));
                                    user.TellAlways("Flowers could not be sent. Please try again.");
                                }
                            }
                            break;
                        case 1036:
                            {
                                if (!user.UsesNative5987Game || !user.FinishedLogin || !NativeRegistered()) break;
                                var reply = TrainingExpReply(packet);
                                if (reply == null) break;
                                user.Send(reply);
                                if (packet[8] == 1)
                                    user.TellAlways("Below level 130, Heaven Blessing grants XP automatically every 10 minutes while alive, grounded and not away.");
                                else if (packet[8] == 2)
                                    user.TellAlways("There is no hunting training XP to claim.");
                                break;
                            }
                        case 1038:
                            {
                                if (!user.UsesNative5987Game || !user.FinishedLogin) break;
                                uint[] stones = Player.ReadStones(packet);
                                if (stones == null) break;
                                string no = null;
                                Handler.PlayJournal.Item(user, "solidify", () => no = user.NativeSolidify(BitConverter.ToUInt32(packet, 8), BitConverter.ToUInt16(packet, 4) == 1, stones));
                                if (no != null) user.SendSystemMsg(no);
                                break;
                            }
                        #region 2076: Apply Refinery
                        case 2076:
                            {
                                if (user.UsesNative5987Game)
                                {
                                    if (packet.Length < 16 || !user.FinishedLogin || BitConverter.ToUInt16(packet, 4) > 1) break;
                                    uint refined = BitConverter.ToUInt32(packet, 8), stuff = BitConverter.ToUInt32(packet, 12); bool soul = BitConverter.ToUInt16(packet, 4) == 1; string no = null;
                                    Handler.PlayJournal.Item(user, "refine artifact=" + soul, () => no = user.NativeRefine(refined, stuff, soul));
                                    if (no != null) user.SendSystemMsg(no);
                                    break;
                                }
                                switch (BitConverter.ToUInt32(packet, 4))
                                {
                                    #region Refinery Item
                                    case 0:
                                        {
                                            uint mainuid = BitConverter.ToUInt32(packet, 8);
                                            uint minoruid = BitConverter.ToUInt32(packet, 12);
                                            Structures.ItemInfo main = user.Equipment.GetItemByUID(mainuid);
                                            if (main == null)
                                                return;
                                            if (!user.Inventory.ContainsKey(minoruid))
                                                return;
                                            Structures.ItemInfo minor = user.Inventory[minoruid];

                                            //check subtype!

                                            var mainType = Calculations.Items.TypeOfItem(main.StaticID);
                                            var refineryType = ServerDatabase.Context.Refinerytypes.GetByIdCached(minor.StaticID).ItemSubtype;

                                            bool canUse = false;
                                            switch (refineryType)
                                            {
                                                case 110://head
                                                    canUse = ((main.StaticID >= 111003 && main.StaticID <= 118309) || (main.StaticID >= 123000 && main.StaticID <= 123309) || (main.StaticID >= 141003 && main.StaticID <= 143309));
                                                    break;
                                                case 120://neck
                                                    canUse = (main.StaticID >= 120001 && main.StaticID <= 120269);
                                                    break;
                                                case 121://bag
                                                    canUse = (main.StaticID >= 121003 && main.StaticID <= 121269);
                                                    break;
                                                case 139://armor
                                                    canUse = (main.StaticID >= 130003 && main.StaticID <= 136309);
                                                    break;
                                                case 150://ring
                                                    canUse = (main.StaticID >= 150000 && main.StaticID <= 150320);
                                                    break;
                                                case 151://heavyRing
                                                    canUse = (main.StaticID >= 151013 && main.StaticID <= 151269);
                                                    break;
                                                case 152://brace
                                                    canUse = (main.StaticID >= 152013 && main.StaticID <= 152279);
                                                    break;
                                                case 160://boot
                                                    canUse = (main.StaticID >= 160013 && main.StaticID <= 160249);
                                                    break;
                                                case 421://bs
                                                    canUse = (main.StaticID >= 421003 && main.StaticID <= 421439);
                                                    break;
                                                case 444://1h
                                                    canUse = ((main.StaticID >= 410003 && main.StaticID <= 420439) || (main.StaticID >= 422000 && main.StaticID <= 490439) || (main.StaticID >= 601000 && main.StaticID <= 610439));
                                                    break;
                                                case 500://bow
                                                    canUse = (main.StaticID >= 500003 && main.StaticID <= 500429);
                                                    break;
                                                case 555://2h
                                                    canUse = (main.StaticID >= 510003 && main.StaticID <= 580439);
                                                    break;
                                                case 900://shield
                                                    canUse = (main.StaticID >= 900000 && main.StaticID <= 900309);
                                                    break;
                                            }

                                            if (!canUse)
                                            {
                                                user.SendMessage("SYSTEM", user.Name, "Error! Cannot apply this type of refinery to a " + main.ItemtypeData.Value.Name, uint.MaxValue, ChatType.Center);
                                                return;
                                            }

                                            if (main.RefineryData != null)
                                            {
                                                main.RefineryData.Delete();
                                            }
                                            main.RefineryData = new Structures.ItemRefinery();
                                            main.RefineryData.CreateRefinery(main.UniqueID, minor.StaticID, user.VipLevel);

                                            main.RefineryData.SaveInfo();
                                            user.Send(RefineryInfoPacket.Create(main));
                                            user.RemoveItem(minor);
                                            user.RecalculateAttack();
                                            user.SendMessage("SYSTEM", user.Name, "Success! Refinery bonuses have been added to your " + main.ItemtypeData.Value.Name + ". Please check.", uint.MaxValue, ChatType.Center);

                                            break;
                                        }
                                    #endregion
                                    #region Artifact Item
                                    case 1:
                                        {
                                            uint mainuid = BitConverter.ToUInt32(packet, 8);
                                            uint minoruid = BitConverter.ToUInt32(packet, 12);
                                            if (!user.Inventory.ContainsKey(minoruid))
                                                return;
                                            if (!user.Inventory.ContainsKey(mainuid))
                                                return;
                                            Structures.ItemInfo main = user.Inventory[mainuid];
                                            Structures.ItemInfo minor = user.Inventory[minoruid];

                                            if (!user.HasItem(1088001, (int)minor.ItemtypeData.Value.DragonSoulReq))
                                                return;
                                            if (minor.ItemtypeData.Value.Requirements.Level > main.ItemtypeData.Value.Requirements.Level)
                                                return;
                                            user.RemoveItem(1088001, (int)minor.ItemtypeData.Value.DragonSoulReq);
                                            if (main.ArtifactData != null)
                                                main.ArtifactData.Delete();
                                            main.ArtifactData = new Structures.ItemRefinery();
                                            main.ArtifactData.CreateArtifact(main.UniqueID, minor.StaticID, user.VipLevel);
                                            main.ArtifactData.SaveInfo();
                                            user.RemoveItem(minor);
                                            user.Send(RefineryInfoPacket.Create(main));
                                            user.SendMessage("SYSTEM", user.Name, "Success! Artifact bonuses have been added to your " + main.ItemtypeData.Value.Name + ". Please check.", uint.MaxValue, ChatType.Center);
                                            user.Recalculate();
                                            break;
                                        }
                                    #endregion
                                }
                                break;
                            }
                        #endregion
                        #region Poker Shit
                        case 2090:
                            {
                                PokerScreen receive = ptr;
                                receive.characteruid = user.UID;
                                //receive.PlayerStatus = PlayerPokerStatus.Normal;
                                Console.WriteLine("Seat Testing ID: " + receive.SeatID);                                
                                user.Send(receive);
                                break;
                            }
                        case 2096:
                            {
                                Poker2096 receive = ptr;
                                switch (receive.Type)
                                {
                                    case 1://Player is leaving!                                  
                                        receive.Subtype = Kernel.Table.ID;//Table we are leaving
                                        receive.UID = user.UID;//who is leaving
                                        user.Send(receive);//WORKS to remove from main screen... we now just need something to remove from the sitting state... which would be... 2171?

                                        //This EXACT packet is being used to make players stand up from table... why the fuck won't it work?
                                        PokerAction tryRemove = new PokerAction
                                        {
                                            ActionType = PokerActionType.LeaveTable,
                                            TargetID = Kernel.Table.UID,
                                            Sender = user.UID,
                                            SeatID = user.PokerSeat
                                        };
                                        user.SendToScreen(tryRemove, true);
                                        //Remove us from players and update screen with how many are playing
                                        Kernel.Table.Users.Remove(user);
                                        user.SendToScreen(new Packet.DataPacket
                                        {
                                            Id = Kernel.Table.UID,
                                            Data1 = (uint)(Kernel.Table.Users.Count),
                                            Action = (DataAction)235
                                        }, true);

                                        //This can respawn table to us causing us to not be sitting... this is WRONG though
                                        //user.Send(SpawnTable.Create(Kernel.Table));
                                        break;
                                }
                                break;
                            }
                        #endregion
                        case 2101:
                            if (user.UsesNative5987Game && user.FinishedLogin && packet.Length == 88 &&
                                BitConverter.ToUInt16(packet, 0) == 80 && packet[4] <= 9)
                            {
                                var guild = user.Guild;
                                if (guild != null) guild.SendDonationBoard(user, packet[4]);
                            }
                            break;

                        case 2203:
                            if (user.UsesNative5987Game && user.FinishedLogin && packet.Length == 36 &&
                                BitConverter.ToUInt16(packet, 0) == 28)
                            {
                                var guild = user.Guild;
                                if (guild != null)
                                    guild.Arsenal(user, BitConverter.ToUInt16(packet, 4), BitConverter.ToInt32(packet, 8),
                                        BitConverter.ToInt32(packet, 16));
                            }
                            break;

                        case 2227:
                            if (user.UsesNative5987Game && user.FinishedLogin && user.Guild != null)
                            {
                                var notice = GuildPacket.NewRecruitNotice(packet, user.GuildId);
                                if (notice == null) break;
                                if (user.GuildRank != GuildRank.GuildLeader)
                                    user.SendSystemMsg("Only the guild leader can post a recruitment notice.");
                                else
                                {
                                    user.Send(notice);
                                    user.SendSystemMsg("You can preview the recruitment form. Publishing is unavailable.");
                                }
                            }
                            break;

                        #region 2102: Guild Member List

                        case 2102:
                            {
                                if (user.UsesNative5987Game)
                                {
                                    // 0 is the member list, 1 a list of helpers that this server does not have.
                                    if (packet.Length >= 24 && BitConverter.ToUInt16(packet, 4) == 0 && user.Guild != null) user.Guild.SendMemberList(user, BitConverter.ToInt32(packet, 8));
                                    break;
                                }
                                GuildMemberPacket received = ptr;

                                var guildId = user.GuildId;
                                var guild = GuildManager.GetGuild(guildId);
                                if (guild == null) return;

                                guild.SendMemberList(user, received.StartIndex);
                                break;
                            }

                        #endregion
                        #region 2171: PokerAction
                        case 2171:
                            {
                                PokerAction receive = ptr;
                                //we need to pull table by table ID!
                                switch (receive.ActionType)
                                {
                                    case PokerActionType.JoinTable://join??
                                        Kernel.Table.Users.Add(user);//we add us to users
                                        //we send the updated player count to screen?
                                        user.SendToScreen(new Packet.DataPacket
                                        {
                                            Id = receive.TargetID,
                                            Data1 = (uint)(Kernel.Table.Users.Count),
                                            Action = (DataAction)235
                                        }, true);
                                        user.SendToScreen(receive, true);
                                        user.PokerSeat = receive.SeatID;

                                        //send us to members
                                        foreach (Player loop in Kernel.Table.Users)
                                            loop.Send(PokerScreen.Create(Kernel.Table, user));
                                        //send members to us
                                        foreach (Player loop in Kernel.Table.Users)
                                            user.Send(PokerScreen.Create(Kernel.Table, loop));
                                        break;
                                    case PokerActionType.Watch:
                                        Kernel.WriteLine(user.Name + " wants to watch table UID: " + Kernel.Table.UID);
                                        break;
                                    default:
                                        Console.WriteLine("Unknown poker action type from player: " + user.Name);
                                        break;
                                }
                                Kernel.Table.HandleAction(receive, user);//Watch or join                                             
                                break;
                            }
                        #endregion
                        #region 2205 Arena Action
                        case 2205:
                            {
                                ArenaAction receive = packet;
                                switch (receive.DialogID)
                                {
                                    case 0://signup
                                        {
                                            ArenaQualifier.DoSignup(user);
                                            Kernel.WriteLine(user.Name + " joining arena");
                                            user.Send(packet);
                                            user.Send(user.ArenaStats);
                                            user.Send(ArenaQualifier.BuildPacket(1));
                                            break;
                                        }
                                    case 1://quit waiting
                                        {
                                            ArenaQualifier.DoQuit(user);
                                            user.Send(packet);
                                            break;
                                        }
                                    case 3:
                                        {
                                            switch (receive.OptionID)
                                            {
                                                case 1:

                                                    ArenaQualifier.DoAccept(user);
                                                    break;
                                                case 2:
                                                    ArenaQualifier.DoGiveUp(user);
                                                    break;
                                            }
                                            break;
                                        }
                                    case 4:
                                        {
                                            ArenaQualifier.DoQuit(user);
                                            break;
                                        }
                                    case 5:
                                        {
                                            Kernel.WriteLine("buying arena points");
                                            if (user.UsesNative5987Game)
                                            {
                                                user.BuyArenaPoints();
                                                break;
                                            }
                                            if (user.ArenaStats.ArenaPoints <= 1500)
                                            {
                                                if (user.Money >= 9000000)
                                                {
                                                    user.Money -= 9000000;
                                                    user.ArenaStats.ArenaPoints += 1500;
                                                    Database.ModifyCharacter(user.ArenaStats.ArenaPoints, "ArenaPoints", user.UID);
                                                    user.Send(user.ArenaStats);
                                                }
                                            }
                                            break;
                                        }
                                    case 10:
                                        {
                                            Kernel.WriteLine("win/lose dialog???");
                                            switch (receive.OptionID)
                                            {
                                                case 0:
                                                    {
                                                        ArenaQualifier.DoSignup(user);
                                                        Kernel.WriteLine("do signup???");
                                                        break;
                                                    }
                                            }
                                            break;
                                        }
                                }
                                break;
                            }
                        #endregion
                        #region 2206 RequestGroupList
                        case 2206:
                            {
                                user.Send(ArenaQualifier.BuildPacket(BitConverter.ToUInt16(packet, 4)));
                                break;
                            }
                        #endregion
                        #region 2207 Show Rankings Page
                        case 2207:
                            {
                                if (packet.Length >= 8 && BitConverter.ToUInt16(packet, 0) >= 8)
                                {
                                    ushort kind = BitConverter.ToUInt16(packet, 4);
                                    if (kind <= 1)
                                        user.Send(Database.ArenaRankPage(kind, BitConverter.ToUInt16(packet, 6)));
                                }
                                break;
                            }
                        #endregion
                        #region 2208 Arena Request Winners
                        case 2208:
                            user.Send(Packet.ArenaWiners.Create());
                            break;
                        #endregion
                        #region 2209 Request My ArenaStats
                        case 2209:
                            user.Send(user.ArenaStats);
                            break;
                        #endregion
                        #region Spectate Fight
                        /*
                    case 2211:
                        {
                            ushort Type = BitConverter.ToUInt16(packet, 4);
                            uint Fighter = BitConverter.ToUInt32(packet, 6);
                            if (Type == 0)
                            {
                                if (ServerBase.Kernel.GamePool.ContainsKey(Fighter))
                                {
                                    Client.GameState Client = ServerBase.Kernel.GamePool[Fighter];
                                    if (Client.QualifierGroup != null)
                                    {
                                        if (Client.QualifierGroup.Inside)
                                        {
                                            if (!Client.QualifierGroup.Done)
                                            {
                                                Client.QualifierGroup.BeginWatching(client);
                                            }
                                        }
                                    }
                                }
                            }
                            else if (Type == 1)
                            {
                                Game.ConquerStructures.Arena.QualifyEngine.DoLeave(client);
                            }
                            else if (Type == 4)
                            {
                                string name = "";
                                for (int c = 22; c < packet.Length; c++)
                                {
                                    if (packet[c] != 0)
                                        name += (char)packet[c];
                                    else
                                        break;
                                }
                                Game.ConquerStructures.Arena.QualifyEngine.DoCheer(client, name);
                            }
                            break;
                        }*/
                        #endregion
                        #region 10005: Walk
                        case 10005:
                            {
                                WalkPacket receive;
                                if (user.UsesNative5987Game)
                                {
                                    if (!NativeRegistered() || !user.FinishedLogin || user.Map == null || !user.NativeMovementStateAllowed() ||
                                        !WalkPacket.TryDecodeNativeWalk(packet, user.UID, out receive)) { TraceNativeWalkShape(packet); CorrectNativePosition("walk_rejected_shape"); return; }
                                    if (!Player.NativeWalkModeAllowed(user.Alive, receive.Mode)) { CorrectNativePosition("walk_rejected_mode"); return; }
                                    uint stepTime = Native.timeGetTime();
                                    bool riding = user.ContainsFlag1(Effect1.Riding);
                                    if (receive.Mode == MoveMode.Mount && !riding) { CorrectNativePosition("walk_rejected_no_horse"); return; }
                                    if (riding && user.Vigor < (receive.Mode == MoveMode.Mount ? 2u : 1u))
                                    { user.RemoveFlag1(Effect1.Riding); CorrectNativePosition("walk_out_of_vigor"); return; }
                                    if (unchecked(stepTime - user.LastWalk) < StepPause(riding || FastNow(stepTime))) { CorrectNativePosition("walk_rejected_timing"); return; }
                                }
                                else receive = ptr;
                                if (user.StatusSet.ContainsKey(StatusType.ReviveProtection))
                                    user.DetachStatus(StatusType.ReviveProtection);
                                if (!user.UsesNative5987Game) user.LastWalk = Native.timeGetTime();
                                // X29-13: remember a melee attack on a player; a step toward him keeps it below.
                                var chase = user.AttackPacket;
                                var chased = AttackProcessor.PursuedPlayer(user, chase);
                                int chaseBefore = chased == null ? 0 : Calculations.Movement.Distance(user, chased);
                                if(!user.ContainsFlag1(Effect1.Vortex))
                                    user.AttackPacket = null;
                                user.Action = ConquerAction.None;


                                var dir = 0;
                                int newX = 0, newY = 0;

                                switch (receive.Mode)
                                {
                                    case MoveMode.Walk:
                                    case MoveMode.Run:
                                        {
                                            dir = (int)receive.Direction % 8;
                                            newX = user.X + Common.DeltaX[dir];
                                            newY = user.Y + Common.DeltaY[dir];
                                            if (!user.UsesNative5987Game && user.ContainsFlag1(Effect1.Riding))
                                            {
                                                user.Vigor -= 1;
                                            }
                                            break;
                                        }
                                    case MoveMode.Mount:
                                        {
                                            dir = (int)receive.Direction % 24;
                                            newX = user.X + (user.UsesNative5987Game ? WalkPacket.MountX[dir] : Common.DeltaMountX[dir]);
                                            newY = user.Y + (user.UsesNative5987Game ? WalkPacket.MountY[dir] : Common.DeltaMountY[dir]);
                                            if (!user.UsesNative5987Game && user.ContainsFlag1(Effect1.Riding))
                                            {
                                                user.Vigor -= 2;
                                            }
                                            break;
                                        }
                                }

                                if (user.UsesNative5987Game)
                                {
                                    DMapLoader.DMap nativeMap;
                                    if (!Kernel.DmapHandler.Maps.TryGetValue((int)user.MapID, out nativeMap) ||
                                        nativeMap == null || !IsWalkableSpawn(nativeMap.Width, nativeMap.Height, newX, newY, nativeMap.Check) ||
                                        (receive.Mode == MoveMode.Mount && !RidePassable(nativeMap.Width, nativeMap.Height, user.X, user.Y, newX, newY, nativeMap.Check)))
                                    { CorrectNativePosition("walk_rejected_map", newX, newY); return; }
                                }
                                if (user.UsesNative5987Game ? MoveWithPortalHistory(new Point(newX, newY)) : user.Map.Translate(user, new Point(newX, newY)))
                                {
                                    if (user.UsesNative5987Game) { user.LastWalk = Native.timeGetTime(); SetNativeAway(false); dir %= 8; }
                                    if (user.UsesNative5987Game && user.ContainsFlag1(Effect1.Riding))
                                    {
                                        user.Vigor -= Math.Min(user.Vigor, receive.Mode == MoveMode.Mount ? 2u : 1u);
                                        user.Send(Packet.SteedVigor.Create(user.Vigor));
                                    }
                                    user.Direction = (byte)dir;
                                    user.SendToScreen(receive, true);
                                    if (user.UsesNative5987Game) user.TraceNativeMovement("walk_accepted", user.X, user.Y);
                                    user.UpdateBroadcastSet();
                                    if (chased != null && !user.ContainsFlag1(Effect1.Vortex) && AttackProcessor.KeepsPursuit(user, chase, chaseBefore))
                                        user.AttackPacket = chase;
                                }
                                else if (user.UsesNative5987Game) { CorrectNativePosition("walk_rejected_translation"); return; }
                                if ((!user.UsesNative5987Game || user.Alive) && user.ContainsFlag2(Effect2.CaryingFlag) && Kernel.CaptureTheFlag != null && user.Map.ID == 2060)
                                {
                                    //check dist to own base...
                                    if (Calculations.Movement.Distance(user.X, user.Y, user.CtfTeam.Flag.X, user.CtfTeam.Flag.Y) < 8 && user.CtfTeam.FlagAtBase)
                                    {
                                        user.CtfTeam.Capture(user);
                                    }

                                }
                                break;
                            }
                        #endregion
                        #region 10010: General Data
                        case 10010:
                            {
                                if (BitConverter.ToUInt16(packet, 0) < 37) return;
                                DataPacket receive;
                                bool knownNativePortal = false;
                                ushort namedX = 0, namedY = 0;
                                if (user.UsesNative5987Game)
                                {
                                    Player registered;
                                    if (!Kernel.Clients.TryGetValue(user.UID, out registered) || !object.ReferenceEquals(registered, user)) return;
                                    if (packet.Length >= 26)
                                    {
                                        ushort action = BitConverter.ToUInt16(packet, 24);
                                        if (action == 94)
                                        {
                                            HandleNativeCityRevive(packet);
                                            return;
                                        }
                                        if (action == 97 || action == 251 || action == 132)
                                        {
                                            HandleNativeCompletion(packet);
                                            return;
                                        }
                                    }
                                    if (packet.Length >= 26 && BitConverter.ToUInt16(packet, 24) == 161)
                                    {
                                        bool away;
                                        if (user.FinishedLogin && DataPacket.TryDecodeNativeAway(packet, user.UID, out away))
                                            SetNativeAway(away && user.Alive, true);
                                        return;
                                    }
                                    if (packet.Length >= 26 && BitConverter.ToUInt16(packet, 24) == 137)
                                    {
                                        HandleNativeJump(packet);
                                        return;
                                    }
                                    ushort portalX, portalY;
                                    if (user.FinishedLogin && user.CanAcceptSessionInput() && user.Map != null &&
                                        DataPacket.TryDecodeNativeWorldAction(packet, user.UID, out receive))
                                    {
                                        // The original handler expects the portal's own tile here.
                                        if (receive.Action == DataAction.ChangeMap)
                                        {
                                            namedX = receive.Data1Low; namedY = receive.Data1High;
                                            Handler.PlayJournal.Write(user, "portal", "named=" + namedX + "," + namedY + " extra=" + receive.Data3);
                                            if (Handlers.Portal.FindRequested((uint)user.Map.ID, user.X, user.Y, namedX, namedY, out portalX, out portalY))
                                            { receive.Data1Low = portalX; receive.Data1High = portalY; knownNativePortal = true; }
                                        }
                                    }
                                    else if (user.FinishedLogin && packet.Length >= 26 && BitConverter.ToUInt16(packet, 24) == (ushort)DataAction.ChangeMap)
                                    {
                                        Console.WriteLine("PORTAL_REQUEST_REJECTED shape len={0} map={1} x={2} y={3}", packet.Length, user.MapID, user.X, user.Y);
                                        user.ReloadNativePlace();
                                        return;
                                    }
                                    else if (!DataPacket.TryDecodeNativeLogin(packet, user.UID, out receive))
                                    {
                                        if (!user.FinishedLogin) user.TraceHandshake("native_action_not_supported", packet.Length >= 26 ? BitConverter.ToUInt16(packet, 24) : 0, packet.Length);
                                        return;
                                    }
                                    else user.TraceHandshake("native_login_action", (int)receive.Action, packet.Length);
                                }
                                else receive = ptr;
                                switch (receive.Action)
                                {
                                    #region DieQuestion
                                    case DataAction.DieQuestion:
                                        user.ToGhost();
                                        break;
                                    #endregion
                                    #region EndTransform
                                    case DataAction.AbortTransform:

                                        user.AttackPacket = null;
                                        user.Transformation = 0;
                                        break;

                                    #endregion
                                    #region EndFly
                                    case DataAction.EndFly:
                                        user.RemoveFlag1(Effect1.Fly);
                                        break;
                                    #endregion
                                    #region ViewGears
                                    case DataAction.QueryFriendEquip:
                                    case DataAction.QueryEquipment:
                                        {                                            
                                            if (!Kernel.Clients.ContainsKey(receive.Data1))
                                                return;
                                            Player target = Kernel.Clients[receive.Data1];
                                            target.SendAppearanceTo(user);
                                            for (byte i = 1; i <= (int)ItemLocation.Steed; i++)
                                            {
                                                var item = target.Equipment.GetItemBySlot((ItemLocation)i);
                                                if (item == null) continue;
                                                if (!item.ItemtypeData.HasValue) continue;
                                                user.Send(Packet.ViewItem.Create(target.UID, item));
                                                if (item.RefineryData != null || item.ArtifactData != null)
                                                    user.Send(Packet.RefineryInfoPacket.Create(item));
                                            }

                                            user.Send(StringPacket.Create(StringAction.QueryMate, target.Spouse));
                                            if (user.UsesNative5987Game) ShowReceivedFlowers(target);

                                            //StringPacket sp = new StringPacket();
                                            //sp.Strings = new NetStringPacker();
                                            //sp.UID = user.UID;
                                            //sp.Type = 16;
                                            //sp.Strings.AddString(target.Spouse);
                                            //user.Send(sp);
                                            //sp.Type = 10;
                                            //user.Send(sp);
                                            break;
                                        }

                                    #endregion
                                    #region Revive
                                    case DataAction.Revive:
                                        {
                                            user.AttachStatus(StatusType.ReviveProtection, 0, 5);
                                            user.AttackPacket = null;
                                            if (!user.Alive && DateTime.Now > user.KilledAt.AddSeconds(19))
                                            {
                                                user.DelayedActions.RemoveAction(DelayedActionType.ToGhost);
                                                var priorMap = user.Map;
                                                var priorX = user.X;
                                                var priorY = user.Y;
                                                user.Stamina = user.MaxStamina;
                                                user.Health = user.MaxHealth;
                                                user.RemoveFlag1(Effect1.Ghost);
                                                user.RemoveFlag1(Effect1.Dead);
                                                user.Transformation = 0;
                                                var mq = user.Map.QueryScreen(user);
                                                foreach (ILocatableObject o in mq)
                                                {
                                                    if (o is Monster && !Kernel.ActiveMonsters.Contains(o) && (o as Monster) != null)
                                                        Kernel.ActiveMonsters.Add(o as Monster);
                                                }
                                                Packet.UseSpell tosend = new Packet.UseSpell
                                                {
                                                    SpellID = 1050,
                                                    TargetX = user.X,
                                                    TargetY = user.Y,
                                                    AttackerID = user.UID,
                                                };
                                                tosend.AddTarget(user.UID, 0, true);
                                                if (user.Map.ID == 1038)
                                                { user.CanEnterGW = DateTime.Now.AddMinutes(5); user.ChangeMap(438, 379, 1002); }
                                                else if (user.Map.ID == 2060 && Kernel.CaptureTheFlag != null)
                                                {
                                                    if (Kernel.CaptureTheFlag.Red.Members.Contains(user))
                                                    {
                                                        Point rezPt = Kernel.CaptureTheFlag.RedSpawns[Kernel.RandomNext(0, 1)];
                                                        user.ChangeMap((ushort)rezPt.X, (ushort)rezPt.Y, 2060);
                                                    }
                                                    if (Kernel.CaptureTheFlag.Blue.Members.Contains(user))
                                                    {
                                                        Point rezPt = Kernel.CaptureTheFlag.BlueSpawns[Kernel.RandomNext(0, 1)];
                                                        user.ChangeMap((ushort)rezPt.X, (ushort)rezPt.Y, 2060);
                                                    }
                                                    if (Kernel.CaptureTheFlag.White != null)
                                                        if (Kernel.CaptureTheFlag.White.Members.Contains(user))
                                                        {
                                                            Point rezPt = Kernel.CaptureTheFlag.WhiteSpawns[Kernel.RandomNext(0, 1)];
                                                            user.ChangeMap((ushort)rezPt.X, (ushort)rezPt.Y, 2060);
                                                        }
                                                    if (Kernel.CaptureTheFlag.Black != null)
                                                        if (Kernel.CaptureTheFlag.Black.Members.Contains(user))
                                                        {
                                                            Point rezPt = Kernel.CaptureTheFlag.BlackSpawns[Kernel.RandomNext(0, 1)];
                                                            user.ChangeMap((ushort)rezPt.X, (ushort)rezPt.Y, 2060);
                                                        }
                                                }
                                                else if (Kernel.CQMAP.ContainsKey(user.Map.ID) && user.Map.DynamicID == user.Map.ID)
                                                {
                                                    var currentMap = Kernel.CQMAP[user.Map.ID];
                                                    if (currentMap.RebornMap != user.MapID && Kernel.CQMAP.ContainsKey(user.MapID))                                                    
                                                        currentMap = Kernel.CQMAP[currentMap.RebornMap];    
                                                    user.ChangeMap(currentMap.StartX, currentMap.StartY, currentMap.RebornMap);
                                                }
                                                else
                                                    Console.WriteLine("No map info loaded for map ID: " + user.Map.ID);
                                                if (user.Map == priorMap && user.X == priorX && user.Y == priorY)
                                                    user.RefreshRevivedAppearance();
                                                user.SendToScreen(tosend, true);
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region Request Surroundings
                                    case DataAction.GetSurroundings:
                                        {
                                            if (user.UsesNative5987Game)
                                            {
                                                CloseNativeBooth(user.Shop, () => user.UpdateBroadcastSet(true));
                                                break;
                                            }
                                            if (user.FinishedLogin)
                                                user.UpdateBroadcastSet(true);
                                            if (user.Shop != null && user.Shop.Vending)
                                                user.Shop.StopVending();
                                            break;
                                        }

                                    #endregion
                                    #region Change Action
                                    case DataAction.ChangeAction:
                                        {
                                            if (user.Action != ConquerAction.Sit && (ConquerAction)receive.Data1Low == ConquerAction.Sit)
                                                user.SitAt = DateTime.Now;
                                            user.Action = (ConquerAction)receive.Data1Low;
                                            if (user.UsesNative5987Game)
                                            {
                                                // Only the live broadcast carries the effect. Spawn retains the pose.
                                                receive.Data1High = 0;
                                                if (user.Action == ConquerAction.Cool)
                                                {
                                                    receive.Data1 = receive.Data2 = user.CoolCommand(DateTime.UtcNow,
                                                        user.Alive && user.Transformation == 0 && !user.ContainsFlag1(Effect1.Riding) &&
                                                        !user.ContainsFlag1(Effect1.Dead) && !user.ContainsFlag1(Effect1.Ghost));
                                                    user.SendToScreen(receive, true);
                                                    break;
                                                }
                                            }
                                            user.SendToScreen(receive, false);
                                            break;
                                        }
                                    #endregion
                                    #region Change Direction
                                    case DataAction.ChangeDirection:
                                        {
                                            user.Direction = (byte)receive.Direction;
                                            user.SendToScreen(receive, false);
                                            break;
                                        }
                                    #endregion
                                    #region PkMode
                                    case DataAction.SetPkMode: 
                                        if (!user.ContainsFlag1(Effect1.Vortex)) 
                                        user.AttackPacket = null;
                                        if (user.UsesNative5987Game) user.SetNativeAttackMode(receive.Data1);
                                        else
                                        {
                                            user.AttackMode = (PkMode)receive.Data1Low;
                                            user.Send(receive);
                                        }
                                        break;
                                    #endregion
                                    #region Request Friends
                                    case DataAction.GetGoodFriend:
                                        {
                                            user.CreateAllFriend();
                                            user.SendFriendInfo();

                                            Database.PullProfs(user);
                                            if (!user.UsesNative5987Game) Database.PullSkills(user);
                                            else if (!NativeLoginSkills(true)) { user.Disconnect(false); return; }
                                            Database.LoadTitles(user);
                                            user.LoadVip();
                                            UpdatePacket update = UpdatePacket.Create(user.UID);

                                            if (user.LuckyTimeEnds > DateTime.Now)
                                                update.AddUpdate(UpdateType.LuckyTimeTimer, Database.MsFromNow(user.LuckyTimeEnds));
                                            if (user.BlessingEnds > DateTime.Now)
                                            {
                                                user.AddFlag1(Effect1.HeavenBless);
                                                update.AddUpdate(UpdateType.HeavensBlessing, user.BlessingSeconds());
                                                update.AddUpdate(UpdateType.OnlineTraining, 0);
                                                user.NextOnlineTGExp = DateTime.Now.AddMinutes(10);
                                            }
                                            if (user.ExpBoostEnds > DateTime.Now)
                                                update.AddUpdate(UpdateType.DoubleExpTimer, Database.SecondsFromNow(user.ExpBoostEnds));
                                            update.AddUpdate(UpdateType.VIPLevel, user.VipLevel);
                                            update.AddUpdate(UpdateType.Merchant, 255);
                                            update.AddUpdate(UpdateType.QuizPoints, 10000);
                                            update.AddUpdate(UpdateType.PkPt, user.PkPoints);
                                            user.Send(update);
                                            if (user.UsesNative5987Game) user.SendVipRights(user.VipLevel);
                                            user.TellVipAtLogin();
                                            user.Send(receive);

                                            break;
                                        }

                                    #endregion
                                    #region Change Face
                                    case DataAction.ChangeFace:
                                        if (user.UsesNative5987Game)
                                        {
                                            string refusal = user.ChangeVipAvatar(receive.Data1);
                                            if (user.CanAcceptSessionInput())
                                            {
                                                if (refusal == null) user.Send(receive);
                                                else user.SendSystemMsg(refusal);
                                            }
                                            break;
                                        }
                                        if (user.Money > 500)
                                        {
                                            user.Money -= 500;
                                            user.Face = receive.Data1Low;
                                            user.Send(receive);
                                        }
                                        break;
                                    #endregion
                                    #region Request Hotkeys
                                    case DataAction.GetItemSet:
                                        {
                                            Player registered;
                                            if (!Kernel.Clients.TryGetValue(user.UID, out registered) || !object.ReferenceEquals(registered, user)) return;
                                            if (!TryBeginWorldInitialization(ref worldInitializationStarted)) return;
                                            if (!ValidateWorldSpawn(user)) { Console.WriteLine("WORLD_SPAWN_REJECTED"); user.Client.Close(); return; }
                                            if (user.UsesNative5987Game && !NativeLoginSkills(false)) { user.Disconnect(false); return; }
                                            user.Send(receive);
                                            if (!Kernel.Maps.ContainsKey(user.MapID))
                                                Kernel.Maps.Add(user.MapID, new Map(user.MapID, user.MapID));
                                            if (!Kernel.Maps[user.MapID].Insert(user)) { user.Client.Close(); return; }
                                            // time to remove expired refineries/artifacts
                                            Database.DeleteExpiredEffects(user.UID);

                                            if (!Database.LoadGears(user) && user.UsesNative5987Game)
                                            {
                                                Console.WriteLine("NATIVE_ITEM_LOAD_REJECTED");
                                                user.Disconnect(false);
                                                return;
                                            }
                                            user.Equipment.DisplayGears();
                                            user.SendAttackMode();
                                            if (!user.FinishedLogin && user.TrainingLoginUtc == DateTime.MinValue) user.TrainingLoginUtc = DateTime.UtcNow;
                                            user.FinishedLogin = true;
                                            if (user.UsesNative5987Game && !user.Equipment.SeparateNativeHands())
                                            {
                                                Console.WriteLine("NATIVE_HAND_REPAIR_FAILED uid={0}", user.UID);
                                                user.Disconnect(false);
                                                return;
                                            }
                                            user.ShowNameColour();
                                            if (user.UsesNative5987Game)
                                            {
                                                GuildWar.Title(user); // Include the winner in the first visible spawn.
                                                user.ShowCountryTo(user);
                                            }
                                            if (user.LoginLocationNotice != null)
                                            {
                                                // SendMessage can discard a line within 500 ms of another message.
                                                user.Send(new TalkPacket("SYSTEM", user.Name, user.LoginLocationNotice, string.Empty, uint.MaxValue, ChatType.System));
                                                user.LoginLocationNotice = null;
                                            }

                                            user.AttachStatus(StatusType.ReviveProtection, 0, 10);
                                            user.SendMOTD();
                                            user.Recalculate();
                                            if (user.UsesNative5987Game)
                                            {
                                                Player.CleanupStep("offline_training", user.ShowTraining);
                                                Player.CleanupStep("freeze_claim", () => Handlers.Events.EliminationMatch.ClaimParticipation(user));
                                                var hud = UpdatePacket.Create(user.UID);
                                                hud.AddUpdate(UpdateType.MaxHitpoints, (ulong)user.MaxHealth);
                                                hud.AddUpdate(UpdateType.HP, (ulong)user.Health);
                                                hud.AddUpdate(UpdateType.MaxMana, (ulong)user.MaxMana);
                                                hud.AddUpdate(UpdateType.Mana, (ulong)user.Mana);
                                                hud.AddUpdate(UpdateType.Experience, user.Experience);
                                                hud.AddUpdate(UpdateType.Stamina, (ulong)user.Stamina);
                                                // Existing receiver cases use one 32-bit value (EXP remains 64-bit).
                                                // Re-publish the server snapshot after equipment/stat recalculation.
                                                hud.AddUpdate(UpdateType.Money, (ulong)user.Money);
                                                hud.AddUpdate(UpdateType.CP, (ulong)user.CP);
                                                hud.AddUpdate(UpdateType.Level, (ulong)user.Level);
                                                hud.AddUpdate(UpdateType.Job, (ulong)user.Profession);
                                                hud.AddUpdate(UpdateType.Strength, (ulong)user.Strength);
                                                hud.AddUpdate(UpdateType.Agility, (ulong)user.Agility);
                                                hud.AddUpdate(UpdateType.Vitality, (ulong)user.Vitality);
                                                hud.AddUpdate(UpdateType.Spirit, (ulong)user.Spirit);
                                                hud.AddUpdate(UpdateType.Stats, (ulong)user.StatPoint);
                                                user.Send(hud);
                                                Player.CleanupStep("daily_roses", () => user.RefreshDailyRoses());
                                                Player.CleanupStep("confiscator_lists", () => Confiscator.Login(user));
                                                Player.CleanupStep("prize_notice", () => { if (Database.NextPrize(user.UID) > 0) user.SendSystemMsg("The PrizeOfficer in jail has a gift for you."); });
                                            }
                                                user.LoadNobility();
                                                user.SendNobilityIconToScreen();
                                            Database.ModifyCharacter(1, "Online", user.UID);
                                            user.DelayedActions.AddAction(DelayedActionType.UpStam, user.UpStam, 600);
                                            user.DelayedActions.AddAction(DelayedActionType.UpXP, user.UpXP, 3000);
                                            user.DelayedActions.AddAction(DelayedActionType.PediodicSave, user.PeriodicSave, 60000);
                                            user.DelayedActions.AddAction(DelayedActionType.LowerPKPt, user.LowerPK, 300000);
                                            user.UpdateBroadcastSet(true);
                                            user.SendSystemMsg("All users gain 3x exp for the next day!");
                                            break;
                                        }

                                    #endregion
                                    #region WeaponSkillSet
                                    case DataAction.GetWeaponSkillSet:
                                        {
                                            user.Send(receive);
                                            break;
                                        }
                                    #endregion
                                    #region MagicSet
                                    case DataAction.GetMagicSet:
                                        {
                                            if (user.UsesNative5987Game && user.FinishedLogin)
                                                System.Threading.Interlocked.CompareExchange(ref nativeCompletionStage, 1, 0);
                                            user.Send(receive);
                                            break;
                                        }
                                    #endregion
                                    #region Friend/Enemy/Guild Set
                                    case DataAction.GetSynAttr:
                                        {
                                            if (user == null) return;

                                            user.GuildAttribute.SendInfoToClient();
                                            var guild = GuildManager.GetGuild(user.GuildId);
                                            if (guild != null)
                                            {
                                                guild = guild.MasterGuild;
                                                guild.SendInfoToClient(user);
                                            }

                                            if (user.UsesNative5987Game) { Clans.Login(user); DemonQuest.Login(user); }

                                            GuildWar.Title(user);
                                            GuildWar.MapChanged(user, 0);
                                            if (Database.CanVote(user))
                                            {
                                                user.LastNPC = 123;
                                                user.Send(NpcReply.Create(1, DialogAction.Popup, "Please vote to support Hellmouth and earn free experience!"));
                                            }

                                            //user.NobilityInformation = NobilityRankingInfo.Initialize(user);
                                            //if (NobilityRankings.NobilityRecords.ContainsKey(user.UID))
                                            //    user.NobilityInformation = NobilityRankings.NobilityRecords[user.UID];
                                            //user.Send(Packet.Nobility.CreateIcon(user));

                                            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " has logged into the game"));
                                            break;
                                        }
                                    #endregion
                                    #region Portal
                                    case DataAction.ChangeMap:// portal; native dispatch/framing remains unchanged
                                        {
                                            if (!user.ContainsFlag1(Effect1.Vortex))
                                                user.AttackPacket = null;
                                            bool accepted = false;
                                            bool nativePortal = user.UsesNative5987Game;
                                            bool unlisted = nativePortal && !knownNativePortal;
                                            // For the native client FindRequested has measured the way to the portal.
                                            if (IsQualifiedPortalRequest(user, nativePortal ? user.X : receive.Data1Low,
                                                nativePortal ? user.Y : receive.Data1High))
                                            {
                                                uint destinationMap;
                                                ushort destinationX, destinationY;
                                                ushort px = receive.Data1Low, py = receive.Data1High;
                                                if (user.MapID == 1616)
                                                    accepted = user.TryLeaveEvent();
                                                else if (!unlisted &&
                                                    Handlers.Portal.FindPortal((uint)user.Map.ID, px, py,
                                                        out destinationMap, out destinationX, out destinationY) &&
                                                    destinationMap > 0 && IsNativeRecoveryTile(destinationMap, destinationX, destinationY))
                                                    accepted = user.ChangeMap(destinationX, destinationY, destinationMap) ||
                                                        nativePortal && user.Jailed && RetreatFromPortal();
                                                else
                                                {
                                                    Console.WriteLine("PORTAL_UNKNOWN map={0} x={1} y={2}", user.MapID, user.X, user.Y);
                                                    accepted = nativePortal && user.Jailed
                                                        ? RetreatFromPortal()
                                                        : user.ChangeMap(400, 400, 1002);
                                                }
                                                if (accepted) portalTrail.Clear();
                                            }
                                            if (!accepted)
                                            {
                                                Console.WriteLine("PORTAL_REQUEST_REJECTED map={0} x={1} y={2}", user.MapID, user.X, user.Y);
                                                if (nativePortal) user.ReloadNativePlace();
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region QueryPlayer
                                    case DataAction.QueryPlayer:
                                        Entity targ = user.Map.Search(receive.Data1) as Entity;
                                        if (targ != null)
                                        {
                                            if (targ is Player)
                                                user.Send(SpawnPlayerPacket.Create(targ as Player));
                                            else if (targ is Monster)
                                                user.Send(SpawnPlayerPacket.Create(targ as Monster));
                                        }
                                        break;
                                    #endregion
                                    #region EnterMap
                                    case DataAction.EnterMap:
                                        {
                                            if (!user.FinishedLogin && !ValidateWorldSpawn(user))
                                            {
                                                Console.WriteLine("WORLD_SPAWN_REJECTED");
                                                user.Client.Close();
                                                return;
                                            }                                            DataPacket mapEnter = new DataPacket(DataAction.EnterMap)
                                            {
                                                Id = user.MapID,
                                                Data1 = user.MapID,
                                                Data3Low = user.X,
                                                Data3High = user.Y
                                            };
                                            if (user.UsesNative5987Game)
                                            {
                                                mapEnter.Id = user.UID;
                                                mapEnter.Data4 = user.MapID;
                                                if (Kernel.CQMAP.ContainsKey(user.MapID))
                                                    mapEnter.Data1 = Kernel.CQMAP[user.MapID].DocID;
                                            }
                                            if (user.UsesNative5987Game)
                                                Console.WriteLine("NATIVE_POSITION_LOAD uid={0} map={1} x={2} y={3}", user.UID, user.MapID, user.X, user.Y);
                                            user.Send(mapEnter);
                                            if (Kernel.CQMAP.ContainsKey(user.MapID))
                                            {
                                                var cqMap = Kernel.CQMAP[user.MapID];
                                                user.Send(Packet.MapInfoPacket.Create(cqMap.MapID, cqMap.DocID, cqMap.Type));
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region DeleteCharacter
                                    case DataAction.DelRole:
                                        if(!Database.CharacterDeletionQualified)
                                        {
                                            user.SendPopupMsg("Character deletion is not currently available.");
                                            break;
                                        }
                                        Database.DeleteCharacter(user);
                                        user.Disconnect(false);
                                        break;
                                    #endregion
                                    #region Jump
                                    case DataAction.Jump:
                                        {
                                            if (user.StatusSet.ContainsKey(StatusType.ReviveProtection))
                                                user.DetachStatus(StatusType.ReviveProtection);
                                            if (user.LastClientJump >= receive.Timestamp)
                                            {
                                                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " has been kicked for speedhacking!"));
                                                Console.WriteLine(user.Name + " speedhacking. Old stamp > new stamp!");
                                                user.Disconnect(true);
                                                return;
                                            }
                                            if (!user.ContainsFlag1(Effect1.Cyclone) && !user.ContainsFlag2(Effect2.Oblivion) && Native.timeGetTime() - user.CycloneEnded  >= 1000)
                                            {
                                                if (receive.Timestamp - user.LastClientJump <= 400)//Client says less than 500 ms
                                                {
                                                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " has been kicked for speedhacking!"));
                                                    Console.WriteLine(user.Name + " speedhacking. CLIENT stamp is wrong "+(receive.Timestamp - user.LastClientJump));
                                                    user.Disconnect(true);
                                                    return;
                                                }/*
                                                else if (Native.timeGetTime() - user.LastServerJump <= 200)//SERVER says less than 300 ms)
                                                {
                                                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, user.Name + " has been kicked for speedhacking!"));
                                                    Console.WriteLine(user.Name + " speedhacking. SERVER stamp is wrong " + (Native.timeGetTime() - user.LastServerJump));
                                                    user.Disconnect(true);
                                                    return;
                                                }*/
                                            }


                                            user.AttackPacket = null;
                                            if (user.ContainsFlag1(Effect1.Riding))
                                            {
                                                ushort take = (ushort)(1.5F * (Calculations.Movement.GetDistance(user.X, user.Y, receive.Data1Low, receive.Data1High) / 2));
                                                if (user.Vigor >= take)
                                                {
                                                    user.Vigor -= take;
                                                    user.Send(Packet.SteedVigor.Create(user.Vigor));
                                                }
                                                else
                                                {
                                                    user.RemoveFlag1(Effect1.Riding);
                                                    return;
                                                }
                                            }
                                            user.Action = ConquerAction.None;
                                            var jumpX = receive.Data1Low;
                                            var jumpY = receive.Data1High;
                                            user.SendToScreen(receive, true);
                                            //TODO Previous X/Y for callback
                                            if (user.Map.ValidTranslation(user.Location, new Core.Space.Point(jumpX, jumpY)))
                                            {
                                                user.LastJump = Native.timeGetTime();
                                                user.LastClientJump = receive.Timestamp;
                                                user.LastServerJump = Native.timeGetTime();
                                                user.SetLocation(jumpX, jumpY);
                                                user.UpdateBroadcastSet();
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region Away from Keyboard
                                    case DataAction.AwayFromKeyboard:
                                        {
                                            if (receive.Id == user.UID) // prevent someone from setting another players away status LOL
                                            {
                                                user.Away = receive.Data1 != 0;
                                                user.SendToScreen(receive, false);
                                            }
                                            break;
                                        }
                                    #endregion
                                    #region [148] QueryFriendInfo

                                    case DataAction.QueryFriendInfo:
                                        {
                                            if (user != null)
                                            {
                                                if (user.GetFriend(receive.Data1) != null)
                                                {
                                                    Player target;
                                                    Kernel.Clients.TryGetValue(receive.Data1, out target);

                                                    if (target != null)
                                                    {
                                                        user.Send(FriendInfoPacket.Create(FriendInfoAction.FriendInfo,
                                                                                          target.UID, target.Mesh,
                                                                                          target.Level, target.Profession,
                                                                                          target.PkPoints, 0, target.Spouse));
                                                    }
                                                }
                                            }
                                            break;
                                        }

                                    #endregion
                                    #region [408] QueryStatInfo
                                    case DataAction.QueryStatInfo:
                                        {
                                            user.Send(StatWindow.Create(user));
                                            break;
                                        }
                                    #endregion
                                    #region Create Booth
                                    case DataAction.CreateBooth:
                                        if (user.Shop == null)
                                            user.Shop = new PlayerShop(user);
                                        if (user.Shop.Vending)
                                        {
                                            Console.WriteLine("Already vending!");
                                            user.Shop.StopVending();
                                        }
                                        if (user.UsesNative5987Game && (!user.Alive || user.Trade != null || !user.Shop.StartVending()))
                                        {
                                            Handler.PlayJournal.Write(user, "booth", "no free flag, asked for " + receive.Data1Low + "," + receive.Data1High);
                                            user.SendSystemMsg("Stand right beside a free flag to open your booth.");
                                            break;
                                        }
                                        if (!user.UsesNative5987Game) user.Shop.StartVending();
                                        else Handler.PlayJournal.Write(user, "booth", "open carpet=" + user.Shop.ShopID);
                                        receive.Data1 = user.Shop.ShopID;
                                        user.Send(receive);
                                        break;
                                    #endregion
                                    default:
                                        Kernel.WriteLine("Error: unhandled general data type: " + receive.Action);
                                        break;
                                }
                                break;
                            }
                        #endregion

                        default:
                            {
                                Kernel.WriteLine("Unhandled packet type[{0}] from player[{1}]", type, user.Name);
                                Handler.PlayJournal.Unknown(user, type, packet);
                                break;
                            }
                    }
                }
            }
            catch (Exception p) { CombatDiagnostic.Fault("RX", p); Kernel.WriteLine(p); }
            finally { CombatDiagnostic.End(combatScope); }
        }

        private void HandleNobility(Nobility2Packet packet)
        {
            switch (packet.Action)
            {
                case NobilityAction.Donate:
                    {
                        var useCP = packet.Unknown16 != 0;
                        if (user.UsesNative5987Game) { NobilityManager.NativeDonate(user, packet.Data1, useCP); break; }
                        NobilityManager.PlayerDonate(user, packet.Data1Low, useCP);
                        break;
                    }
                case NobilityAction.List:
                    {
                        NobilityManager.SendNobilityPage(user, packet.Data1LowLow);
                        break;
                    }
                case NobilityAction.QueryRemainingSilver:
                    {
                        if (user.UsesNative5987Game) { user.Send(Nobility2Packet.NativeRemaining(user.NobilityDonation)); break; }
                        user.Send(Nobility2Packet.CreateRemaining((NobilityType)packet.Data1Low, user));
                        break;
                    }
            }
        }
    }
}
