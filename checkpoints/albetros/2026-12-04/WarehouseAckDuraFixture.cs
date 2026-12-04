using System;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Collections.Generic;
namespace Core.Enum{public enum ItemAction {Remove=3}}
enum ItemLocation:ushort{WeaponL=5}
static class Database{
 internal enum ItemMoveResult{Rejected,Committed,Indeterminate}
 internal struct ItemPositionMove{public uint Uid;public ushort From,To;public ItemPositionMove(uint u,ushort f,ushort t){Uid=u;From=f;To=t;}}
 internal static bool IsItemEquipmentPosition(ushort p){return p>=1&&p<=12;}
         private static void BindItemParameter(System.Data.IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }


         internal static ItemMoveResult ExecuteOwnedDurabilityWrite(System.Data.IDbConnection connection,
            uint owner, uint uid, ushort position, ushort durability, Func<bool> owns)
        {
            if (connection == null || owner == 0 || uid == 0 || !IsItemEquipmentPosition(position) ||
                owns == null || !owns()) return ItemMoveResult.Rejected;
            System.Data.IDbTransaction tx = null;
            bool committing = false;
            try
            {
                if (connection.State != System.Data.ConnectionState.Open) connection.Open();
                using (var c = connection.CreateCommand())
                {
                    c.CommandTimeout = 5;
                    c.CommandText = "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('items','characters') AND ENGINE='InnoDB'";
                    if (Convert.ToInt64(c.ExecuteScalar()) != 2) return ItemMoveResult.Rejected;
                    tx = connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction = tx;
                    c.CommandText = "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE";
                    BindItemParameter(c, "@owner", owner);
                    var row = c.ExecuteScalar();
                    if (row == null || row == DBNull.Value || Convert.ToUInt32(row) != owner || !owns())
                        throw new InvalidOperationException("Missing durability owner");
                    BindItemParameter(c, "@uid", uid);
                    BindItemParameter(c, "@position", position);
                    const string predicate = " WHERE Owner=@owner AND UID=@uid AND Position=@position";
                    c.CommandText = "SELECT Dura FROM Items" + predicate + " FOR UPDATE";
                    row = c.ExecuteScalar();
                    if (row == null || row == DBNull.Value)
                        throw new InvalidOperationException("Missing equipped item");
                    if (Convert.ToUInt16(row) != durability)
                    {
                        BindItemParameter(c, "@dura", durability);
                        c.CommandText = "UPDATE Items SET Dura=@dura" + predicate;
                        if (c.ExecuteNonQuery() != 1) throw new InvalidOperationException("Durability write conflict");
                        c.CommandText = "SELECT COUNT(*) FROM Items" + predicate + " AND Dura=@dura";
                        if (Convert.ToInt64(c.ExecuteScalar()) != 1) throw new InvalidOperationException("Durability readback conflict");
                    }
                }
                if (!owns()) throw new InvalidOperationException("Durability owner changed");
                committing = true;
                tx.Commit();
                return ItemMoveResult.Committed;
            }
            catch (Exception error)
            {
                Console.WriteLine("ITEM_DURA_WRITE_FAIL " + error.GetType().Name);
                if (tx == null) return ItemMoveResult.Rejected;
                try { tx.Rollback(); }
                catch (Exception) { return ItemMoveResult.Indeterminate; }
                return committing ? ItemMoveResult.Indeterminate : ItemMoveResult.Rejected;
            }
            finally
            {
                if (tx != null) try { tx.Dispose(); }
                catch (Exception error) { Console.WriteLine("ITEM_DURA_DISPOSE_FAIL " + error.GetType().Name); }
            }
        }



}
namespace MySqlHandler{static class Connections{public static object Argument="fixture";}}
namespace MySql.Data.MySqlClient{
 class MySqlConnectionStringBuilder{public MySqlConnectionStringBuilder(string s){}public uint ConnectionTimeout;public string ConnectionString="fixture";}
 class MySqlConnection:FakeConnection{
 public static FakeConnection Next;
 public MySqlConnection(string s){Rows=Next.Rows;Engine=Next.Engine;OwnerExists=Next.OwnerExists;FailCommit=Next.FailCommit;FailRollback=Next.FailRollback;FailWriteAt=Next.FailWriteAt;ReadbackFail=Next.ReadbackFail;}
 public override void Dispose(){Next.Rows=Rows;Next.Updates=Updates;Next.Commits=Commits;Next.Rollbacks=Rollbacks;Next.OwnerFilters=OwnerFilters;base.Dispose();}
 }
}
class Player{
 public bool Owner=true;public uint UID=9;
 readonly object persistenceGate=new object();int itemPositionUncertain;
 public bool Uncertain{get{return itemPositionUncertain!=0;}}
 bool OwnsSession(){return Owner;}
 public Structures.Equipment Equipment=new Structures.Equipment();
 public Dictionary<uint,Structures.ItemInfo> Inventory=new Dictionary<uint,Structures.ItemInfo>();
 public List<byte[]> Sent=new List<byte[]>();
 public Database.ItemMoveResult Next=Database.ItemMoveResult.Committed;
 public int Calls;
 public bool SaveDura(){return SaveOwnedNativeWeaponDurability();}
 public void Send(byte[] b){Sent.Add((byte[])b.Clone());}
 public Database.ItemMoveResult CommitNativeItemPositionPlan(Func<Database.ItemPositionMove[]> plan,Action publish){
  if(!Owner)return Database.ItemMoveResult.Rejected;var m=plan();if(m==null)return Database.ItemMoveResult.Rejected;
  Calls++;if(Next==Database.ItemMoveResult.Committed){if(Sent.Count!=0)throw new Exception("premature send");publish();}
  return Next;
 }
         private bool SaveOwnedNativeWeaponDurability()
        {
            lock (persistenceGate)
            {
                var item = Equipment.WeaponL;
                if (item == null) return true;
                Func<bool> owns = () => OwnsSession() &&
                    System.Threading.Volatile.Read(ref itemPositionUncertain) == 0 &&
                    item.Location == (ushort)ItemLocation.WeaponL &&
                    object.ReferenceEquals(Equipment.WeaponL, item);
                if (!owns()) return false;
                Database.ItemMoveResult result;
                try
                {
                    var cs = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder((string)MySqlHandler.Connections.Argument);
                    cs.ConnectionTimeout = 5;
                    using (var c = new MySql.Data.MySqlClient.MySqlConnection(cs.ConnectionString))
                        result = Database.ExecuteOwnedDurabilityWrite(c, UID, item.UniqueID,
                            item.Location, item.CurrentDura, owns);
                }
                catch (Exception) { result = Database.ItemMoveResult.Indeterminate; }
                if (result == Database.ItemMoveResult.Indeterminate)
                    System.Threading.Interlocked.Exchange(ref itemPositionUncertain, 1);
                return result == Database.ItemMoveResult.Committed;
            }
        }



}
static class Structures{
 public class Equipment{public ItemInfo WeaponL;}
 public class ItemInfo{public uint UniqueID,StaticID=100;public ushort Location,Amount=7,CurrentDura=21,MaximumDura=42;}
 public class Warehouse{
 public Player Owner;public const byte MaxSize=60;
 Dictionary<uint,Dictionary<uint,ItemInfo>> mItems=new Dictionary<uint,Dictionary<uint,ItemInfo>>();
 public Warehouse(Player p){Owner=p;}
 public static ushort WhToPos(uint n){return n==8?(ushort)5000:(ushort)0;}
 public ItemInfo Get(uint uid){ItemInfo i;return mItems.ContainsKey(8)&&mItems[8].TryGetValue(uid,out i)?i:null;}
 public void Load(ItemInfo i){if(!mItems.ContainsKey(8))mItems.Add(8,new Dictionary<uint,ItemInfo>());mItems[8].Add(i.UniqueID,i);}
             internal Database.ItemMoveResult MoveNative(uint npc, uint uid, bool deposit)
            {
                if (uid == 0 || WhToPos(npc) == 0) return Database.ItemMoveResult.Rejected;
                ItemInfo item = null;
                Dictionary<uint, ItemInfo> stored = null;
                ushort position = WhToPos(npc);
                byte[] ack = null;
                byte[] inventoryReply = null;
                var result = Owner.CommitNativeItemPositionPlan(() =>
                {
                    mItems.TryGetValue(npc, out stored);
                    if (deposit)
                    {
                        if (!Owner.Inventory.TryGetValue(uid, out item) || item == null ||
                            item.UniqueID != uid || item.Location != 0 ||
                            (stored != null && (stored.Count >= MaxSize || stored.ContainsKey(uid))))
                            return null;
                    }
                    else
                    {
                        if (stored == null || !stored.TryGetValue(uid, out item) || item == null ||
                            item.UniqueID != uid || item.Location != position ||
                            Owner.Inventory.Count >= 40 || Owner.Inventory.ContainsKey(uid))
                            return null;
                    }
                    var legacyItem = (byte[])Packet.ItemInfoPacket.Create(item, 1);
                    ack = Packet.Items.Warehouse.EncodeNativeMutationAck(npc, uid, deposit, deposit ? legacyItem : null);
                    if (ack == null) return null;
                    if (deposit)
                        inventoryReply = (byte[])new Packet.ItemPacket { Action = Core.Enum.ItemAction.Remove, Id = uid };
                    else
                    {
                        // Only the outbound copy gets the inventory position.
                        inventoryReply = legacyItem;
                        inventoryReply[18] = inventoryReply[19] = 0;
                        if (Packet.ItemInfoPacket.EncodeNativeItem(inventoryReply) == null) return null;
                    }
                    return new[] { new Database.ItemPositionMove(uid,
                        deposit ? (ushort)0 : position, deposit ? position : (ushort)0) };
                }, () =>
                {
                    // No network sends or queued SQL within publication.
                    if (deposit)
                    {
                        if (!Owner.Inventory.Remove(uid)) throw new InvalidOperationException("Inventory changed");
                        if (stored == null)
                        {
                            stored = new Dictionary<uint, ItemInfo>();
                            mItems.Add(npc, stored);
                        }
                        item.Location = position;
                        stored.Add(uid, item);
                    }
                    else
                    {
                        if (!stored.Remove(uid)) throw new InvalidOperationException("Warehouse changed");
                        item.Location = 0;
                        Owner.Inventory.Add(uid, item);
                    }
                });
                if (result == Database.ItemMoveResult.Committed)
                {
                    // Exact mutation acknowledgment, not a repeated full warehouse list.
                    Owner.Send(ack);
                    Owner.Send(inventoryReply);
                }
                return result;
            }



 }
}
namespace Packet{
 class ItemPacket{public Core.Enum.ItemAction Action;public uint Id;public static explicit operator byte[](ItemPacket p){var b=new byte[92];Buffer.BlockCopy(BitConverter.GetBytes(p.Id),0,b,4,4);return b;}}
 class ItemInfoPacket{
 public static byte[] Create(Structures.ItemInfo i,ushort mode){
 var b=new byte[76];Put(b,0,(ushort)68);Put(b,2,(ushort)1008);Put(b,4,i.UniqueID);Put(b,8,i.StaticID);Put(b,12,i.CurrentDura);Put(b,14,i.MaximumDura);Put(b,16,mode);Put(b,18,i.Location);Put(b,64,i.Amount);return b;}
 static void Put(byte[] b,int p,ushort v){Buffer.BlockCopy(BitConverter.GetBytes(v),0,b,p,2);}
 static void Put(byte[] b,int p,uint v){Buffer.BlockCopy(BitConverter.GetBytes(v),0,b,p,4);}
 public static byte[] EncodeNativeItem(byte[] b){return b[18]==0&&b[19]==0?new byte[80]:null;}
 }
}
namespace Packet.Items{
 static class Warehouse{const byte AddItem=1,RemoveItem=2;
         internal static byte[] EncodeNativeList(uint npc, IList<byte[]> items)
        {
            if (npc == 0 || items == null || items.Count > 10) return null;
            int body = 24 + Math.Max(1, items.Count) * 56;
            var frame = new byte[body + 8];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)body), 0, frame, 0, 2);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)1102), 0, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(npc), 0, frame, 4, 4);
            frame[9] = 10;
            Buffer.BlockCopy(BitConverter.GetBytes(60u), 0, frame, 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)items.Count), 0, frame, 20, 2);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || item.Length != 76 ||
                    BitConverter.ToUInt16(item, 0) != 68 || BitConverter.ToUInt16(item, 2) != 1008 ||
                    BitConverter.ToUInt32(item, 4) == 0 || BitConverter.ToUInt32(item, 8) == 0 ||
                    BitConverter.ToUInt32(item, 40) > ushort.MaxValue) return null;
                int pos = 24 + i * 56;
                Buffer.BlockCopy(item, 4, frame, pos, 8);
                Buffer.BlockCopy(item, 17, frame, pos + 8, 1);
                Buffer.BlockCopy(item, 24, frame, pos + 9, 2);
                Buffer.BlockCopy(item, 28, frame, pos + 12, 4);
                Buffer.BlockCopy(item, 33, frame, pos + 17, 4);
                Buffer.BlockCopy(item, 40, frame, pos + 22, 2);
                Buffer.BlockCopy(item, 44, frame, pos + 24, 3);
                frame[pos + 27] = item[48];
                Buffer.BlockCopy(item, 20, frame, pos + 28, 4);
                Buffer.BlockCopy(item, 52, frame, pos + 32, 12);
                Buffer.BlockCopy(item, 64, frame, pos + 48, 2);
                Buffer.BlockCopy(item, 12, frame, pos + 50, 4);
            }
            return frame;
        }


        internal static byte[] EncodeNativeMutationAck(uint npc, uint uid, bool deposit, byte[] legacyItem)
        {
            if (npc == 0 || uid == 0) return null;
            byte[] frame;
            if (deposit)
            {
                if (legacyItem == null || legacyItem.Length != 76 ||
                    BitConverter.ToUInt32(legacyItem, 4) != uid) return null;
                frame = EncodeNativeList(npc, new[] { legacyItem });
            }
            else
            {
                if (legacyItem != null) return null;
                frame = EncodeNativeList(npc, new byte[0][]);
            }
            if (frame == null) return null;
            frame[8] = deposit ? AddItem : RemoveItem;
            Buffer.BlockCopy(BitConverter.GetBytes(uid), 0, frame, 16, 4);
            return frame;
        }



 }
}
class FakeConnection : IDbConnection {
 public Dictionary<uint,ushort> Rows=new Dictionary<uint,ushort>();
 public Dictionary<uint,ushort> Work;
 public bool Engine=true,OwnerExists=true,FailCommit,FailRollback,ReadbackFail;
 public int FailWriteAt,Updates,Commits,Rollbacks,Opens;
 public uint ExpectedOwner=9;
 public bool OwnerFilters=true,Serializable;
 public string ConnectionString{get;set;} public int ConnectionTimeout{get{return 0;}}
 public string Database{get{return "fixture";}} public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;Opens++;}
 public void Close(){State=ConnectionState.Closed;}
 public virtual void Dispose(){Close();}
 public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Unspecified);}
 public IDbTransaction BeginTransaction(IsolationLevel level){Serializable=level==IsolationLevel.Serializable;Work=new Dictionary<uint,ushort>(Rows);return new Tx(this);}
 class Tx:IDbTransaction{
  FakeConnection c;public Tx(FakeConnection c){this.c=c;}
  public IDbConnection Connection{get{return c;}} public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
  public void Commit(){c.Commits++;if(c.FailCommit)throw new Exception("fixture commit");c.Rows=new Dictionary<uint,ushort>(c.Work);}
  public void Rollback(){c.Rollbacks++;if(c.FailRollback)throw new Exception("fixture rollback");c.Work=null;}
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
 c.OwnerFilters &= CommandText.Contains("Owner=@owner AND UID=@uid AND Position=@position");
 if(U("@position")!=5||!c.Work.ContainsKey(U("@uid")))return null;
 if(CommandText.StartsWith("SELECT Dura FROM Items"))return c.Work[U("@uid")];
 if(CommandText.StartsWith("SELECT COUNT(*) FROM Items"))return !c.ReadbackFail&&c.Work[U("@uid")]==U("@dura")?1:0;
 throw new Exception("unexpected scalar");
}
public int ExecuteNonQuery(){
 CheckOwner();c.OwnerFilters &= CommandText=="UPDATE Items SET Dura=@dura WHERE Owner=@owner AND UID=@uid AND Position=@position";
 c.Updates++;if(c.FailWriteAt==c.Updates||U("@position")!=5||!c.Work.ContainsKey(U("@uid")))return 0;
 c.Work[U("@uid")]=(ushort)U("@dura");return 1;
}
public IDataReader ExecuteReader(){CheckOwner();var t=new DataTable();t.Columns.Add("UID",typeof(uint));t.Columns.Add("Position",typeof(ushort));foreach(var row in c.Work)t.Rows.Add(row.Key,row.Value);return t.CreateDataReader();}
  public IDataReader ExecuteReader(CommandBehavior b){return ExecuteReader();}
  public void Prepare(){}public void Cancel(){}public void Dispose(){inner.Dispose();}
 }
}

class Fixture{
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static Structures.ItemInfo I(uint uid,ushort pos=0){return new Structures.ItemInfo{UniqueID=uid,Location=pos};}
 static FakeConnection F(){var f=new FakeConnection();f.Rows[1]=40;return f;}
 static Database.ItemMoveResult D(FakeConnection f,uint uid=1,ushort pos=5,ushort dura=21){return Database.ExecuteOwnedDurabilityWrite(f,9,uid,pos,dura,()=>true);}
 static void Main(){
 var f=F();Check(D(f)==Database.ItemMoveResult.Committed&&f.Rows[1]==21&&f.Updates==1&&f.OwnerFilters&&f.Serializable,"owned durability");
 f=F();Check(D(f,1,5,40)==Database.ItemMoveResult.Committed&&f.Updates==0,"same value");
 f=F();Check(D(f,2)==Database.ItemMoveResult.Rejected&&f.Updates==0&&f.Rollbacks==1,"foreign UID");
 f=F();Check(D(f,1,4)==Database.ItemMoveResult.Rejected&&f.Updates==0,"wrong position");
 f=F();Check(D(f,1,0)==Database.ItemMoveResult.Rejected&&f.Opens==0,"not equipped");
 f=F();f.Engine=false;Check(D(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"engine");
 f=F();f.OwnerExists=false;Check(D(f)==Database.ItemMoveResult.Rejected&&f.Updates==0,"owner");
 f=F();f.FailWriteAt=1;Check(D(f)==Database.ItemMoveResult.Rejected&&f.Rows[1]==40,"write rollback");
 f=F();f.ReadbackFail=true;Check(D(f)==Database.ItemMoveResult.Rejected&&f.Rows[1]==40,"readback rollback");
 f=F();f.FailCommit=true;Check(D(f)==Database.ItemMoveResult.Indeterminate,"commit unknown");
 f=F();f.FailWriteAt=1;f.FailRollback=true;Check(D(f)==Database.ItemMoveResult.Indeterminate,"rollback unknown");
 f=F();Check(Database.ExecuteOwnedDurabilityWrite(f,9,1,5,21,()=>false)==Database.ItemMoveResult.Rejected&&f.Opens==0,"stale");
 f=F();int calls=0;Check(Database.ExecuteOwnedDurabilityWrite(f,9,1,5,21,()=>++calls<3)==Database.ItemMoveResult.Rejected&&f.Rows[1]==40,"owner loss");
 var p=new Player();p.Equipment.WeaponL=I(1,5);f=F();MySql.Data.MySqlClient.MySqlConnection.Next=f;
 Check(p.SaveDura()&&f.Rows[1]==21,"cleanup writer");
 p.Owner=false;Check(!p.SaveDura(),"cleanup stale");p.Owner=true;
 p.Equipment.WeaponL.Location=4;Check(!p.SaveDura(),"wrong slot");p.Equipment.WeaponL.Location=5;
 f=F();f.FailCommit=true;MySql.Data.MySqlClient.MySqlConnection.Next=f;Check(!p.SaveDura()&&p.Uncertain,"cleanup quarantine");Check(!p.SaveDura(),"cleanup no retry");
 var item=I(123);var legacy=Packet.ItemInfoPacket.Create(item,1);var ack=Packet.Items.Warehouse.EncodeNativeMutationAck(8,123,true,legacy);
 Check(ack.Length==88&&BitConverter.ToUInt16(ack,0)==80&&BitConverter.ToUInt16(ack,2)==1102,"ack header");
 Check(ack[8]==1&&ack[9]==10&&BitConverter.ToUInt32(ack,16)==123&&BitConverter.ToUInt16(ack,20)==1&&BitConverter.ToUInt32(ack,24)==123,"deposit ack");
 Check(BitConverter.ToUInt16(ack,72)==7&&BitConverter.ToUInt16(ack,74)==21&&BitConverter.ToUInt16(ack,76)==42,"deposit record");
 ack=Packet.Items.Warehouse.EncodeNativeMutationAck(8,123,false,null);
 Check(ack.Length==88&&ack[8]==2&&BitConverter.ToUInt32(ack,16)==123&&BitConverter.ToUInt16(ack,20)==0,"withdraw ack");
 Check(Packet.Items.Warehouse.EncodeNativeMutationAck(8,124,true,legacy)==null,"wrong item");
 Check(Packet.Items.Warehouse.EncodeNativeMutationAck(8,123,false,legacy)==null,"withdraw record rejected");
 Check(Packet.Items.Warehouse.EncodeNativeMutationAck(0,123,false,null)==null,"wrong NPC");
 p=new Player();var wh=new Structures.Warehouse(p);p.Inventory.Add(123,item);
 p.Next=Database.ItemMoveResult.Rejected;Check(wh.MoveNative(8,123,true)==Database.ItemMoveResult.Rejected&&p.Sent.Count==0&&p.Inventory.ContainsKey(123),"no rejected acknowledgment");
 p.Next=Database.ItemMoveResult.Committed;Check(wh.MoveNative(8,123,true)==Database.ItemMoveResult.Committed&&p.Sent.Count==2&&p.Sent[0][8]==1&&wh.Get(123)==item&&!p.Inventory.ContainsKey(123),"deposit after commit");
 p.Sent.Clear();Check(wh.MoveNative(8,123,false)==Database.ItemMoveResult.Committed&&p.Sent.Count==2&&p.Sent[0][8]==2&&p.Sent[1][18]==0&&p.Inventory[123].Location==0&&wh.Get(123)==null,"withdraw after commit");
 p.Sent.Clear();p.Next=Database.ItemMoveResult.Indeterminate;Check(wh.MoveNative(8,123,true)==Database.ItemMoveResult.Indeterminate&&p.Sent.Count==0&&p.Inventory.ContainsKey(123),"no uncertain acknowledgment");
 Console.WriteLine("WAREHOUSE_ACK_DURA_FIXTURE_PASS "+n);
 }
}
