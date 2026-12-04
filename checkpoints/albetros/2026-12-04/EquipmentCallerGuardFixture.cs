using System;
enum ChatType{Talk}
enum ItemLocation{WeaponL}
class Item{}
class Player{
 public bool UsesNative5987Game;
 public Trade Trade;
 public string Name="fixture";
 public int Notices;
 public Equipment Equipment=new Equipment();
 public void SendMessage(string a,string b,string c,uint d,ChatType e){Notices++;}
}
class Equipment{
 public bool Result; public int Native,Legacy;
 public bool TryMoveNativeEquipment(Item i,ItemLocation l,bool e){Native++;return Result;}
 public void EquipItem(Item i,ItemLocation l){Legacy++;}
}
class Trade{
 public Player Owner,Target;
 public int Legacy,Requests;
 public void Process(Player sender){
                 // Until cross-owner settlement is acknowledged, do not expose
                // Native inventory to the legacy asynchronous transfer owner.
                if (Owner == null || sender == null) return;
                if (Owner.UsesNative5987Game || sender.UsesNative5987Game ||
                    (Target != null && Target.UsesNative5987Game))
                {
                    if (object.ReferenceEquals(Owner.Trade, this)) Owner.Trade = null;
                    if (Target != null && object.ReferenceEquals(Target.Trade, this)) Target.Trade = null;
                    return;
                }

 Legacy++;
 }
 public void Resolve(Player target){
 Target=target;
                             if (Target.UsesNative5987Game)
                            {
                                Owner.SendMessage("SYSTEM", Owner.Name, "Trade is temporarily unavailable for this client.", uint.MaxValue, ChatType.Talk);
                                if (object.ReferenceEquals(Owner.Trade, this)) Owner.Trade = null;
                                return;
                            }

 Requests++;
 }
}
class Fixture{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static bool Arrow(Player user,Item item){
                         if (user.UsesNative5987Game) return user.Equipment.TryMoveNativeEquipment(item, ItemLocation.WeaponL, true);
                        user.Equipment.EquipItem(item, ItemLocation.WeaponL);

 return false;
 }
 static void Main(){
 var owner=new Player();var native=new Player{UsesNative5987Game=true};var other=new Player();
 var t=new Trade{Owner=owner};owner.Trade=t;t.Resolve(native);Check(t.Requests==0&&owner.Trade==null&&owner.Notices==1,"native target guard");
 t=new Trade{Owner=owner,Target=native};owner.Trade=t;native.Trade=t;t.Process(owner);Check(t.Legacy==0&&owner.Trade==null&&native.Trade==null,"native in-flight transfer");
 t=new Trade{Owner=native,Target=owner};native.Trade=t;owner.Trade=t;t.Process(native);Check(t.Legacy==0&&native.Trade==null&&owner.Trade==null,"native initiating trade");
 t=new Trade{Owner=owner,Target=native};owner.Trade=t;var otherTrade=new Trade();native.Trade=otherTrade;t.Process(owner);Check(native.Trade==otherTrade,"unrelated trade preserved");
 t=new Trade{Owner=owner,Target=other};t.Process(owner);Check(t.Legacy==1,"legacy path retained");
 native.Equipment.Result=false;Check(!Arrow(native,new Item())&&native.Equipment.Native==1&&native.Equipment.Legacy==0,"native arrow failure no legacy fallback");
 native.Equipment.Result=true;Check(Arrow(native,new Item())&&native.Equipment.Native==2&&native.Equipment.Legacy==0,"native arrow success");
 Check(!Arrow(owner,new Item())&&owner.Equipment.Legacy==1,"legacy arrows unchanged");
 Console.WriteLine("NATIVE_EQUIPMENT_CALLER_GUARD_PASS "+n);
 }
}
