using System.Buffers.Binary;
using OpenConquer.Client.World;
using OpenConquer.Content.Items;
using OpenConquer.Networking.Game.Framing;
using OpenConquer.Networking.Game.World;

int n=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);n++;}
byte[] p=GameWorldServicesPackets.ItemRequest(1234567,4,4,100);
Check(p.Length==84&&BinaryPrimitives.ReadUInt16LittleEndian(p)==84&&BinaryPrimitives.ReadUInt16LittleEndian(p.AsSpan(2))==1009,"legacy 1009 request header");
Check(BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(4))==1234567&&BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(8))==4&&BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(12))==4&&BinaryPrimitives.ReadUInt32LittleEndian(p.AsSpan(16))==100,"legacy 1009 use/equip fields");
Span<byte> storage=stackalloc byte[GameMessageBuffer.Capacity];
var e=new WorldHeroEquipment();
Check(e.Apply(new GameItemRecord1008(1234567,410003,100,1,0,0,0))&&e.Inventory.Count==1,"server item hydration");
byte[] equip=GameWorldServicesPackets.ItemRequest(1234567,4,5,101);
Check(GameMessageBuffer.TryLoad(equip,storage,out var m)&&e.Apply(GameItem1009.Read(m))&&e.Inventory.Count==0&&e.GetActiveItem(4)?.Id==1234567,"server equip acknowledgement moves item");
byte[] unequip=GameWorldServicesPackets.ItemRequest(1234567,4,6,102);
Check(GameMessageBuffer.TryLoad(unequip,storage,out m)&&e.Apply(GameItem1009.Read(m))&&e.Inventory.Count==1&&e.GetActiveItem(4)==null,"server unequip acknowledgement moves item");
byte[] remove=GameWorldServicesPackets.ItemRequest(1234567,0,3,103);
Check(GameMessageBuffer.TryLoad(remove,storage,out m)&&e.Apply(GameItem1009.Read(m))&&e.Inventory.Count==0,"server item removal");
Check(WorldServicesView.EquipSlot(410003)==4&&WorldServicesView.EquipSlot(105000)==5&&WorldServicesView.EquipSlot(134155)==9&&WorldServicesView.EquipSlot(1000000)==0,"Albetros item slot categories");
foreach(uint channel in new uint[]{2000,2001,2003,2004,2009})
{
    byte[] chat=GameWorldServicesPackets.ChatRequest(channel,"Hero","Recipient","hello");
    Check(chat.Length==32+4+9+5&&chat[24]==4&&GameMessageBuffer.TryLoad(chat,storage,out m)&&GameWorldServicesPackets.TryReadChat(m,out var value)&&value.Channel==channel&&value.Sender=="Hero"&&value.Recipient=="Recipient"&&value.Text=="hello","chat contract "+channel);
}
byte[] bad=GameWorldServicesPackets.ChatRequest(2000,"Hero","ALLUSERS","hello");
bad[25]=255;
Check(GameMessageBuffer.TryLoad(bad,storage,out m)&&!GameWorldServicesPackets.TryReadChat(m,out _),"reject truncated chat entry");
byte[] prof=new byte[20];
BinaryPrimitives.WriteUInt16LittleEndian(prof,20);
BinaryPrimitives.WriteUInt16LittleEndian(prof.AsSpan(2),1025);
BinaryPrimitives.WriteUInt32LittleEndian(prof.AsSpan(4),410);
BinaryPrimitives.WriteUInt32LittleEndian(prof.AsSpan(8),3);
BinaryPrimitives.WriteUInt32LittleEndian(prof.AsSpan(12),500);
BinaryPrimitives.WriteUInt32LittleEndian(prof.AsSpan(16),1000);
Check(GameMessageBuffer.TryLoad(prof,storage,out m)&&GameWorldServicesPackets.TryReadProficiency(m,out var weapon)&&weapon.Type==410&&weapon.Level==3&&weapon.Experience==500&&weapon.RequiredExperience==1000,"weapon proficiency packet");
var catalog=ItemStatCatalog.Parse(File.ReadAllBytes(Path.Combine(args[0],"ini","itemtype.dat")),File.ReadAllBytes(Path.Combine(args[0],"ini","itemadd.ini")));
Check(catalog.TryGetItem(410003,out var item)&&!string.IsNullOrWhiteSpace(item.Name),"actual 5517 item catalog name");
Console.WriteLine("ITEM_CATALOG_SAMPLE "+item.Name);
WorldHeroAttributes attrs=default;
Check(attrs.TryApply(15,23,0,out attrs)&&attrs.Strength==23&&attrs.TryApply(16,11,0,out attrs)&&attrs.Agility==11&&attrs.TryApply(14,9,0,out attrs)&&attrs.Vitality==9&&attrs.TryApply(13,7,0,out attrs)&&attrs.Spirit==7,"authoritative attribute updates");
Console.WriteLine($"TOTAL {n} PASS");
