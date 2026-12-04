using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Data.SqlClient;
enum ItemLocation:ushort {Inventory=0, Head=1, Armor=3, WeaponR=4, WeaponL=5, Garment=9, ALTHead=21}
enum ProfessionSort{Trojan,Warrior,Monk,Ninja}
enum ItemAction{Equip,Unequip}
static class Database{
        internal enum ItemMoveResult { Rejected, Committed, Indeterminate }

        internal struct ItemPositionMove
        {
            internal readonly uint Uid;
            internal readonly ushort From, To;
            internal readonly ushort? Durability;
            internal ItemPositionMove(uint uid, ushort from, ushort to, ushort? durability = null)
            { Uid = uid; From = from; To = to; Durability = durability; }
        }

        internal static bool IsItemEquipmentPosition(ushort position)
        {
            return (position >= 1 && position <= 12) ||
                (position >= 15 && position <= 18) ||
                (position >= 21 && position <= 32);
        }

        private static bool IsItemStoragePosition(ushort position)
        {
            return position == 0 || IsItemEquipmentPosition(position) ||
                (position >= 5000 && position <= 5006);
        }

        // One inventory/storage move, or a two-row inventory/equipment swap.
        // All inputs must originate from the authoritative owner, not wire data.
        internal static bool ValidItemPositionPlan(IDictionary<uint, ushort> rows, ItemPositionMove[] moves)
        {
            if (rows == null || moves == null || moves.Length < 1 || moves.Length > 2 ||
                rows.Count > 488) return false;
            var final = new Dictionary<uint, ushort>(rows);
            var seen = new HashSet<uint>();
            foreach (var move in moves)
            {
                ushort old;
                if (move.Uid == 0 || !seen.Add(move.Uid) ||
                    !final.TryGetValue(move.Uid, out old) || old != move.From ||
                    move.From == move.To || !IsItemStoragePosition(move.From) ||
                    !IsItemStoragePosition(move.To) ||
                    (move.From != 0 && move.To != 0)) return false;
                final[move.Uid] = move.To;
            }
            if (moves.Length == 2 &&
                (!IsItemEquipmentPosition(moves[0].From == 0 ? moves[0].To : moves[0].From) ||
                 moves[0].From != moves[1].To || moves[0].To != moves[1].From)) return false;
            var counts = new Dictionary<ushort, int>();
            foreach (var row in final)
            {
                if (row.Key == 0 || !IsItemStoragePosition(row.Value)) return false;
                int count;
                counts.TryGetValue(row.Value, out count);
                count++;
                int limit = row.Value == 0 ? 40 : IsItemEquipmentPosition(row.Value) ? 1 : 60;
                if (count > limit) return false;
                counts[row.Value] = count;
            }
            return true;
        }

        private static void BindItemParameter(System.Data.IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }

        // This method does not publish changes to the in-memory owner. The caller
        // must hold the exclusive item/world mutation boundary and session ownership
        // through DB commit AND publication, and quarantine on Indeterminate.
        internal static ItemMoveResult ExecuteItemPositionTransaction(System.Data.IDbConnection connection,
            uint owner, ItemPositionMove[] moves, Func<bool> ownsSession)
        {
            if (connection == null || owner == 0 || moves == null ||
                moves.Length < 1 || moves.Length > 2 || ownsSession == null || !ownsSession())
                return ItemMoveResult.Rejected;
            moves = (ItemPositionMove[])moves.Clone();
            System.Data.IDbTransaction transaction = null;
            bool commitAttempted = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var engine = connection.CreateCommand())
                {
                    engine.CommandTimeout = 5;
                    engine.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('items','characters') AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(engine.ExecuteScalar()) != 2L) return ItemMoveResult.Rejected;
                }
                transaction = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandTimeout = 5;
                    command.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
                    BindItemParameter(command, "@owner", owner);
                    var existing = command.ExecuteScalar();
                    if (existing == null || existing == DBNull.Value || Convert.ToUInt32(existing) != owner)
                        throw new InvalidOperationException("Missing item owner");
                    command.CommandText = "SELECT UID,Position FROM Items WHERE Owner=@owner ORDER BY UID FOR UPDATE";
                    var rows = new Dictionary<uint, ushort>();
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            if (rows.Count >= 488) throw new InvalidOperationException("Item owner capacity exceeded");
                            rows.Add(Convert.ToUInt32(reader.GetValue(0)), Convert.ToUInt16(reader.GetValue(1)));
                        }
                    }
                    if (!ownsSession() || !ValidItemPositionPlan(rows, moves))
                        throw new InvalidOperationException("Item position precondition failed");
                    foreach (var move in moves.OrderBy(m => m.Uid))
                    {
                        command.Parameters.Clear();
                        BindItemParameter(command, "@owner", owner);
                        BindItemParameter(command, "@uid", move.Uid);
                        BindItemParameter(command, "@from", move.From);
                        BindItemParameter(command, "@to", move.To);
                        if (move.Durability.HasValue)
                            BindItemParameter(command, "@dura", move.Durability.Value);
                        command.CommandText = move.Durability.HasValue
                            ? "UPDATE Items SET Position=@to,Dura=@dura WHERE Owner=@owner AND UID=@uid AND Position=@from"
                            : "UPDATE Items SET Position=@to WHERE Owner=@owner AND UID=@uid AND Position=@from";
                        if (command.ExecuteNonQuery() != 1)
                            throw new InvalidOperationException("Item position write conflict");
                        command.CommandText = "SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid AND Position=@to" +
                            (move.Durability.HasValue ? " AND Dura=@dura" : "");
                        if (Convert.ToInt64(command.ExecuteScalar()) != 1L)
                            throw new InvalidOperationException("Item position readback conflict");
                    }
                }
                if (!ownsSession()) throw new InvalidOperationException("Item session changed");
                commitAttempted = true;
                transaction.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("ITEM_POSITION_TRANSACTION_FAIL " + error.GetType().Name);
                if (transaction == null) return ItemMoveResult.Rejected;
                try { transaction.Rollback(); }
                catch (Exception rollback)
                {
                    Console.WriteLine("ITEM_POSITION_ROLLBACK_FAIL " + rollback.GetType().Name);
                    return ItemMoveResult.Indeterminate;
                }
                return commitAttempted ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (transaction != null)
                    try { transaction.Dispose(); }
                    catch (Exception error) { Console.WriteLine("ITEM_POSITION_DISPOSE_FAIL " + error.GetType().Name); }
            }
        }



}
static class Kernel{
 public static bool ExclusiveItemWorldBoundaryHeld,Allow=true;
 public static bool TryRunExclusiveItemMutation(Action a){if(!Allow)return false;ExclusiveItemWorldBoundaryHeld=true;try{a();return true;}finally{ExclusiveItemWorldBoundaryHeld=false;}}
}
static class Calculations{
 public static class Items{
 public static bool CanEquip(Player p,Structures.ItemInfo i){return p.Allowed;}
 public static ItemLocation ItemPosition(uint id){return id==1?ItemLocation.Head:id==2||id==3?ItemLocation.WeaponR:id==4?ItemLocation.WeaponL:ItemLocation.Inventory;}
 public static bool IsOneHand(uint id){return id==2;}
 public static bool IsTwoHand(uint id){return id==3;}
 }
}
class Player{
 public bool UsesNative5987Game=true,Allowed=true,Owner=true,Disconnected;
 public int ProfessionLevel=2;
 public ProfessionSort ProfessionSort=ProfessionSort.Trojan;
 public class MapType{public uint ID=1002;}
 public MapType Map=new MapType();
 public Structures.ItemInfo _disguiseGarment;
 public Dictionary<uint,Structures.ItemInfo> Inventory=new Dictionary<uint,Structures.ItemInfo>();
 public int Sends,Recalcs,Calls;
 public FakeConnection Conn=new FakeConnection();
 public void Send(object p){if(Conn.Commits==0)throw new Exception("premature send");Sends++;}
 public void Recalculate(){Recalcs++;}
 public void Disconnect(bool save){if(save)throw new Exception("stale save");Disconnected=true;}
 public Database.ItemMoveResult CommitNativeItemPositionPlan(Func<Database.ItemPositionMove[]> plan,Action publish){
  if(!Owner||!Kernel.ExclusiveItemWorldBoundaryHeld)return Database.ItemMoveResult.Rejected;
  var m=plan();if(m==null)return Database.ItemMoveResult.Rejected;
  Calls++;
  var result=Database.ExecuteItemPositionTransaction(Conn,9,m,()=>Owner);
  if(result==Database.ItemMoveResult.Committed)publish();
  return result;
 }
}
static class Packet{
 public class ItemPacket{public uint Id;public ItemAction Action;public ushort Data1Low;}
 public static class ItemInfoPacket{public static object Create(Structures.ItemInfo i,ushort m){return i;}}
}
static class Structures{
 public class ItemInfo{public uint UniqueID,StaticID;public ushort Location,CurrentDura;public int? ItemtypeData=1;}
 public class Equipment{
 public Player Owner;
 public Dictionary<ItemLocation,ItemInfo> Slots=new Dictionary<ItemLocation,ItemInfo>();
 public Equipment(Player p){Owner=p;}
 public ItemInfo GetItemBySlot(ItemLocation l){ItemInfo i;Slots.TryGetValue(l,out i);return i;}
 public void SetSlot(ItemInfo i,ItemLocation l){Slots[l]=i;}
 public int Refresh;
 public void ShowOthersGear(ItemLocation l){Refresh++;}
 public void DisplayGears(){Refresh++;}
             internal bool TryMoveNativeEquipment(ItemInfo item, ItemLocation loc, bool equip, bool update = true)
            {
                if (item == null || Owner == null || !Owner.UsesNative5987Game ||
                    !Database.IsItemEquipmentPosition((ushort)loc)) return false;
                var result = Database.ItemMoveResult.Rejected;
                Action execute = () =>
                {
                    ItemInfo previous = null;
                    result = Owner.CommitNativeItemPositionPlan(() =>
                    {
                        if (item.UniqueID == 0 || !item.ItemtypeData.HasValue ||
                            object.ReferenceEquals(item, Owner._disguiseGarment)) return null;
                        previous = GetItemBySlot(loc);
                        if (equip)
                        {
                            ItemInfo owned;
                            if (item.Location != 0 ||
                                !Owner.Inventory.TryGetValue(item.UniqueID, out owned) ||
                                !object.ReferenceEquals(item, owned) ||
                                !NativeEquipSlotAllowed(item, loc)) return null;
                            if (previous != null && (previous.Location != (ushort)loc ||
                                previous.UniqueID == 0 || previous.UniqueID == item.UniqueID ||
                                Owner.Inventory.ContainsKey(previous.UniqueID) ||
                                object.ReferenceEquals(previous, Owner._disguiseGarment))) return null;
                            var move = new Database.ItemPositionMove(item.UniqueID, 0, (ushort)loc, item.CurrentDura);
                            return previous == null ? new[] { move } :
                                new[] { move, new Database.ItemPositionMove(previous.UniqueID, (ushort)loc, 0, previous.CurrentDura) };
                        }
                        if (!object.ReferenceEquals(previous, item) || item.Location != (ushort)loc ||
                            Owner.Inventory.Count >= 40 || Owner.Inventory.ContainsKey(item.UniqueID)) return null;
                        return new[] { new Database.ItemPositionMove(item.UniqueID, (ushort)loc, 0, item.CurrentDura) };
                    }, () =>
                    {
                        if (!object.ReferenceEquals(GetItemBySlot(loc), previous))
                            throw new InvalidOperationException("Equipment changed before publication");
                        if (equip)
                        {
                            ItemInfo owned;
                            if (!Owner.Inventory.TryGetValue(item.UniqueID, out owned) ||
                                !object.ReferenceEquals(owned, item) || item.Location != 0 ||
                                !Owner.Inventory.Remove(item.UniqueID))
                                throw new InvalidOperationException("Inventory changed before publication");
                            if (previous != null)
                            {
                                previous.Location = 0;
                                Owner.Inventory.Add(previous.UniqueID, previous);
                            }
                            item.Location = (ushort)loc;
                            SetSlot(item, loc);
                        }
                        else
                        {
                            SetSlot(null, loc);
                            item.Location = 0;
                            Owner.Inventory.Add(item.UniqueID, item);
                        }
                    });
                    if (result != Database.ItemMoveResult.Committed) return;
                    // Domain state is already committed. Never acknowledge a rejected move.
                    var removed = equip ? previous : item;
                    if (removed != null)
                    {
                        Owner.Send(new Packet.ItemPacket { Id = removed.UniqueID, Action = ItemAction.Unequip, Data1Low = (ushort)loc });
                        Owner.Send(Packet.ItemInfoPacket.Create(removed, 1));
                    }
                    if (equip)
                        Owner.Send(new Packet.ItemPacket { Id = item.UniqueID, Action = ItemAction.Equip, Data1Low = (ushort)loc });
                    Owner.Recalculate();
                    if (update)
                    {
                        ShowOthersGear(loc);
                        DisplayGears();
                    }
                };
                if (Kernel.ExclusiveItemWorldBoundaryHeld) execute();
                else if (!Kernel.TryRunExclusiveItemMutation(execute)) return false;
                if (result == Database.ItemMoveResult.Indeterminate) Owner.Disconnect(false);
                return result == Database.ItemMoveResult.Committed;
            }

            private bool NativeEquipSlotAllowed(ItemInfo item, ItemLocation loc)
            {
                if (Owner.Map == null || Owner.Map.ID == 2060 || Owner.Map.ID == 700 ||
                    !Calculations.Items.CanEquip(Owner, item)) return false;
                // Alternate slots share the corresponding main slot's item category.
                var baseSlot = (ushort)loc >= 21 ? (ItemLocation)((ushort)loc - 20) : loc;
                var expected = Calculations.Items.ItemPosition(item.StaticID);
                if (expected == ItemLocation.Inventory) return false;
                if (baseSlot == ItemLocation.WeaponL)
                {
                    if (Calculations.Items.IsTwoHand(item.StaticID)) return false;
                    if (Calculations.Items.IsOneHand(item.StaticID))
                        return (Owner.ProfessionSort == ProfessionSort.Trojan ||
                            Owner.ProfessionSort == ProfessionSort.Monk ||
                            Owner.ProfessionSort == ProfessionSort.Ninja) && Owner.ProfessionLevel >= 2;
                }
                return expected == baseSlot;
            }



 }
}
class FakeConnection : IDbConnection {
 public Dictionary<uint,ushort> Rows=new Dictionary<uint,ushort>();
 public Dictionary<uint,ushort> Work; public Dictionary<uint,ushort> Dura=new Dictionary<uint,ushort>(), WorkDura;
 public bool Engine=true,OwnerExists=true,FailCommit,FailRollback,ReadbackFail;
 public int FailWriteAt,Updates,Commits,Rollbacks,Opens;
 public uint ExpectedOwner=9;
 public bool OwnerFilters=true,Serializable;
 public string ConnectionString{get;set;} public int ConnectionTimeout{get{return 0;}}
 public string Database{get{return "fixture";}} public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;Opens++;}
 public void Close(){State=ConnectionState.Closed;}
 public void Dispose(){Close();}
 public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Unspecified);}
 public IDbTransaction BeginTransaction(IsolationLevel level){Serializable=level==IsolationLevel.Serializable;Work=new Dictionary<uint,ushort>(Rows);WorkDura=new Dictionary<uint,ushort>(Dura);return new Tx(this);}
 class Tx:IDbTransaction{
  FakeConnection c;public Tx(FakeConnection c){this.c=c;}
  public IDbConnection Connection{get{return c;}} public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
  public void Commit(){c.Commits++;if(c.FailCommit)throw new Exception("fixture commit");c.Rows=new Dictionary<uint,ushort>(c.Work);c.Dura=new Dictionary<uint,ushort>(c.WorkDura);}
  public void Rollback(){c.Rollbacks++;if(c.FailRollback)throw new Exception("fixture rollback");c.Work=null;c.WorkDura=null;}
  public void Dispose(){}
 }
 class Cmd:IDbCommand{
  FakeConnection c;SqlCommand inner=new SqlCommand();
  public Cmd(FakeConnection c){this.c=c;}
  public string CommandText{get;set;} public int CommandTimeout{get;set;}
  public CommandType CommandType{get;set;} public IDbConnection Connection{get;set;}
  public IDbTransaction Transaction{get;set;} public UpdateRowSource UpdatedRowSource{get;set;}
  public IDataParameterCollection Parameters{get{return inner.Parameters;}}
  public IDbDataParameter CreateParameter(){return new SqlParameter();}
  uint U(string k){return Convert.ToUInt32(((IDataParameter)Parameters[k]).Value);}
  void CheckOwner(){c.OwnerFilters &= U("@owner")==c.ExpectedOwner && Transaction!=null && CommandTimeout==5;}
  public object ExecuteScalar(){
   if(CommandText.Contains("information_schema"))return c.Engine?2:1;
   CheckOwner();
   if(CommandText.StartsWith("SELECT UID FROM Characters"))return c.OwnerExists?(object)c.ExpectedOwner:null;
   if(CommandText.StartsWith("SELECT COUNT(*) FROM Items")){
    ushort p;return !c.ReadbackFail&&c.Work.TryGetValue(U("@uid"),out p)&&p==U("@to")&&(!Parameters.Contains("@dura")||c.WorkDura[U("@uid")]==U("@dura"))?1:0;
   }
   throw new Exception("unexpected scalar");
  }
  public int ExecuteNonQuery(){
   CheckOwner();c.OwnerFilters &= CommandText==(Parameters.Contains("@dura")?"UPDATE Items SET Position=@to,Dura=@dura WHERE Owner=@owner AND UID=@uid AND Position=@from":"UPDATE Items SET Position=@to WHERE Owner=@owner AND UID=@uid AND Position=@from");
   c.Updates++;if(c.FailWriteAt==c.Updates)return 0;
   ushort p;if(!c.Work.TryGetValue(U("@uid"),out p)||p!=U("@from"))return 0;
   c.Work[U("@uid")]=(ushort)U("@to");if(Parameters.Contains("@dura"))c.WorkDura[U("@uid")]=(ushort)U("@dura");return 1;
  }
  public IDataReader ExecuteReader(){CheckOwner();var t=new DataTable();t.Columns.Add("UID",typeof(uint));t.Columns.Add("Position",typeof(ushort));foreach(var row in c.Work)t.Rows.Add(row.Key,row.Value);return t.CreateDataReader();}
  public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}
  public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}

class Fixture{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Structures.ItemInfo I(uint uid,uint type,ushort pos=0,ushort dura=17){return new Structures.ItemInfo{UniqueID=uid,StaticID=type,Location=pos,CurrentDura=dura};}
 static void Put(Player p,Structures.Equipment e,Structures.ItemInfo i){p.Conn.Rows.Add(i.UniqueID,i.Location);p.Conn.Dura.Add(i.UniqueID,99);if(i.Location==0)p.Inventory.Add(i.UniqueID,i);else e.SetSlot(i,(ItemLocation)i.Location);}
 static void Main(){
 var p=new Player();var e=new Structures.Equipment(p);var a=I(1,1);var b=I(2,1,1,23);Put(p,e,a);Put(p,e,b);
 Check(!e.TryMoveNativeEquipment(a,ItemLocation.Armor,true)&&p.Calls==0,"wrong slot");
 Check(!e.TryMoveNativeEquipment(I(1,1),ItemLocation.Head,true)&&p.Calls==0,"foreign object");
 p.Allowed=false;Check(!e.TryMoveNativeEquipment(a,ItemLocation.Head,true),"requirements");p.Allowed=true;
 p.Map.ID=700;Check(!e.TryMoveNativeEquipment(a,ItemLocation.Head,true),"restricted map");p.Map.ID=1002;
 p.Owner=false;Check(!e.TryMoveNativeEquipment(a,ItemLocation.Head,true),"owner");p.Owner=true;
 Kernel.Allow=false;Check(!e.TryMoveNativeEquipment(a,ItemLocation.Head,true),"no lock");Kernel.Allow=true;
 p.Conn.FailWriteAt=2;Check(!e.TryMoveNativeEquipment(a,ItemLocation.Head,true)&&p.Inventory[1]==a&&e.GetItemBySlot(ItemLocation.Head)==b&&p.Sends==0&&p.Conn.Rows[1]==0&&p.Conn.Rows[2]==1&&p.Conn.Dura[1]==99&&p.Conn.Dura[2]==99,"atomic swap rollback");
 p.Conn.FailWriteAt=0;
 for(uint i=3;i<=41;i++)Put(p,e,I(i,1));
 Check(e.TryMoveNativeEquipment(a,ItemLocation.Head,true)&&e.GetItemBySlot(ItemLocation.Head)==a&&p.Inventory[2]==b&&p.Inventory.Count==40&&p.Conn.Rows[1]==1&&p.Conn.Rows[2]==0&&p.Conn.Dura[1]==17&&p.Conn.Dura[2]==23&&p.Conn.OwnerFilters&&p.Sends==3,"full inventory atomic swap including durability");
 Check(!e.TryMoveNativeEquipment(a,ItemLocation.Head,false),"full unequip");
 p.Inventory.Remove(3);p.Conn.Rows.Remove(3);p.Conn.Dura.Remove(3);
 Check(!e.TryMoveNativeEquipment(b,ItemLocation.Head,false),"stale slot");
 p._disguiseGarment=a;Check(!e.TryMoveNativeEquipment(a,ItemLocation.Head,false),"disguise");p._disguiseGarment=null;
 Check(e.TryMoveNativeEquipment(a,ItemLocation.Head,false,false)&&p.Inventory[1]==a&&a.Location==0&&e.GetItemBySlot(ItemLocation.Head)==null&&p.Conn.Rows[1]==0&&e.Refresh==2,"unequip no display refresh");
 Check(e.TryMoveNativeEquipment(a,ItemLocation.ALTHead,true)&&a.Location==21,"alternate slot");
 p=new Player();e=new Structures.Equipment(p);a=I(1,2);Put(p,e,a);p.ProfessionSort=ProfessionSort.Warrior;
 Check(!e.TryMoveNativeEquipment(a,ItemLocation.WeaponL,true),"offhand profession");
 p.ProfessionSort=ProfessionSort.Trojan;p.ProfessionLevel=1;Check(!e.TryMoveNativeEquipment(a,ItemLocation.WeaponL,true),"offhand promotion");p.ProfessionLevel=2;
 Check(e.TryMoveNativeEquipment(a,ItemLocation.WeaponL,true),"offhand allowed");
 b=I(2,3);Put(p,e,b);Check(!e.TryMoveNativeEquipment(b,ItemLocation.WeaponL,true),"two hand offhand");
 p.Conn.FailCommit=true;int sends=p.Sends;Check(!e.TryMoveNativeEquipment(a,ItemLocation.WeaponL,false)&&p.Disconnected&&p.Sends==sends&&a.Location==5,"uncertain commit disconnect");
 Console.WriteLine("NATIVE_EQUIPMENT_TRANSACTION_PASS "+n);
 }
}
