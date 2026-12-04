using System;
using System.Data;
using System.Data.SqlClient;
using System.IO;
class Player {
 public uint UID=9,MaxLife=500,MaxMana=20; public string Name="Fixture"; public byte Profession=10,Level=5; public ushort Strength=1,Vitality=2,Agility=3,Spirit=4,Body=1003,Face=1,Hair=430;
}
static class Structures {
 public class ItemInfo {
  public uint UniqueID=100,StaticID=132006,SocketProgress,Composition;
  public ushort Location=3,Amount,CurrentDura=500,MaximumDura=500;
  public byte Plus,Bless,Gem1,Gem2,Enchant,Color=3;
  public bool Free,Locked,Suspicious;
 }
}
static class Database {
 internal class ItemAttributeChange {}
internal enum ItemMoveResult { Rejected, Committed, Indeterminate }
internal static bool CharacterDeletionQualified { get { return false; } }
private static void BindItemParameter(System.Data.IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value;
            command.Parameters.Add(parameter);
        }
private static void LockNoviceAccount(System.Data.IDbCommand c, uint owner, int required)
        {
            c.Parameters.Clear();
            BindItemParameter(c,"@owner",owner);
            c.CommandText="SELECT NovicePackClaimed FROM Accounts WHERE UID=@owner FOR UPDATE";
            var state=c.ExecuteScalar();
            if(state==null || state==DBNull.Value || Convert.ToInt32(state)!=required)
                throw new InvalidOperationException("Account novice eligibility not established");
        }
private static void WriteNoviceAccountClaim(System.Data.IDbCommand c, uint owner)
        {
            c.Parameters.Clear();
            BindItemParameter(c,"@owner",owner);
            c.CommandText="UPDATE Accounts SET NovicePackClaimed=1 WHERE UID=@owner AND NovicePackClaimed=0";
            if(c.ExecuteNonQuery()!=1)throw new InvalidOperationException("Account novice claim conflict");
            LockNoviceAccount(c,owner,1);
        }
internal static object NewCharacterClaimMarker(object accountState)
        {
            // A previously claimed or unknown account never receives an eligible new character.
            return accountState!=null && accountState!=DBNull.Value && Convert.ToInt32(accountState)==0
                ? (object)0 : DBNull.Value;
        }
internal sealed class InventoryWrite
        {
            internal readonly Structures.ItemInfo Item;
            internal readonly ushort Expected;
            internal readonly ushort? Next;
            internal readonly bool Insert;
            internal readonly ItemAttributeChange Attributes;
            internal readonly ushort Position;
            internal readonly bool RequireUnrestricted;
            internal InventoryWrite(Structures.ItemInfo item, ushort expected, ushort? next, bool insert = false,
                ItemAttributeChange attributes = null, ushort position = 0, bool requireUnrestricted = false)
            { Item = item; Expected = expected; Next = next; Insert = insert; Attributes = attributes;
              Position = position; RequireUnrestricted = requireUnrestricted; }
        }
private static void BindInventoryInsert(System.Data.IDbCommand c, uint owner, InventoryWrite w)
        {
            var i = w.Item;
            object[] values = { i.UniqueID, owner, i.StaticID, w.Position, i.Plus, i.SocketProgress,
                i.Composition, i.Bless, i.Gem1, i.Gem2, i.Enchant, i.Free ? 1 : 0,
                w.Next.Value, i.Color, i.CurrentDura, i.MaximumDura, i.Locked ? 1 : 0, i.Suspicious ? 1 : 0 };
            c.CommandText = "INSERT INTO Items (UID,Owner,ID,Position,Plus,SocketProgress,Progress,Minus,Soc1,Soc2,Enchant,Free,Amount,Color,Dura,MaxDura,Locked,Suspicious) VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15,@p16,@p17)";
            for (int j = 0; j < values.Length; j++) BindItemParameter(c, "@p" + j, values[j]);
        }
internal static ItemMoveResult ExecuteCharacterCreation(System.Data.IDbConnection connection, Player player,
            Structures.ItemInfo coat, Func<bool> owns)
        {
            if(connection==null || player==null || player.UID==0 || coat==null || coat.UniqueID==0 ||
                coat.StaticID!=132006 || coat.Location!=3 || owns==null || !owns())return ItemMoveResult.Rejected;
            uint owner=player.UID;
            System.Data.IDbTransaction tx=null;
            bool committing=false;
            try
            {
                if(connection.State!=System.Data.ConnectionState.Open)connection.Open();
                using(var c=connection.CreateCommand())
                {
                    c.CommandTimeout=5;
                    c.CommandText="SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('accounts','characters','items') AND ENGINE='InnoDB'";
                    if(Convert.ToInt64(c.ExecuteScalar())!=3)return ItemMoveResult.Rejected;
                    c.CommandText="SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('accounts','characters') AND LOWER(COLUMN_NAME)='novicepackclaimed'";
                    long markerCount=Convert.ToInt64(c.ExecuteScalar());
                    if(markerCount!=0 && markerCount!=2)return ItemMoveResult.Rejected;
                    tx=connection.BeginTransaction(System.Data.IsolationLevel.Serializable);
                    c.Transaction=tx;
                    BindItemParameter(c,"@owner",owner);
                    c.CommandText="SELECT UID FROM Accounts WHERE UID=@owner FOR UPDATE";
                    var account=c.ExecuteScalar();
                    if(account==null || account==DBNull.Value || Convert.ToUInt32(account)!=owner)throw new InvalidOperationException("Missing account");
                    object marker=DBNull.Value;
                    if(markerCount==2)
                    {
                        c.CommandText="SELECT NovicePackClaimed FROM Accounts WHERE UID=@owner FOR UPDATE";
                        marker=NewCharacterClaimMarker(c.ExecuteScalar());
                    }
                    c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner";
                    if(Convert.ToInt64(c.ExecuteScalar())!=0)throw new InvalidOperationException("Character exists");
                    c.CommandText="SELECT COUNT(*) FROM Items WHERE Owner=@owner";
                    if(Convert.ToInt64(c.ExecuteScalar())!=0)throw new InvalidOperationException("Orphaned inventory");
                    BindItemParameter(c,"@name",player.Name);
                    c.CommandText="SELECT COUNT(*) FROM Characters WHERE Name=@name";
                    if(Convert.ToInt64(c.ExecuteScalar())!=0)throw new InvalidOperationException("Name exists");
                    object[] v={owner,player.Name,"None",player.Profession,player.Level,player.Strength,player.Vitality,
                        player.Agility,player.Spirit,player.MaxLife,player.MaxMana,player.Body,player.Face,0,player.Hair,DateTime.Now.AddMinutes(30).ToString()};
                    c.Parameters.Clear();
                    for(int i=0;i<v.Length;i++)BindItemParameter(c,"@p"+i,v[i]);
                    if(markerCount==2)BindItemParameter(c,"@marker",marker);
                    c.CommandText="INSERT INTO Characters (UID,Name,Spouse,Profession1,Level,Strength,Vitality,Agility,Spirit,Health,Mana,Mesh,Avatar,Reborns,Hair,ExpTimeExpires"+
                        (markerCount==2?",NovicePackClaimed":"")+") VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10,@p11,@p12,@p13,@p14,@p15"+(markerCount==2?",@marker":"")+")";
                    if(c.ExecuteNonQuery()!=1)throw new InvalidOperationException("Character insert failed");
                    c.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@p0 AND Name=@p1 AND Profession1=@p3 AND Level=@p4"+
                        (markerCount==2?(marker==DBNull.Value?" AND NovicePackClaimed IS NULL":" AND NovicePackClaimed=0"):"");
                    if(Convert.ToInt64(c.ExecuteScalar())!=1)throw new InvalidOperationException("Character readback failed");
                    c.Parameters.Clear();
                    BindInventoryInsert(c,owner,new InventoryWrite(coat,0,coat.Amount,true,null,3));
                    if(c.ExecuteNonQuery()!=1)throw new InvalidOperationException("Starter coat insert failed");
                    c.CommandText="SELECT COUNT(*) FROM Items WHERE UID=@p0 AND Owner=@p1 AND ID=@p2 AND Position=@p3 AND Plus=@p4 AND SocketProgress=@p5 AND Progress=@p6 AND Minus=@p7 AND Soc1=@p8 AND Soc2=@p9 AND Enchant=@p10 AND Free=@p11 AND Amount=@p12 AND Color=@p13 AND Dura=@p14 AND MaxDura=@p15 AND Locked=@p16 AND Suspicious=@p17";
                    if(Convert.ToInt64(c.ExecuteScalar())!=1)throw new InvalidOperationException("Starter coat readback failed");
                }
                if(!owns())throw new InvalidOperationException("Creation admission changed");
                committing=true;tx.Commit();return ItemMoveResult.Committed;
            }
            catch(Exception e)
            {
                Console.WriteLine("CHARACTER_CREATION_FAIL "+e.GetType().Name);
                if(tx==null)return ItemMoveResult.Rejected;
                try{tx.Rollback();}catch(Exception){return ItemMoveResult.Indeterminate;}
                return committing?ItemMoveResult.Indeterminate:ItemMoveResult.Rejected;
            }
            finally{if(tx!=null)try{tx.Dispose();}catch(Exception e){Console.WriteLine("CHARACTER_CREATION_DISPOSE_FAIL "+e.GetType().Name);}}
        }
 internal static void LockAccount(IDbCommand c,uint uid,int state){LockNoviceAccount(c,uid,state);}
 internal static void ClaimAccount(IDbCommand c,uint uid){WriteNoviceAccountClaim(c,uid);}
}
class Fake : IDbConnection {
 public int Engines=3,Markers=2,Commits,Rollbacks,Writes,FailWriteAt,ReadbackFailAt;
 public bool AccountExists=true,Character,Item,Orphan,NameTaken,FailCommit,FailRollback,Serializable,AccountWriteConflict;
 public object AccountMarker=0,CharacterMarker=DBNull.Value;
 public bool WorkChar,WorkItem;public object WorkAccount,WorkMarker;
 public string ConnectionString{get;set;} public int ConnectionTimeout{get{return 0;}}
 public string Database{get{return "fixture";}} public ConnectionState State{get;private set;}
 public void Open(){State=ConnectionState.Open;}public void Close(){State=ConnectionState.Closed;}public void Dispose(){Close();}
 public void ChangeDatabase(string s){throw new NotSupportedException();}
 public IDbCommand CreateCommand(){return new Cmd(this);}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Unspecified);}
 public IDbTransaction BeginTransaction(IsolationLevel iso){Serializable=iso==IsolationLevel.Serializable;WorkChar=Character;WorkItem=Item;WorkMarker=CharacterMarker;WorkAccount=AccountMarker;return new Tx(this);}
 class Tx:IDbTransaction{
  Fake f; public Tx(Fake f){this.f=f;} public IDbConnection Connection{get{return f;}}public IsolationLevel IsolationLevel{get{return IsolationLevel.Serializable;}}
  public void Commit(){f.Commits++;if(f.FailCommit)throw new Exception();f.Character=f.WorkChar;f.Item=f.WorkItem;f.CharacterMarker=f.WorkMarker;f.AccountMarker=f.WorkAccount;}
  public void Rollback(){f.Rollbacks++;if(f.FailRollback)throw new Exception();}public void Dispose(){}
 }
 class Cmd:IDbCommand{
  Fake f;SqlCommand inner=new SqlCommand();public Cmd(Fake f){this.f=f;}
  public string CommandText{get;set;}public int CommandTimeout{get;set;}public CommandType CommandType{get;set;}public IDbConnection Connection{get;set;}public IDbTransaction Transaction{get;set;}public UpdateRowSource UpdatedRowSource{get;set;}
  public IDataParameterCollection Parameters{get{return inner.Parameters;}}public IDbDataParameter CreateParameter(){return new SqlParameter();}
  object V(string n){return ((IDataParameter)Parameters[n]).Value;}
  int U(string n){return Convert.ToInt32(V(n));}
  void Owner(string n){if(Transaction==null||U(n)!=9)throw new Exception("owner");}
  public object ExecuteScalar(){
   string q=CommandText;
   if(q.Contains("information_schema.TABLES"))return f.Engines;
   if(q.Contains("information_schema.COLUMNS"))return f.Markers;
   if(q.StartsWith("SELECT UID FROM Accounts")){Owner("@owner");return f.AccountExists?(object)9:null;}
   if(q.StartsWith("SELECT NovicePackClaimed FROM Accounts")){Owner("@owner");return f.AccountExists?f.WorkAccount:null;}
   if(q=="SELECT COUNT(*) FROM Characters WHERE UID=@owner"){Owner("@owner");return f.WorkChar?1:0;}
   if(q=="SELECT COUNT(*) FROM Items WHERE Owner=@owner"){Owner("@owner");return f.Orphan||f.WorkItem?1:0;}
   if(q=="SELECT COUNT(*) FROM Characters WHERE Name=@name")return f.NameTaken?1:0;
   if(q.StartsWith("SELECT COUNT(*) FROM Characters WHERE UID=@p0")){Owner("@p0");return f.WorkChar&&f.ReadbackFailAt!=1?1:0;}
   if(q.StartsWith("SELECT COUNT(*) FROM Items WHERE UID=@p0")){Owner("@p1");return f.WorkItem&&U("@p2")==132006&&U("@p3")==3&&f.ReadbackFailAt!=2?1:0;}
   throw new Exception("Unexpected scalar "+q);
  }
  public int ExecuteNonQuery(){
   f.Writes++;if(f.FailWriteAt==f.Writes)return 0;
   if(CommandText.StartsWith("INSERT INTO Characters")){Owner("@p0");f.WorkChar=true;f.WorkMarker=Parameters.Contains("@marker")?V("@marker"):DBNull.Value;return 1;}
   if(CommandText.StartsWith("INSERT INTO Items")){Owner("@p1");if(U("@p3")!=3||U("@p2")!=132006)throw new Exception("coat");f.WorkItem=true;return 1;}
   if(CommandText.StartsWith("UPDATE Accounts SET NovicePackClaimed=1")){Owner("@owner");if(f.AccountWriteConflict||!Equals(f.WorkAccount,0))return 0;f.WorkAccount=1;return 1;}
   throw new Exception("Unexpected write");
  }
  public IDataReader ExecuteReader(){throw new NotSupportedException();}public IDataReader ExecuteReader(CommandBehavior b){throw new NotSupportedException();}
  public void Cancel(){}public void Prepare(){}public void Dispose(){inner.Dispose();}
 }
}
static class Fixture {
 static int n;
 static void Check(bool ok,string s){if(!ok)throw new Exception(s);n++;Console.WriteLine("PASS "+s);}
 static Database.ItemMoveResult Create(Fake f,Func<bool> owns=null){return Database.ExecuteCharacterCreation(f,new Player(),new Structures.ItemInfo(),owns??(()=>true));}
 static void Reject(Fake f,string label){Check(Create(f)==Database.ItemMoveResult.Rejected&&!f.Character&&!f.Item&&f.Commits==0,label);}
 static void Throws(Action a,string label){bool denied=false;try{a();}catch(InvalidOperationException){denied=true;}Check(denied,label);}
 static void Main(){
  var f=new Fake();Check(Create(f)==Database.ItemMoveResult.Committed&&f.Character&&f.Item&&f.Commits==1&&f.Serializable&&Equals(f.CharacterMarker,0),"fresh account atomic character plus original equipped coat");
  Check(Equals(f.AccountMarker,0),"creation does not consume or reset account claim");
  f=new Fake{AccountMarker=1};Check(Create(f)==Database.ItemMoveResult.Committed&&f.CharacterMarker==DBNull.Value&&Equals(f.AccountMarker,1),"recreated claimed account denied new chain");
  f=new Fake{AccountMarker=DBNull.Value};Check(Create(f)==Database.ItemMoveResult.Committed&&f.CharacterMarker==DBNull.Value,"historical unknown account remains unknown");
  f=new Fake{Markers=0};Check(Create(f)==Database.ItemMoveResult.Committed&&f.CharacterMarker==DBNull.Value,"pre-migration creation still atomic");
  Reject(new Fake{Markers=1},"half-installed marker schema rejected");
  Reject(new Fake{Engines=2},"nontransactional engine rejected");
  Reject(new Fake{AccountExists=false},"missing authenticated account rejected");
  Reject(new Fake{Orphan=true},"orphan inventory rejected");
  Reject(new Fake{NameTaken=true},"duplicate name rejected");
  f=new Fake{Character=true};Check(Create(f)==Database.ItemMoveResult.Rejected&&f.Character&&!f.Item&&f.Commits==0,"duplicate UID rejected");
  for(int i=1;i<=2;i++){Reject(new Fake{FailWriteAt=i},"write failure rollback "+i);Reject(new Fake{ReadbackFailAt=i},"readback failure rollback "+i);}
  f=new Fake();int checks=0;Check(Create(f,()=>++checks==1)==Database.ItemMoveResult.Rejected&&!f.Character&&!f.Item&&f.Rollbacks==1,"lost admission rolls back");
  f=new Fake();Check(Create(f,()=>false)==Database.ItemMoveResult.Rejected&&f.Writes==0,"missing admission rejects");
  f=new Fake{FailCommit=true};Check(Create(f)==Database.ItemMoveResult.Indeterminate,"commit uncertainty never success");
  f=new Fake{FailWriteAt=2,FailRollback=true};Check(Create(f)==Database.ItemMoveResult.Indeterminate,"rollback uncertainty never success");
  f=new Fake();using(var tx=f.BeginTransaction(IsolationLevel.Serializable))using(var c=f.CreateCommand()){c.Transaction=tx;Database.LockAccount(c,9,0);Database.ClaimAccount(c,9);tx.Commit();}
  Check(Equals(f.AccountMarker,1),"account claim CAS and readback commit");
  using(var tx=f.BeginTransaction(IsolationLevel.Serializable))using(var c=f.CreateCommand()){c.Transaction=tx;Throws(()=>Database.LockAccount(c,9,0),"claimed UID cannot claim again");Database.LockAccount(c,9,1);}
  f=new Fake{AccountMarker=DBNull.Value};using(var tx=f.BeginTransaction(IsolationLevel.Serializable))using(var c=f.CreateCommand()){c.Transaction=tx;Throws(()=>Database.LockAccount(c,9,0),"unknown account denied");}
  f=new Fake{AccountWriteConflict=true};using(var tx=f.BeginTransaction(IsolationLevel.Serializable))using(var c=f.CreateCommand()){c.Transaction=tx;Throws(()=>Database.ClaimAccount(c,9),"CAS conflict denied");}
  Check(!Database.CharacterDeletionQualified,"unqualified destructive deletion fail closed");
  Check(Database.NewCharacterClaimMarker(null)==DBNull.Value&&Database.NewCharacterClaimMarker(2)==DBNull.Value,"missing or invalid account state denied");
  Console.WriteLine("TOTAL="+n);
 }
}