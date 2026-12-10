$ErrorActionPreference='Stop'
$b=$PSScriptRoot
$root=Join-Path $b 'Source\src\OpenConquer.Client'
$backup=Join-Path $b 'ChatCompleteBackup'
$utf8=[Text.UTF8Encoding]::new($false)
function Edit($rel,$old,$new){
$p=Join-Path $root $rel
$save=Join-Path $backup (Split-Path $rel -Leaf)
if(!(Test-Path $save)){Copy-Item $p $save}
$t=[IO.File]::ReadAllText($p).Replace("`r`n","`n")
if(([regex]::Matches($t,[regex]::Escape($old))).Count -ne 1){throw "Anchor mismatch $rel"}
[IO.File]::WriteAllText($p,$t.Replace($old,$new),$utf8)
}
Edit 'UI\Hud\Rendering\ChatHudLayout.cs' '    internal static ChatHudRect Recipient => new(41, 3, 93, 21);' @'
    internal static ChatHudRect RecipientList => new(17, 6, 13, 14);
    internal static ChatHudRect Recipient => new(41, 3, 93, 21);
    internal static ChatHudRect Log => new(670, 4, 43, 18);
    internal static ChatHudRect Action => new(573, 5, 19, 15);
    internal static ChatHudRect RecentMenu(int count) => new(RecipientList.X, -Math.Max(1, count) * MenuRowHeight, 150, Math.Max(1, count) * MenuRowHeight);
    internal static ChatHudRect LogPanel => new(20, -280, 620, 274);
'@
Edit 'UI\Hud\Rendering\MainHudChatArtwork.cs' '"TalkBtnSend", "TalkBtnClear"];' '"TalkBtnSend", "TalkBtnClear", "TalkBtnList", "TalkBtnLog", "TalkBtnAct"];'
Edit 'UI\Hud\Rendering\MainHudChatArtwork.cs' 'name == "TalkBtnSend" ? 32 : 64;' 'name is "TalkBtnSend" or "TalkBtnList" or "TalkBtnAct" ? 32 : 64;'
Edit 'UI\Hud\Rendering\MainHudChatArtwork.cs' '        DrawButton(renderer, "TalkBtnClear", clear.X, clear.Y, clear.Width, clear.Height, y);' @'
        DrawButton(renderer, "TalkBtnClear", clear.X, clear.Y, clear.Width, clear.Height, y);
        ChatHudRect list = ChatHudLayout.RecipientList;
        DrawButton(renderer, "TalkBtnList", list.X, list.Y, list.Width, list.Height, y);
        ChatHudRect log = ChatHudLayout.Log;
        DrawButton(renderer, "TalkBtnLog", log.X, log.Y, log.Width, log.Height, y);
        ChatHudRect action = ChatHudLayout.Action;
        DrawButton(renderer, "TalkBtnAct", action.X, action.Y, action.Width, action.Height, y);
'@
Edit 'World\WorldServicesView.cs' '    private bool _channelMenuOpen;' @'
    private bool _channelMenuOpen;
    private bool _recentOpen;
    private bool _logOpen;
    private string[] _recent = [];
    private int _logPage;
    internal bool RecentOpen => _recentOpen;
    internal bool LogOpen => _logOpen;
    internal string Recipient => _recipient;
    internal static string[] RecentWhispers(IEnumerable<GameWorldChat> history, string ownName) =>
        history.Reverse().Where(chat => chat.Channel == GameWorldServicesPackets.Whisper)
            .Select(chat => string.Equals(chat.Sender, ownName, StringComparison.OrdinalIgnoreCase) ? chat.Recipient : chat.Sender)
            .Where(name => name.Length is >= 1 and <= 15 && !string.Equals(name, ownName, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(8).ToArray();
'@
Edit 'World\WorldServicesView.cs' @'
        _channelMenuOpen = false;
        _chatNotice = "";
'@ @'
        _channelMenuOpen = false;
        _recentOpen = false;
        _logOpen = false;
        _logPage = 0;
        _recent = [];
        _chatNotice = "";
'@
Edit 'World\WorldServicesView.cs' '        if (_channelMenuOpen && key.Key == DesktopKey.Escape)' @'
        if (_recentOpen && key.Key == DesktopKey.Escape)
        {
            _recentOpen = false;
            return true;
        }
        if (_logOpen && key.Key == DesktopKey.Escape)
        {
            _logOpen = false;
            return true;
        }
        if (_logOpen && key.Key is DesktopKey.PageUp or DesktopKey.PageDown)
        {
            int maxPage = Math.Max(0, (state.ChatHistory.Count - 1) / 12);
            _logPage = Math.Clamp(_logPage + (key.Key == DesktopKey.PageUp ? 1 : -1), 0, maxPage);
            return true;
        }
        if (_channelMenuOpen && key.Key == DesktopKey.Escape)
'@
Edit 'World\WorldServicesView.cs' '            () => SendChat(state, egress), () => state.ChatHistory.Clear());' '            () => SendChat(state, egress), () => state.ChatHistory.Clear(), RecentWhispers(state.ChatHistory, state.HeroName));'
Edit 'World\WorldServicesView.cs' @'
    internal bool ClickChatControl(int x, int y, Action send, Action clear)
    {
        if (_channelMenuOpen)
'@ @'
    internal bool ClickChatControl(int x, int y, Action send, Action clear, string[]? recent = null)
    {
        if (_recentOpen)
        {
            ChatHudRect menu = ChatHudLayout.RecentMenu(_recent.Length);
            _recentOpen = false;
            if (menu.Contains(x, y) && _recent.Length > 0)
            {
                int index = (y - menu.Y) / ChatHudLayout.MenuRowHeight;
                if (SelectChannel(GameWorldServicesPackets.Whisper))
                {
                    _recipient = _recent[index];
                    _recipientFocus = false;
                }
            }
            return true;
        }
        if (_logOpen && ChatHudLayout.LogPanel.Contains(x, y))
        {
            return true;
        }
        if (_channelMenuOpen)
'@
Edit 'World\WorldServicesView.cs' '        if (ChatHudLayout.Recipient.Contains(x, y))' @'
        if (ChatHudLayout.RecipientList.Contains(x, y))
        {
            _recent = recent ?? [];
            _recentOpen = true;
            _logOpen = false;
        }
        else if (ChatHudLayout.Log.Contains(x, y))
        {
            _logOpen = !_logOpen;
            _logPage = 0;
        }
        else if (ChatHudLayout.Action.Contains(x, y))
        {
            _chatNotice = "Emotion input is not qualified for this client yet.";
        }
        else if (ChatHudLayout.Recipient.Contains(x, y))
'@
Edit 'World\WorldServicesView.cs' '            _channelMenuOpen = true;' @'
            _channelMenuOpen = true;
            _logOpen = false;
'@
Edit 'World\WorldServicesView.cs' '            clear();' @'
            clear();
            _logPage = 0;
'@
Edit 'World\WorldServicesView.cs' @'
            if (_channelMenuOpen)
            {
                ChatHudRect menu
'@ @'
            if (_recentOpen)
            {
                ChatHudRect recentMenu = ChatHudLayout.RecentMenu(_recent.Length);
                int rx = x + recentMenu.X, ry = originY + recentMenu.Y;
                renderer.DrawSolidRectangle(rx, ry, recentMenu.Width, recentMenu.Height, new SpriteColor(156, 135, 80, 255));
                renderer.DrawSolidRectangle(rx + 1, ry + 1, recentMenu.Width - 2, recentMenu.Height - 2, new SpriteColor(17, 34, 45, 255));
                if (_recent.Length == 0)
                {
                    hud.DrawChatText(renderer, "No recent whispers", rx + 5, ry + 3, recentMenu.Width - 10);
                }
                for (int i = 0; i < _recent.Length; i++)
                {
                    hud.DrawChatText(renderer, _recent[i], rx + 5, ry + i * ChatHudLayout.MenuRowHeight + 3, recentMenu.Width - 10);
                }
            }
            if (_logOpen)
            {
                ChatHudRect log = ChatHudLayout.LogPanel;
                int lx = x + log.X, ly = originY + log.Y;
                renderer.DrawSolidRectangle(lx, ly, log.Width, log.Height, new SpriteColor(156, 135, 80, 255));
                renderer.DrawSolidRectangle(lx + 1, ly + 1, log.Width - 2, log.Height - 2, new SpriteColor(17, 34, 45, 255));
                int maxPage = Math.Max(0, (state.ChatHistory.Count - 1) / 12);
                _logPage = Math.Clamp(_logPage, 0, maxPage);
                hud.DrawChatText(renderer, $"Session chat log   PgUp / PgDn / Esc   {_logPage + 1}/{maxPage + 1}", lx + 8, ly + 6, log.Width - 16);
                GameWorldChat[] page = state.ChatHistory.Reverse().Skip(_logPage * 12).Take(12).Reverse().ToArray();
                for (int i = 0; i < page.Length; i++)
                {
                    hud.DrawChatText(renderer, $"[{page[i].Channel}] {page[i].Sender}: {page[i].Text}", lx + 8, ly + 30 + i * 19, log.Width - 16);
                }
            }
            if (_channelMenuOpen)
            {
                ChatHudRect menu
'@
'CHAT_EXTRA_HUD_APPLIED'
