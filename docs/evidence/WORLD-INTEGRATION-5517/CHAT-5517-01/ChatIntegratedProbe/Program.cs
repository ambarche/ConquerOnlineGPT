using OpenConquer.Client.World;
using OpenConquer.Client.UI.Hud.Rendering;
using OpenConquer.Networking.Game.World;
int n=0, sends=0, clears=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);n++;}
var view=new WorldServicesView();
bool Click(int x,int y,string[]? recent=null)=>view.ClickChatControl(x,y,()=>sends++,()=>clears++,recent);
void Choose(int row){var menu=ChatHudLayout.Menu(8);Click(173,5);Click(menu.X+4,menu.Y+row*ChatHudLayout.MenuRowHeight+5);}
foreach(uint channel in new uint[]{2000,2003,2004,2006,2009,2021,2014}){
Check(view.SelectChannel(channel),"select channel "+channel);
Click(43,5);
Check(view.SelectedChannel==channel&&!view.RecipientFocused,"ALLUSERS preserves "+channel);
}
Choose(1);
Check(view.SelectedChannel==2001&&view.RecipientFocused,"select Whisper row enters recipient focus");
view.Text('a');Click(232,6);
Check(!view.RecipientFocused&&view.SelectedChannel==2001,"message focus preserves Whisper");
Click(43,5);
Check(view.RecipientFocused&&view.SelectedChannel==2001,"Whisper recipient editable");
Click(173,5);
Check(view.ChannelMenuOpen&&view.SelectedChannel==2001,"open mode menu without channel change");
Click(600,7);
Check(!view.ChannelMenuOpen&&sends==0,"outside dismissal cannot send");
Click(600,7);Check(sends==1,"Send hitbox");
Click(620,5);Check(clears==1,"Clear hitbox");
Choose(4);Check(view.SelectedChannel==2006,"Clan row selected");
Choose(7);Check(view.SelectedChannel==2014,"Service row selected");
Choose(2);Check(view.SelectedChannel==2003&&!view.RecipientFocused,"Team row selected exactly");
Click(173,5);Check(Click(50,-40)&&!view.ChannelMenuOpen,"outside popup click consumed");
Check(!Click(50,-40),"ordinary world click not consumed");
Check(ChatHudLayout.OriginY(600)==529&&ChatHudLayout.OriginY(768)==697,"reference origins");
var art=MainHudChatArtwork.Load(null!);
Check(art.Available&&art.Images.ContainsKey("TalkBtnList")&&art.Images.ContainsKey("TalkBtnLog")&&art.Images.ContainsKey("TalkBtnAct"),"original List Log Action artwork decoded");
Check(MainHudChatArtworkRenderer.ModeSprite(2014)=="TalkBtnG"&&MainHudChatArtworkRenderer.ModeSprite(2003)=="TalkBtnD","mode artwork mapping");
var history=new[]{new GameWorldChat(2001,"Other","me","one"),new GameWorldChat(2001,"me","Friend","two"),new GameWorldChat(2000,"NotWhisper","ALLUSERS","three"),new GameWorldChat(2001,"OTHER","me","four"),new GameWorldChat(2001,"me","me","five")};
var recent=WorldServicesView.RecentWhispers(history,"me");
Check(recent.SequenceEqual(new[]{"OTHER","Friend"}),"recent whispers case-insensitive dedup and self exclusion");
Click(18,7,recent);Check(view.RecentOpen&&view.SelectedChannel==2003,"recent list opens without changing channel");
var bounds=ChatHudLayout.RecentMenu(recent.Length);Click(bounds.X+1,bounds.Y+1);
Check(view.SelectedChannel==2001&&view.Recipient=="OTHER"&&!view.RecentOpen,"explicit recent recipient selection");
Click(671,5);Check(view.LogOpen,"log opens");
var log=ChatHudLayout.LogPanel;Check(Click(log.X+1,log.Y+1),"log panel consumes click");
Click(671,5);Check(!view.LogOpen,"log closes");
Click(574,6);Check(view.ChatNotice.Contains("not qualified"),"unqualified emotion reports limitation");
Check(WorldServicesView.TryResolveChat("clan",2006,"",out var ch,out _,out _,out _)&&ch==2006,"Clan input route");
Check(WorldServicesView.TryResolveChat("service",2014,"",out ch,out _,out _,out _)&&ch==2014,"Service input route");
Console.WriteLine($"CLIENT TOTAL {n} PASS");
