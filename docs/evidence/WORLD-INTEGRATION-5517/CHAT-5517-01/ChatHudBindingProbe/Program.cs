using OpenConquer.Client.World;
using OpenConquer.Client.UI.Hud.Rendering;
int n=0, sends=0, clears=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);n++;}
var view=new WorldServicesView();
bool Click(int x,int y)=>view.ClickChatControl(x,y,()=>sends++,()=>clears++);
void Choose(int row){var menu=ChatHudLayout.Menu(8);Click(173,5);Click(menu.X+4,menu.Y+row*ChatHudLayout.MenuRowHeight+5);}
foreach(uint channel in new uint[]{2000,2003,2004,2009,2021}){
Check(view.SelectChannel(channel),"select channel "+channel);
Click(43,5);
Check(view.SelectedChannel==channel&&!view.RecipientFocused,"ALLUSERS preserves "+channel);
}
Choose(1);
Check(view.SelectedChannel==2001&&view.RecipientFocused,"select Whisper row enters recipient focus");
view.Text('a');
Click(232,6);
Check(!view.RecipientFocused&&view.SelectedChannel==2001,"message focus preserves Whisper");
Click(43,5);
Check(view.RecipientFocused&&view.SelectedChannel==2001,"Whisper recipient editable");
Click(173,5);
Check(view.ChannelMenuOpen&&view.SelectedChannel==2001,"open mode menu without channel change");
Click(600,7);
Check(!view.ChannelMenuOpen&&sends==0,"outside dismissal cannot send");
Click(600,7);
Check(sends==1,"Send hitbox");
Click(620,5);
Check(clears==1,"Clear hitbox");
Choose(4);
Check(view.SelectedChannel==2001&&view.ChatNotice.Contains("Clan"),"disabled Clan preserves channel");
Choose(7);
Check(view.SelectedChannel==2001&&view.ChatNotice.Contains("Service"),"disabled Service preserves channel");
Choose(2);
Check(view.SelectedChannel==2003&&!view.RecipientFocused,"Team row selected exactly");
Click(173,5);
Check(Click(50,-40)&&!view.ChannelMenuOpen,"outside popup click consumed");
Check(!Click(50,-40),"ordinary world click not consumed");
Check(ChatHudLayout.OriginY(600)==529&&ChatHudLayout.OriginY(768)==697,"reference origins");
var art=MainHudChatArtwork.Load(null!);
Check(art.Available&&art.Images.ContainsKey("TalkBtnG"),"original Service artwork decoded");
Check(MainHudChatArtworkRenderer.ModeSprite(2014)=="TalkBtnG"&&MainHudChatArtworkRenderer.ModeSprite(2003)=="TalkBtnD","mode artwork mapping");
Console.WriteLine($"TOTAL {n} PASS");