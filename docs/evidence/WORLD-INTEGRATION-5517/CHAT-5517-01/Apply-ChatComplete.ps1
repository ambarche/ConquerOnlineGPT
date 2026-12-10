$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$prior=Join-Path $b 'LoginRecoveryServer'
$ref='D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game'
$stage=Join-Path $b 'ChatCompleteServer'
$client=Join-Path $b 'Source\src\OpenConquer.Client\World\WorldServicesView.cs'
$backup=Join-Path $b 'ChatCompleteBackup'
if(Test-Path $stage){throw 'Stage already exists'}
$files=@{}
function Edit([string]$path,[string]$old,[string]$new){
if(!$files.ContainsKey($path)){$files[$path]=[IO.File]::ReadAllText($path).Replace("`r`n","`n")}
$t=$files[$path]
if(([regex]::Matches($t,[regex]::Escape($old))).Count -ne 1){throw "Unexpected anchor $path : $old"}
$files[$path]=$t.Replace($old,$new)
}
Edit (Join-Path $ref 'Objects\Companion.cs') @'
        /// <summary>
        /// Entity that this object is a companion for... This would let us give guards companions!
        /// </summary>
        Entity Owner;
        /// <summary>
        /// The entity that we are operating on. Can be a monster or bot depending on uses we want this system to cover.
        /// </summary>
        Entity Type;
'@ @'
        // Reserved legacy type. No companion behavior or state is currently implemented.
'@
Edit (Join-Path $ref 'Handlers\Events\ArenaQualifier.cs') '        private List<Player> Watchers;' ''
Edit (Join-Path $ref 'Handlers\Events\ArenaQualifier.cs') '                Watchers = null;' ''
Edit (Join-Path $prior 'Player.cs') '                #warning HANDLE TEAM EXIT/DISMISS ON LOGOUT!' @'
                complete &= TryCleanupStep("team", () => {
                    TeamClass team = Team;
                    if (team != null) team.Detach(this);
                    if (Team != null) throw new InvalidOperationException("Session still belongs to a team");
                });
'@
Edit (Join-Path $prior 'Player.cs') @'
                if (Team != null)
                    if (Team.Members.Contains(this))
                        Team.Members.Remove(this);
'@ ''
Edit (Join-Path $ref 'Handlers\Team.cs') @'
        public void ProcessTeamPacket(Player user,TeamAction packet)
'@ @'
        internal static readonly object MembershipGate = new object();

        internal Player[] Snapshot(Player user)
        {
            lock (MembershipGate)
            {
                if (!Object.ReferenceEquals(user.Team, this) ||
                    (!Object.ReferenceEquals(Leader, user) && !Members.Contains(user)))
                    return new Player[0];
                return Members.Concat(new[] { Leader }).Where(p => p != null &&
                    Object.ReferenceEquals(p.Team, this)).Distinct().ToArray();
            }
        }

        // The existing TeamAction contract defines leader dismissal and member leave.
        // Publish detached membership before notifying remaining sessions.
        internal void Detach(Player user)
        {
            Player[] notify;
            TeamAction packet;
            bool leader;
            lock (MembershipGate)
            {
                if (!Object.ReferenceEquals(user.Team, this)) return;
                leader = Object.ReferenceEquals(Leader, user);
                notify = Snapshot(user).Where(p => !Object.ReferenceEquals(p, user)).ToArray();
                if (leader)
                {
                    foreach (Player member in notify) member.Team = null;
                    Members = new List<Player>();
                }
                else
                {
                    Members = Members.Where(p => !Object.ReferenceEquals(p, user)).ToList();
                }
                user.Team = null;
                packet = new TeamAction { Target = user.UID,
                    Subtype = leader ? TeamActionID.Dismiss : TeamActionID.LeaveTeam };
            }
            if (leader) user.RemoveFlag1(Effect1.TeamLeader);
            foreach (Player peer in notify)
                if (peer.Client != null && peer.Client.Connected && peer.FinishedLogin && peer.CanAcceptSessionInput())
                    peer.Send(packet);
            if (user.Client != null && user.Client.Connected && user.FinishedLogin && user.CanAcceptSessionInput())
                user.Send(packet);
        }

        public void ProcessTeamPacket(Player user,TeamAction packet)
        {
            if (packet.Subtype == TeamActionID.LeaveTeam || packet.Subtype == TeamActionID.Dismiss)
            {
                if (packet.Subtype == TeamActionID.Dismiss && !Object.ReferenceEquals(Leader, user)) return;
                Detach(user);
                return;
            }
            lock (MembershipGate) ProcessTeamPacketCore(user, packet);
        }

        private void ProcessTeamPacketCore(Player user,TeamAction packet)
'@
# Remove now-unreachable old dismissal/leave cases, not just their warning.
Edit (Join-Path $ref 'Handlers\Team.cs') @'
                    case TeamActionID.Dismiss:
                        {
                            foreach (Player member in Members)
                            {
                                member.Send(packet);
                                member.Team = null;
                            }
                            Leader.RemoveFlag1(Effect1.TeamLeader);
                            Leader.Send(packet);
                            Leader.Team = null;
                            Leader = null;
                            Members = null;
                        }
                        break;
                    case TeamActionID.LeaveTeam:
                        {
                            packet.Target = user.UID;
                            foreach (Player member in Members)
                                member.Send(packet);
                            Leader.Send(packet);
                            Members.Remove(user);
                            user.Team = null;
                            break;
                        }
'@ ''
Edit (Join-Path $ref 'Handlers\Team.cs') 'if (z.UID == packet.Target)' 'if (z.UID == packet.Target && Object.ReferenceEquals(Leader, user))'
Edit (Join-Path $ref 'Handlers\Team.cs') '{ tokick = user; break; }' '{ tokick = z; break; }'
Edit (Join-Path $ref 'Handlers\Team.cs') '                            Members.Remove(tokick);' '                            Members = Members.Where(p => !Object.ReferenceEquals(p, tokick)).ToList();'
Edit (Join-Path $ref 'Handlers\Team.cs') '                                    Members.Add(user);' @'
                                    if (user.Team != null || Members.Contains(user)) return;
                                    user.Team = this;
                                    Members = Members.Concat(new[] { user }).ToList();
'@
Edit (Join-Path $ref 'Handlers\Team.cs') '                                Members.Add(target);' '                                Members = Members.Concat(new[] { target }).ToList();'
Edit (Join-Path $ref 'Handlers\Team.cs') 'if (target.Team == null && Members.Count < 5)//no team' 'if (Object.ReferenceEquals(Leader, user) && target.Team == null && Members.Count < 5)//no team'
Edit (Join-Path $prior 'PacketHandler.cs') @'
                                TeamAction receive = ptr;
                                Player target = Kernel.Clients[receive.Target];
                                if (target == null)
                                    return;
                                if (target == user && user.Team == null)//if I'm the sender and I have no team... make me a team.
                                {
                                    user.Team = new TeamClass();
                                    user.Team.Leader = user;
                                }
                                if (target == user || target.Team == null)
                                    user.Team.ProcessTeamPacket(user, receive);
                                else if (target.Team != null)
                                    target.Team.ProcessTeamPacket(user, receive);
'@ @'
                                if (!user.FinishedLogin || packet.Length != 20) break;
                                TeamAction receive = ptr;
                                if (receive.Subtype == TeamActionID.LeaveTeam || receive.Subtype == TeamActionID.Dismiss)
                                {
                                    TeamClass team = user.Team;
                                    if (team != null) team.ProcessTeamPacket(user, receive);
                                    break;
                                }
                                lock (TeamClass.MembershipGate)
                                {
                                    Player target;
                                    if (!Kernel.Clients.TryGetValue(receive.Target, out target) || target == null) break;
                                    if (receive.Subtype == TeamActionID.Create && target == user && user.Team == null)
                                        user.Team = new TeamClass { Leader = user };
                                    TeamClass owner = (target == user || target.Team == null) ? user.Team : target.Team;
                                    if (owner != null) owner.ProcessTeamPacket(user, receive);
                                }
'@
Edit (Join-Path $prior 'PacketHandler.cs') @'
                                else
                                {
                                    received = ptr;
                                    if (received.Words.StartsWith("/"))
                                    {
                                        Handler.HandleCommand(user, received.Words.Split(' '));
                                        break;
                                    }
                                }

                                if (!user.UsesNative5987Game && received.Type == ChatType.Whisper)
                                {
                                    HandleLegacyWhisper(received);
                                    break;
                                }
'@ @'
                                else
                                {
                                    if (!user.FinishedLogin || !TryDecodeLegacyChat(packet, user.Name, out received)) break;
                                    if (received.Words.StartsWith("/"))
                                    {
                                        ReplyLegacyChat("GM commands are not enabled yet.");
                                        break;
                                    }
                                    if (received.Type == ChatType.Whisper) { HandleLegacyWhisper(received); break; }
                                    if (received.Type == ChatType.Service) { HandleLegacyService(received); break; }
                                    if (received.Type == ChatType.Clan)
                                    {
                                        ReplyLegacyChat("Clan chat is not available yet.");
                                        break;
                                    }
                                    if (received.Type == ChatType.Team)
                                    {
                                        HandleLegacyTeam(received);
                                        break;
                                    }
                                    if (received.Type == ChatType.Guild && GuildManager.GetGuild(user.GuildId) == null)
                                    {
                                        ReplyLegacyChat("You are not in a guild.");
                                        break;
                                    }
                                }
'@
Edit (Join-Path $prior 'PacketHandler.cs') '        private uint lastNativePing;' @'
        // Existing 5517 client codec: body 24-byte fixed header, four strings,
        // three padding bytes; secured footer already verified by frame owner.
        internal static bool TryDecodeLegacyChat(byte[] frame, string sender, out TalkPacket result)
        {
            result = new TalkPacket();
            if (frame == null || frame.Length < 40 || frame.Length > 1032 ||
                BitConverter.ToUInt16(frame, 0) != frame.Length - 8 ||
                BitConverter.ToUInt16(frame, 2) != 1004 || frame[24] != 4 ||
                String.IsNullOrEmpty(sender) || sender.Length > 15) return false;
            int end = frame.Length - 8, pos = 25;
            string[] values = new string[4];
            for (int i = 0; i < 4; i++)
            {
                if (pos >= end) return false;
                int len = frame[pos++];
                if (len > end - pos || (i < 3 && len > 15) ||
                    (i == 3 && (len == 0 || len > 180))) return false;
                for (int j = 0; j < len; j++)
                    if (frame[pos + j] < 32 || frame[pos + j] > 126) return false;
                values[i] = Encoding.ASCII.GetString(frame, pos, len);
                pos += len;
            }
            if (end - pos != 3 || frame[pos] != 0 || frame[pos+1] != 0 || frame[pos+2] != 0 ||
                String.IsNullOrWhiteSpace(values[3])) return false;
            ChatType type = (ChatType)BitConverter.ToUInt32(frame, 8);
            switch (type)
            {
                case ChatType.Talk: case ChatType.Whisper: case ChatType.Team:
                case ChatType.Guild: case ChatType.Clan: case ChatType.Friend:
                case ChatType.World: case ChatType.Service: break;
                default: return false;
            }
            result = new TalkPacket(sender, type == ChatType.Whisper ? values[1] : "ALLUSERS",
                values[3], String.Empty, 0x00ffffffu, type);
            return true;
        }

        internal static bool IsLegacyServiceRecipient(PlayerPermission permission)
        {
            // Exact GM permission; Banned has a higher numeric value and must not match.
            return permission == PlayerPermission.GM;
        }

        private bool legacyServiceSeen;
        private uint lastLegacyService;
        private void HandleLegacyService(TalkPacket message)
        {
            uint now = Native.timeGetTime();
            if (!NativeWhisperIntervalAllowed(legacyServiceSeen, now, lastLegacyService))
            { ReplyLegacyChat("Please wait before sending another service message."); return; }
            legacyServiceSeen = true;
            lastLegacyService = now;
            int delivered = 0;
            foreach (Player role in Kernel.Clients.Values)
            {
                if (role == null || role.UID == user.UID || !IsLegacyServiceRecipient(role.Permission) ||
                    !role.FinishedLogin || !role.CanAcceptSessionInput()) continue;
                TalkPacket request = new TalkPacket(user.Name, role.Name, message.Words,
                    String.Empty, 0x00ffffffu, ChatType.Whisper);
                if (role.UsesNative5987Game ? role.TrySendNativeWhisperDelivery(request) : role.TrySendLegacyChat(request))
                    delivered++;
            }
            // Reference service contacts online GM; no public broadcast or privilege escalation.
            ReplyLegacyChat(delivered == 0 ? "No GM is online." : "Your message was sent to an online GM.");
            Console.WriteLine("CCE_SERVICE delivered={0}", delivered);
        }

        private void HandleLegacyTeam(TalkPacket message)
        {
            TeamClass team = user.Team;
            Player[] peers = team == null ? new Player[0] : team.Snapshot(user);
            if (peers.Length == 0)
            {
                ReplyLegacyChat("You are not in a team.");
                return;
            }
            foreach (Player peer in peers)
                if (peer.FinishedLogin && peer.CanAcceptSessionInput())
                    peer.Send(message);
        }

        private uint lastNativePing;
'@
# Avoid optimistic Team/Guild/Service display; Guild currently excludes sender, so keep its existing echo until authoritative guild result is integrated.
Edit $client '(2021, "World", true), (2014, "Service", false)];' '(2021, "World", true), (2014, "Service", true)];'
Edit $client 'if (channel != GameWorldServicesPackets.Whisper && channel != GameWorldServicesPackets.World)' 'if (channel != GameWorldServicesPackets.Whisper && channel != GameWorldServicesPackets.World && channel != GameWorldServicesPackets.Team && channel != 2014)'
New-Item -ItemType Directory -Path $stage,$backup,(Join-Path $stage 'Build') -Force | Out-Null
$utf8=[Text.UTF8Encoding]::new($false)
$rsp=[IO.File]::ReadAllText((Join-Path $prior 'Game.rsp')).Replace($prior,$stage)
foreach($p in $files.Keys){
 if($p -eq $client){Copy-Item $p (Join-Path $backup 'WorldServicesView.cs');$dest=$p}
 else{
 $dest=Join-Path $stage (Split-Path $p -Leaf)
 if($p.StartsWith($ref)){$rsp=$rsp.Replace($p,$dest)}
 }
 [IO.File]::WriteAllText($dest,$files[$p],$utf8)
}
[IO.File]::WriteAllText((Join-Path $stage 'Game.rsp'),$rsp,$utf8)
'CHAT_COMPLETE_SOURCE_APPLIED'
