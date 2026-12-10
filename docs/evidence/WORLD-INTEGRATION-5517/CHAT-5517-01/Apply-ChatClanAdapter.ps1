$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$stage=Join-Path $b 'ChatCompleteServer'
$utf8=[Text.UTF8Encoding]::new($false)
function Edit($p,$old,$new){
$t=[IO.File]::ReadAllText($p).Replace("`r`n","`n")
if(([regex]::Matches($t,[regex]::Escape($old))).Count -ne 1){throw "Anchor mismatch $p"}
[IO.File]::WriteAllText($p,$t.Replace($old,$new),$utf8)
}
$p=Join-Path $stage 'PacketHandler.cs'
Edit $p @'
                                    if (received.Type == ChatType.Clan)
                                    {
                                        ReplyLegacyChat("Clan chat is not available yet.");
                                        break;
                                    }
'@ @'
                                    if (received.Type == ChatType.Clan) { HandleLegacyClan(received); break; }
'@
Edit $p '        private uint lastNativePing;' @'
        private bool legacyClanSeen;
        private uint lastLegacyClan;
        private void HandleLegacyClan(TalkPacket message)
        {
            uint now = Native.timeGetTime();
            if (!NativeWhisperIntervalAllowed(legacyClanSeen, now, lastLegacyClan))
            { ReplyLegacyChat("Please wait before sending another clan message."); return; }
            legacyClanSeen = true;
            lastLegacyClan = now;
            uint[] members = LegacyClanChat.Lookup(MySqlHandler.Connections.ConnectionString, user.UID);
            if (members == null) { ReplyLegacyChat("Clan membership is temporarily unavailable."); return; }
            if (members.Length == 0) { ReplyLegacyChat("You are not in a clan."); return; }
            if (!user.CanAcceptSessionInput()) return;
            foreach (uint id in members)
            {
                Player peer;
                if (Kernel.Clients.TryGetValue(id, out peer) && peer != null)
                    peer.TrySendLegacyChat(message);
            }
        }

        private uint lastNativePing;
'@
$p=Join-Path $stage 'Player.cs'
Edit $p '                message.Type != ChatType.Guild && message.Type != ChatType.Friend) return false;' '                message.Type != ChatType.Guild && message.Type != ChatType.Friend && message.Type != ChatType.Clan) return false;'
$p=Join-Path $stage 'Game.rsp'
[IO.File]::AppendAllText($p,"`r`n"+'"'+(Join-Path $stage 'LegacyClanChat.cs')+'"'+"`r`n",$utf8)
$p=Join-Path $b 'Source\src\OpenConquer.Client\World\WorldServicesView.cs'
Edit $p '(2004, "Guild", true), (2006, "Clan", false), (2009, "Friend", true),' '(2004, "Guild", true), (2006, "Clan", true), (2009, "Friend", true),'
Edit $p 'hud.DrawChatText(renderer, "World", x + mode.X + 3, originY + mode.Y + 2, mode.Width - 6);' 'hud.DrawChatText(renderer, _channel == 2006 ? "Clan" : "World", x + mode.X + 3, originY + mode.Y + 2, mode.Width - 6);'
'CLAN_ADAPTER_SOURCE_APPLIED'
