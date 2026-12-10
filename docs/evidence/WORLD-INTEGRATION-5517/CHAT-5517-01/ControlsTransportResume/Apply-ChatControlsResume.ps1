$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$root=Join-Path $b 'Source\src\OpenConquer.Client'
$backup=Join-Path $b 'ChatControlsResumeBackup'
if(Test-Path $backup){throw 'backup exists; inspect before repeat'}
New-Item -ItemType Directory $backup | Out-Null
$utf8=[Text.UTF8Encoding]::new($false)
$changes=@{}
function Edit($rel,$old,$new){
$p=Join-Path $root $rel
if(!$changes.ContainsKey($p)){
Copy-Item -LiteralPath $p -Destination (Join-Path $backup (Split-Path $p -Leaf))
$changes[$p]=[IO.File]::ReadAllText($p).Replace([string][char]13,'')
}
$t=$changes[$p]
$old=$old.Replace([string][char]13,'');$new=$new.Replace([string][char]13,'')
if(([regex]::Matches($t,[regex]::Escape($old))).Count -ne 1){throw "Anchor mismatch $rel $old"}
$changes[$p]=$t.Replace($old,$new)
}
Edit 'UI\Hud\Rendering\ChatHudLayout.cs' '    internal static ChatHudRect Recipient => new(41, 3, 93, 21);' @'
    internal static ChatHudRect Recipient => new(41, 3, 93, 21);
    internal static ChatHudRect AddRecipient => new(148, 5, 19, 15);
'@
Edit 'UI\Hud\Rendering\MainHudChatArtwork.cs' '"TalkBtnLog", "TalkBtnAct"];' '"TalkBtnLog", "TalkBtnAct", "TalkBtnAdd1"];'
Edit 'UI\Hud\Rendering\MainHudChatArtwork.cs' 'or "TalkBtnAct" ? 32 : 64;' 'or "TalkBtnAct" or "TalkBtnAdd1" ? 32 : 64;'
Edit 'UI\Hud\Rendering\MainHudChatArtwork.cs' '        DrawButton(renderer, "TalkBtnAct", action.X, action.Y, action.Width, action.Height, y);' @'
        DrawButton(renderer, "TalkBtnAct", action.X, action.Y, action.Width, action.Height, y);
        ChatHudRect add = ChatHudLayout.AddRecipient;
        DrawButton(renderer, "TalkBtnAdd1", add.X, add.Y, add.Width, add.Height, y);
'@
Edit 'World\WorldServicesView.cs' '    private string[] _recent = [];' @'
    private string[] _recent = [];
    private readonly List<string> _savedRecipients = [];
    internal bool ChatPopupOpen => _recentOpen || _channelMenuOpen || _logOpen;

    // Local session address list only. No friend request or server membership mutation.
    internal bool SaveRecipient(string ownName)
    {
        if (_channel != GameWorldServicesPackets.Whisper ||
            _recipient.Length is < 1 or > 15 ||
            _recipient.Any(c => c is <= ' ' or > '~') ||
            string.Equals(_recipient, ownName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(_recipient, "ALLUSERS", StringComparison.OrdinalIgnoreCase))
        {
            _chatNotice = "Enter a valid Whisper recipient first.";
            return false;
        }
        _savedRecipients.RemoveAll(name => string.Equals(name, _recipient, StringComparison.OrdinalIgnoreCase));
        _savedRecipients.Insert(0, _recipient);
        if (_savedRecipients.Count > 8)
        {
            _savedRecipients.RemoveAt(8);
        }
        _chatNotice = "Recipient saved for this session.";
        return true;
    }

    internal string[] RecipientChoices(IEnumerable<string> recent) =>
        _savedRecipients.Concat(recent).Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray();
'@
Edit 'World\WorldServicesView.cs' '    internal bool IsOpen => _panel != Panel.None || _typing;' '    internal bool IsOpen => _panel != Panel.None || _typing || ChatPopupOpen;'
Edit 'World\WorldServicesView.cs' '        if (_typing)' @'
        // Menus consume all key presses until explicitly dismissed.
        if (ChatPopupOpen)
        {
            return true;
        }
        if (_typing)
'@
Edit 'World\WorldServicesView.cs' "        if (!_typing || c is < ' ' or > '~')" "        if (ChatPopupOpen || !_typing || c is < ' ' or > '~')"
Edit 'World\WorldServicesView.cs' '            () => SendChat(state, egress), () => state.ChatHistory.Clear(), RecentWhispers(state.ChatHistory, state.HeroName));' '            () => SendChat(state, egress), () => state.ChatHistory.Clear(), RecentWhispers(state.ChatHistory, state.HeroName), state.HeroName);'
Edit 'World\WorldServicesView.cs' 'Action clear, string[]? recent = null)' 'Action clear, string[]? recent = null, string ownName = "")'
Edit 'World\WorldServicesView.cs' '            _recent = recent ?? [];' '            _recent = RecipientChoices(recent ?? []);'
Edit 'World\WorldServicesView.cs' '        else if (ChatHudLayout.Log.Contains(x, y))' @'
        else if (ChatHudLayout.AddRecipient.Contains(x, y))
        {
            SaveRecipient(ownName);
        }
        else if (ChatHudLayout.Log.Contains(x, y))
'@
Edit 'World\WorldServicesView.cs' '                    hud.DrawChatText(renderer, "No recent whispers", rx + 5, ry + 3, recentMenu.Width - 10);' '                    hud.DrawChatText(renderer, "No saved or recent recipients", rx + 5, ry + 3, recentMenu.Width - 10);'
Edit 'World\ClientWorld.cs' '|| state.NpcDialogRequested || _services.IsModalPanelOpen)' '|| state.NpcDialogRequested || _services.IsModalPanelOpen || _services.ChatPopupOpen)'
foreach($p in $changes.Keys){[IO.File]::WriteAllText($p,$changes[$p],$utf8)}
'CHAT_CONTROLS_SOURCE_APPLIED'
