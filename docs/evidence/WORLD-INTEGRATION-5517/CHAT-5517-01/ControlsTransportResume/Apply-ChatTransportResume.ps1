$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$prior=Join-Path $b 'ChatCompleteServer'
$stage=Join-Path $b 'ChatControlsResumeServer'
if(Test-Path $stage){throw 'stage already exists'}
New-Item -ItemType Directory $stage,(Join-Path $stage 'Build') | Out-Null
foreach($name in @('Player.cs','PacketHandler.cs','Team.cs','Guild.cs','Companion.cs','ArenaQualifier.cs','LegacyClanChat.cs','ClanMembership.review.sql','Game.rsp')){
Copy-Item -LiteralPath (Join-Path $prior $name) -Destination (Join-Path $stage $name)
}
$utf8=[Text.UTF8Encoding]::new($false)
function Edit($file,$old,$new){
$p=Join-Path $stage $file
$t=[IO.File]::ReadAllText($p).Replace([string][char]13,'')
$old=$old.Replace([string][char]13,'');$new=$new.Replace([string][char]13,'')
if(([regex]::Matches($t,[regex]::Escape($old))).Count -ne 1){throw "Anchor mismatch $file $old"}
[IO.File]::WriteAllText($p,$t.Replace($old,$new),$utf8)
}
Edit 'Player.cs' 'private int SendNativeWireOrdered(byte[] data)' 'private int SendNativeWireOrdered(byte[] data, bool requireOwnedChatSession = false)'
Edit 'Player.cs' 'if (nativeSendFailed || !Client.Connected) return 0;' 'if (nativeSendFailed || Client == null || !Client.Connected || (requireOwnedChatSession && !OwnedChatSendReady())) return 0;'
Edit 'Player.cs' '        internal bool TrySendLegacyChat(TalkPacket message)' @'
        private bool OwnedChatSendReady()
        {
            var client = Client;
            return !Exchanging && FinishedLogin && client != null && client.Connected &&
                OwnsSession() && CanAcceptSessionInput();
        }

        internal bool TrySendLegacyChat(TalkPacket message)
'@
Edit 'Player.cs' @'
            var client = Client;
            if (UsesNative5987Game || Exchanging || !FinishedLogin || client == null || !client.Connected ||
                !OwnsSession() || !CanAcceptSessionInput()) return false;
            if (message.Type != ChatType.Whisper && message.Type != ChatType.System &&
                message.Type != ChatType.Guild && message.Type != ChatType.Friend && message.Type != ChatType.Clan) return false;
            return SendWire(message);
'@ @'
            if (UsesNative5987Game || !OwnedChatSendReady()) return false;
            if (message.Type != ChatType.Whisper && message.Type != ChatType.System &&
                message.Type != ChatType.Guild && message.Type != ChatType.Friend &&
                message.Type != ChatType.Clan && message.Type != ChatType.Team &&
                message.Type != ChatType.World) return false;
            // Recheck ownership inside the ordered cipher/socket gate, before any encryption.
            return SendWire(message, true);
'@
Edit 'Player.cs' '            return SendWire(frame);' '            return SendWire(frame, requireActiveSession);'
Edit 'Player.cs' 'private bool SendWire(byte[] packet)' 'private bool SendWire(byte[] packet, bool requireOwnedChatSession = false)'
Edit 'Player.cs' 'sentBytes = SendNativeWireOrdered(toSend);' 'sentBytes = SendNativeWireOrdered(toSend, requireOwnedChatSession);'
Edit 'PacketHandler.cs' @'
            foreach (Player peer in peers)
                if (!peer.UsesNative5987Game && peer.FinishedLogin && peer.CanAcceptSessionInput())
                    peer.Send(message);
'@ @'
            foreach (Player peer in peers)
                if (user.CanAcceptSessionInput() && Object.ReferenceEquals(peer.Team, team))
                    peer.TrySendLegacyChat(message);
'@
Edit 'PacketHandler.cs' '        private void HandleLegacyFriend(TalkPacket message)' @'
        private void HandleLegacyWorld(TalkPacket message)
        {
            if (!user.Alive) { ReplyLegacyChat("World chat is unavailable while dead."); return; }
            uint now = Native.timeGetTime();
            if (legacyWorldSeen && unchecked(now - lastLegacyWorld) < 15000)
            { ReplyLegacyChat("Please wait before sending another world message."); return; }
            legacyWorldSeen = true;
            lastLegacyWorld = now;
            foreach (Player peer in Kernel.Clients.Values)
                if (peer != null && user.CanAcceptSessionInput())
                    peer.TrySendLegacyChat(message);
            user.NextWorldMsg = Native.timeGetTime().AddSeconds(15);
            try { Database.LogChat(message); }
            catch (Exception ex) { Kernel.WriteLine("World chat log failure: {0}", ex.GetType().Name); }
        }

        private void HandleLegacyFriend(TalkPacket message)
'@
Edit 'PacketHandler.cs' '                                    if (received.Type == ChatType.Service) { HandleLegacyService(received); break; }' @'
                                    if (received.Type == ChatType.Service) { HandleLegacyService(received); break; }
                                    if (received.Type == ChatType.World) { HandleLegacyWorld(received); break; }
'@
Edit 'PacketHandler.cs' @'
                                            if (!user.UsesNative5987Game)
                                            {
                                                if (!user.FinishedLogin || !user.CanAcceptSessionInput()) break;
                                                uint worldNow = Native.timeGetTime();
                                                if (legacyWorldSeen && unchecked(worldNow - lastLegacyWorld) < 15000) break;
                                                legacyWorldSeen = true;
                                                lastLegacyWorld = worldNow;
                                                received.Speaker = user.Name;
                                                Kernel.SendToServer(received);
                                            }
                                            else
                                            {
                                                Kernel.SendToServer(received, user);
                                                Kernel.SendIrcMessage("#HellmouthRevival", "{0}: {1}", received.Speaker, received.Words);
                                            }
'@ @'
                                            // Legacy World is handled above with the qualified per-session route.
                                            if (!user.UsesNative5987Game) break;
                                            Kernel.SendToServer(received, user);
                                            Kernel.SendIrcMessage("#HellmouthRevival", "{0}: {1}", received.Speaker, received.Words);
'@
Edit 'PacketHandler.cs' '            if (!NativeWhisperIntervalAllowed(legacyWhisperSeen, now, lastLegacyWhisper)) return;' @'
            if (!NativeWhisperIntervalAllowed(legacyWhisperSeen, now, lastLegacyWhisper))
            { ReplyLegacyChat("Please wait before sending another whisper."); return; }
'@
$rsp=Join-Path $stage 'Game.rsp'
[IO.File]::WriteAllText($rsp,[IO.File]::ReadAllText($rsp).Replace($prior,$stage),$utf8)
$d='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\dotnet.exe'
$csc='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\dotnet\sdk\10.0.403\Roslyn\bincore\csc.dll'
& $d $csc "@$rsp" 2>&1 | Tee-Object "$stage\Build.log"
if($LASTEXITCODE -ne 0){throw 'compile failure'}
'CHAT_RESUME_SERVER_BUILD PASS'
