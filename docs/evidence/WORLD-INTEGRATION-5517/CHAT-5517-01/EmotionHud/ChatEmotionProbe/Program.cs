using System.Reflection;
using OpenConquer.Client.UI.Hud.Rendering;
using OpenConquer.Client.World;
using OpenConquer.Networking.Game.Framing;
using OpenConquer.Networking.Game.World;

int checks = 0;
void Check(bool ok, string label)
{
    if (!ok)
    {
        throw new InvalidOperationException(label);
    }

    Console.WriteLine("PASS " + label);
    checks++;
}

var artwork = MainHudChatArtwork.Load(null!);
Check(artwork.Available && artwork.PressedImages.Count == 12, "12 pressed DDS frames and normal artwork loaded from candidate");
Check(artwork.EmotionFrames.Length == 68 && artwork.EmotionFrames.All(frames => frames.Length > 0) &&
    artwork.EmotionFrames.Sum(frames => frames.Length) == 341, "all 68 ANI sections and 341 declared frame references loaded");
Check(Enumerable.Range(0, 68).All(id =>
    ChatEmotion.TryReadToken(ChatEmotion.Token(id), out int actual) && actual == id), "every original emotion ID round-trips");
Check(ChatEmotion.Token(0) == "#00" && ChatEmotion.Token(9) == "#09" && ChatEmotion.Token(67) == "#67", "native token formatting");
Check(!ChatEmotion.TryReadToken("#68", out _) && !ChatEmotion.TryReadToken("#9", out _) &&
    !ChatEmotion.TryReadToken("#xy", out _) && !ChatEmotion.TryReadToken("#０１", out _), "invalid and non-ASCII tokens remain text");
Check(Enumerable.Range(0, 68).All(id =>
{
    ChatHudRect cell = ChatHudLayout.EmotionCell(id);
    return ChatHudLayout.EmotionIndex(cell.X + 1, cell.Y + 1) == id;
}), "every displayed emotion maps to its own hitbox");
ChatHudRect emptyCell = ChatHudLayout.EmotionCell(68);
Check(ChatHudLayout.EmotionIndex(emptyCell.X, emptyCell.Y) == -1, "empty last-row cells cannot select");

int sends = 0;
int clears = 0;
var view = new WorldServicesView();
var draft = typeof(WorldServicesView).GetField("_chat", BindingFlags.Instance | BindingFlags.NonPublic)!;
string Draft() => (string)draft.GetValue(view)!;
bool Click(int x, int y, bool emotions = true) =>
    view.ClickChatControl(x, y, () => sends++, () => clears++, emotions: emotions);

var action = ChatHudLayout.Action;
var log = ChatHudLayout.Log;
var send = ChatHudLayout.Send;
var clear = ChatHudLayout.Clear;
var cell67 = ChatHudLayout.EmotionCell(67);
bool ClickRect(ChatHudRect rect) => Click(rect.X + 1, rect.Y + 1);

view.SelectChannel(GameWorldServicesPackets.Whisper);
view.Text('P');
Check(ClickRect(action) && view.ChatPopupOpen && view.PressedChatButton == action, "Emotion opens on its original button and shows pressed state");
view.MoveChatPointer(true, 0, 0, 600);
Check(view.PressedChatButton is null, "moving outside the button clears its pressed frame");
view.MoveChatPointer(true, ChatHudLayout.OriginX + action.X, ChatHudLayout.OriginY(600) + action.Y, 600);
Check(view.PressedChatButton == action, "pressed state follows pointer while held");
view.ReleaseChatPointer();
Check(view.PressedChatButton is null && view.ChatPopupOpen, "release restores normal frame and leaves picker open");
view.Text('X');
Check(Draft().Length == 0 && view.Recipient == "P", "picker blocks editing hidden fields");
Check(ClickRect(cell67) && !view.ChatPopupOpen && Draft() == "#67" && view.Recipient == "P" &&
    !view.RecipientFocused && view.SelectedChannel == GameWorldServicesPackets.Whisper && sends == 0,
    "selection appends to message draft without sending or changing recipient/channel");

Check(WorldServicesView.TryResolveChat(Draft(), view.SelectedChannel, view.Recipient, out uint channel,
    out string recipient, out string words, out _) && words == "#67", "normal Whisper resolution preserves emotion text");
byte[] body = GameWorldServicesPackets.ChatRequest(channel, "Alice", recipient, words);
Span<byte> storage = stackalloc byte[GameMessageBuffer.Capacity];
Check(GameMessageBuffer.TryLoad(body, storage, out GameMessageBuffer message) && message.Type == 1004 &&
    GameWorldServicesPackets.TryReadChat(message, out GameWorldChat chat) && chat.Text == "#67" && chat.Recipient == "P",
    "production 1004 codec carries and decodes the selected token");

Check(ClickRect(action) && ClickRect(send) && !view.ChatPopupOpen && sends == 0 && Draft() == "#67",
    "outside click over Send dismisses the picker and preserves draft");
Check(ClickRect(log) && view.LogOpen && ClickRect(clear) && !view.ChatPopupOpen && clears == 0,
    "outside click over Clear closes log without clearing");
Check(ClickRect(action) && Click(1, -200) && !view.ChatPopupOpen && !Click(1, -200),
    "ground click dismisses picker once and ordinary movement hit testing resumes");
Check(Click(action.X + 1, action.Y + 1, false) && !view.ChatPopupOpen, "missing assets keep the picker closed");

for (int i = Draft().Length; i < 179; i++)
{
    view.Text('a');
}
Check(ClickRect(action) && ClickRect(cell67) && Draft().Length == 179 &&
    view.ChatNotice == "Chat message is full.", "emotion token is never partially appended at the draft limit");

Console.WriteLine($"CLIENT EMOTION TOTAL {checks} PASS");
