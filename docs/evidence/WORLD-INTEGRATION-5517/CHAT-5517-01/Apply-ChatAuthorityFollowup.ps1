$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$stage=Join-Path $b 'ChatCompleteServer'
$prior=Join-Path $b 'LoginRecoveryServer'
$ref='D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game'
$utf8=[Text.UTF8Encoding]::new($false)
function Replace-Exact($path,$old,$new){
$t=[IO.File]::ReadAllText($path).Replace("`r`n","`n")
$old=$old.Replace("`r`n","`n");$new=$new.Replace("`r`n","`n")
if(([regex]::Matches($t,[regex]::Escape($old))).Count -ne 1){throw "Anchor mismatch $path"}
[IO.File]::WriteAllText($path,$t.Replace($old,$new),$utf8)
}
$t=Join-Path $stage 'Team.cs'
Replace-Exact $t '        internal static readonly object MembershipGate = new object();' @'
        internal static readonly object MembershipGate = new object();
        private readonly HashSet<Player> pendingInvites = new HashSet<Player>();
        private readonly HashSet<Player> pendingJoins = new HashSet<Player>();

        private static bool Current(Player p)
        {
            Player registered;
            return p != null && p.FinishedLogin && p.CanAcceptSessionInput() &&
                p.Client != null && p.Client.Connected && Kernel.Clients.TryGetValue(p.UID, out registered) &&
                Object.ReferenceEquals(registered, p);
        }

        internal static bool AddPending(HashSet<Player> pending, Player target)
        {
            pending.RemoveWhere(p => !Current(p) || p.Team != null);
            return pending.Count < 64 && pending.Add(target);
        }
'@
Replace-Exact $t '                    Members = new List<Player>();' @'
                    Members = new List<Player>();
                    pendingInvites.Clear();
                    pendingJoins.Clear();
'@
Replace-Exact $t '                            if (packet.Target == Leader.UID)' '                            if (Object.ReferenceEquals(user, Leader) && Object.ReferenceEquals(user.Team, this) && packet.Target == Leader.UID)'
Replace-Exact $t '                            if (target.Team != null && target.Team.Members.Count <5)//target has a team' '                            if (Current(user) && user.Team == null && Current(target) && Object.ReferenceEquals(target.Team, this) && Current(Leader) && Members.Count < 5 && AddPending(pendingJoins, user))'
Replace-Exact $t '                            if (target.Team == null)//not in a team' '                            if (Current(user) && Object.ReferenceEquals(user, Leader) && Object.ReferenceEquals(user.Team, this) && Current(target) && target.Team == null && Members.Count < 5 && AddPending(pendingInvites, target))'
Replace-Exact $t '                            if (target == Leader)' '                            if (Current(user) && Current(target) && target == Leader && Object.ReferenceEquals(target.Team, this) && pendingInvites.Remove(user))'
Replace-Exact $t '                            if (Object.ReferenceEquals(Leader, user) && target.Team == null && Members.Count < 5)//no team' '                            if (Current(user) && Current(target) && Object.ReferenceEquals(Leader, user) && Object.ReferenceEquals(user.Team, this) && target.Team == null && Members.Count < 5 && pendingJoins.Remove(target))'
# The client should not present optimistic acceptance for rejected guild/friend chat.
$p=Join-Path $stage 'PacketHandler.cs'
Replace-Exact $p @'
                                    if (received.Type == ChatType.Guild && GuildManager.GetGuild(user.GuildId) == null)
                                    {
                                        ReplyLegacyChat("You are not in a guild.");
                                        break;
                                    }
'@ @'
                                    if (received.Type == ChatType.Guild)
                                    {
                                        var guild = GuildManager.GetGuild(user.GuildId);
                                        if (guild == null || user.GuildId == 0 || guild.DeleteFlag)
                                            ReplyLegacyChat("You are not in a guild.");
                                        else
                                        {
                                            guild.BroadcastGuildMsg(received, user);
                                            user.TrySendLegacyChat(received);
                                        }
                                        break;
                                    }
                                    if (received.Type == ChatType.Friend)
                                    {
                                        HandleLegacyFriend(received);
                                        break;
                                    }
'@
Replace-Exact $p '                                            user.SendToScreen(received, false);' '                                            user.SendToScreen(received, !user.UsesNative5987Game);'
Replace-Exact $p '                                    user.SendToScreen(received, false);' '                                    user.SendToScreen(received, !user.UsesNative5987Game);'
Replace-Exact $p '        private uint lastNativePing;' @'
        private void HandleLegacyFriend(TalkPacket message)
        {
            uint[] ids = user.SnapshotFriendChatIds();
            int delivered = 0;
            foreach (uint id in ids)
            {
                Player peer;
                if (id == user.UID || !Kernel.Clients.TryGetValue(id, out peer) || peer == null ||
                    !peer.FinishedLogin || !peer.CanAcceptSessionInput()) continue;
                // Native 5987 Friend output is not qualified. Do not send a legacy frame to it.
                if (peer.TrySendLegacyChat(message)) delivered++;
            }
            if (delivered == 0) ReplyLegacyChat("No friends are online for this chat.");
            else user.TrySendLegacyChat(message);
        }

        private uint lastNativePing;
'@
Replace-Exact $p '                if (peer.FinishedLogin && peer.CanAcceptSessionInput())' '                if (!peer.UsesNative5987Game && peer.FinishedLogin && peer.CanAcceptSessionInput())'
Replace-Exact $p '            catch (Exception p) { CombatDiagnostic.Fault("RX", p); Kernel.WriteLine(p); }' @'
            catch (Exception p)
            {
                CombatDiagnostic.Fault("RX", p);
                Console.WriteLine("CCE_PACKET_FAILURE opcode={0} type={1}",
                    packet != null && packet.Length >= 4 ? BitConverter.ToUInt16(packet, 2) : 0,
                    p.GetType().Name);
                Kernel.WriteLine(p);
            }
'@
# Friend membership snapshots use the existing owner and protect reads/writes, never socket sends while locked.
$p=Join-Path $stage 'Player.cs'
Replace-Exact $p '        private readonly IList<Structures.Friend> _friends;' @'
        private readonly IList<Structures.Friend> _friends;
        private readonly object friendMembershipGate = new object();

        internal uint[] SnapshotFriendChatIds()
        {
            lock (friendMembershipGate)
                return _friends.Where(f => f != null).Select(f => f.FriendId).Distinct().Take(50).ToArray();
        }
'@
Replace-Exact $p '                _friends.Add(new Structures.Friend(res));' '                lock (friendMembershipGate) _friends.Add(new Structures.Friend(res));'
Replace-Exact $p @'
            var amount = _friends.Count;
            if (amount > 50) return;

            foreach (var friend in _friends)
'@ @'
            Structures.Friend[] friends;
            lock (friendMembershipGate) friends = _friends.ToArray();
            if (friends.Length > 50) return;

            foreach (var friend in friends)
'@
Replace-Exact $p '            return _friends.Count;' '            lock (friendMembershipGate) return _friends.Count;'
Replace-Exact $p @'
            if (!(index >= 0 && index < _friends.Count)) return null;

            return _friends[index];
'@ @'
            lock (friendMembershipGate)
            {
                if (!(index >= 0 && index < _friends.Count)) return null;
                return _friends[index];
            }
'@
Replace-Exact $p '            return _friends.FirstOrDefault(friend => friend.FriendId == friendId);' '            lock (friendMembershipGate) return _friends.FirstOrDefault(friend => friend.FriendId == friendId);'
Replace-Exact $p '                _friends.Add(new Structures.Friend(data));' '                lock (friendMembershipGate) _friends.Add(new Structures.Friend(data));'
Replace-Exact $p @'
            foreach (var friend in _friends)
            {
                if (friend.FriendId == friendId)
                {
                    friend.Delete();
                    _friends.Remove(friend);
                    return true;
                }
            }

            return false;
'@ @'
            lock (friendMembershipGate)
            {
                var friend = _friends.FirstOrDefault(f => f.FriendId == friendId);
                if (friend == null) return false;
                friend.Delete();
                _friends.Remove(friend);
                return true;
            }
'@
Replace-Exact $p @'
            if (_friends.Count > 50) return;

            foreach (var friend in _friends)
'@ @'
            Structures.Friend[] friends;
            lock (friendMembershipGate) friends = _friends.ToArray();
            if (friends.Length > 50) return;

            foreach (var friend in friends)
'@
Replace-Exact $p '            if (message.Type != ChatType.Whisper && message.Type != ChatType.System) return false;' @'
            if (message.Type != ChatType.Whisper && message.Type != ChatType.System &&
                message.Type != ChatType.Guild && message.Type != ChatType.Friend) return false;
'@
# Existing guild owner omitted excludeSender in one branch; fix exact one call.
$guildSource=Join-Path $ref 'Structures\Guild.cs'
$guild=Join-Path $stage 'Guild.cs'
Copy-Item $guildSource $guild
Replace-Exact $guild '                    guild.BroadcastLocalGuildMsg(buffer);' '                    guild.BroadcastLocalGuildMsg(buffer, excludeSender);'
$rsp=Join-Path $stage 'Game.rsp'
Replace-Exact $rsp ('"'+$guildSource+'"') ('"'+$guild+'"')
$client=Join-Path $b 'Source\src\OpenConquer.Client\World\WorldServicesView.cs'
# All client messages now require server output; no optimistic local echo.
$t=[IO.File]::ReadAllText($client)
$re='(?s)            if \(channel != GameWorldServicesPackets\.Whisper && channel != GameWorldServicesPackets\.World && channel != GameWorldServicesPackets\.Team && channel != 2014\)\s*\{\s*state\.AddChat\(new GameWorldChat\(channel, state\.HeroName, recipient, words\)\);\s*\}\r?\n'
if(([regex]::Matches($t,$re)).Count -ne 1){throw 'Client echo anchor'}
[IO.File]::WriteAllText($client,[regex]::Replace($t,$re,''),$utf8)
'CHAT_AUTHORITY_FOLLOWUP_APPLIED'
