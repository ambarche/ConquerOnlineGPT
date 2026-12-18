from pathlib import Path
import hashlib
root=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
base=root/'T43-TypedInventoryFixture-20261218'
old=(base/'TypedInventoryFixture.Exact.cs').read_text(encoding='utf-8-sig')
cut=old.index('internal static class T43Fixture')
head=old[:cut]
assert head.count('static class Database {')==1
assert head.count('throw new InvalidOperationException("No SQL permitted in T43");')==1
head=head.replace('using System.Linq;','using System.Linq;\nusing System.Data;\nusing System.Collections;')
head=head.replace('internal byte Plus, Gem1, Gem2;','internal byte Plus, Gem1, Gem2, Bless, Enchant, Color;')
head=head.replace('throw new InvalidOperationException("No SQL permitted in T43");',
 'var p=command.CreateParameter();p.ParameterName=name;p.Value=value;command.Parameters.Add(p);')
src=(root/'Combat5517-GuildMagicDef'/'Database.cs').read_text(encoding='utf-8-sig')
marker='internal static ItemMoveResult ExecuteInventoryTransaction'
at=src.index(marker)
start=src.rfind('\n',0,at)+1
opening=src.index('{',at)
level=0
for j in range(opening,len(src)):
    if src[j]=='{':level+=1
    elif src[j]=='}':
        level-=1
        if level==0:break
else:raise RuntimeError('Method unclosed')
method=src[start:j+1]
stub="""
    internal enum ItemMoveResult { Rejected, Committed, Indeterminate }
    internal sealed class Opening { internal int Profession, Level; internal bool Matches(InventoryWrite[] w,int n){return false;} }
    internal sealed class CurrencyWrite { internal bool Valid;internal Opening PackOpening; }
    internal sealed class GroundEscrow { internal uint Uid;internal bool CanClaim(uint uid,long ticks){return false;} }
    internal sealed class PaidNpcService { internal uint GrantType; }
    static bool HasUniqueAccountUid(IDbCommand c){return false;}
    static bool ValidTokenTravel(PaidNpcService s,InventoryWrite[] w){return false;}
    static bool ValidNovicePackTravel(PaidNpcService s,InventoryWrite[] w){return false;}
    static void LockCurrencySnapshot(IDbCommand c,CurrencyWrite w){}
    static void LockNoviceAccount(IDbCommand c,uint owner,int mode){}
    static void LockNovicePackClaim(IDbCommand c){}
    static void BindInventoryInsert(IDbCommand c,uint owner,InventoryWrite w){c.CommandText="INSERT INTO Items (UID) VALUES (@uid)";}
    static void ClaimGroundReceipt(IDbCommand c,GroundEscrow g,uint owner,Structures.ItemInfo i){}
    static void WriteCurrencySnapshot(IDbCommand c,CurrencyWrite w){}
    static void WritePaidNpcService(IDbCommand c,uint owner,PaidNpcService s){}
"""
i=head.rfind('}')
assert i>=0 and head[i+1:].strip()==''
head=head[:i]+stub+'\n'+method+'\n'+head[i:]
fake="""
sealed class FakeParams : ArrayList,IDataParameterCollection {
 public object this[string n] {get {int i=IndexOf(n);return i<0?null:this[i];}set {int i=IndexOf(n);if(i<0)Add(value);else this[i]=value;}}
 public bool Contains(string n){return IndexOf(n)>=0;}
 public int IndexOf(string n){for(int i=0;i<Count;i++)if(((IDbDataParameter)this[i]).ParameterName==n)return i;return -1;}
 public void RemoveAt(string n){int i=IndexOf(n);if(i>=0)RemoveAt(i);}
}
sealed class FakeParam : IDbDataParameter {
 public DbType DbType {get;set;}
 public ParameterDirection Direction {get;set;}
 public bool IsNullable {get{return true;}}
 public string ParameterName {get;set;}
 public string SourceColumn {get;set;}
 public DataRowVersion SourceVersion {get;set;}
 public object Value {get;set;}
 public byte Precision {get;set;}
 public byte Scale {get;set;}
 public int Size {get;set;}
}
sealed class FakeDb : IDbConnection {
 public int Engine=2,Affected=1,Readback=1,Owner=700;
 public bool MissingOwner,RollbackThrows,CommitThrows;
 public int OpenCount,Begins,Rollbacks,Commits;
 public string ConnectionString {get;set;}
 public int ConnectionTimeout {get{return 0;}}
 public string Database {get{return "MEMORY_ONLY";}}
 public ConnectionState State {get;private set;}
 public IDbTransaction BeginTransaction(){return BeginTransaction(IsolationLevel.Serializable);}
 public IDbTransaction BeginTransaction(IsolationLevel level){Begins++;return new FakeTx(this,level);}
 public void ChangeDatabase(string name){throw new InvalidOperationException("No database change");}
 public void Close(){State=ConnectionState.Closed;}
 public IDbCommand CreateCommand(){return new FakeCmd(this);}
 public void Open(){OpenCount++;State=ConnectionState.Open;}
 public void Dispose(){Close();}
}
sealed class FakeTx : IDbTransaction {
 readonly FakeDb db;
 public FakeTx(FakeDb c,IsolationLevel l){db=c;IsolationLevel=l;}
 public IDbConnection Connection {get{return db;}}
 public IsolationLevel IsolationLevel {get;private set;}
 public void Commit(){db.Commits++;if(db.CommitThrows)throw new InvalidOperationException("Simulated commit failure");}
 public void Rollback(){db.Rollbacks++;if(db.RollbackThrows)throw new InvalidOperationException("Simulated rollback failure");}
 public void Dispose(){}
}
sealed class FakeCmd : IDbCommand {
 readonly FakeDb db;
 public FakeCmd(FakeDb c){db=c;Parameters=new FakeParams();}
 public string CommandText {get;set;}
 public int CommandTimeout {get;set;}
 public CommandType CommandType {get;set;}
 public IDbConnection Connection {get{return db;}set{}}
 public IDataParameterCollection Parameters {get;private set;}
 public IDbTransaction Transaction {get;set;}
 public UpdateRowSource UpdatedRowSource {get;set;}
 public void Cancel(){}
 public IDbDataParameter CreateParameter(){return new FakeParam();}
 public int ExecuteNonQuery(){return db.Affected;}
 public IDataReader ExecuteReader(){return new DataTable().CreateDataReader();}
 public IDataReader ExecuteReader(CommandBehavior behavior){return ExecuteReader();}
 public object ExecuteScalar(){
  string sql=CommandText??"";
  if(sql.Contains("information_schema.TABLES"))return db.Engine;
  if(sql.Contains("SELECT UID FROM Characters"))return db.MissingOwner?null:(object)(uint)db.Owner;
  if(sql.Contains("SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid"))return db.Readback;
  return 0;
 }
 public void Prepare(){}
 public void Dispose(){}
}
static class T43B {
 static int passed,failed;
 static void Assert(string n,bool ok){if(ok)passed++;else{failed++;Console.WriteLine("FAIL "+n);}}
 static Database.InventoryWrite Insert(uint id){var i=new Structures.ItemInfo{UniqueID=id,StaticID=100001,Location=0,Amount=1};return new Database.InventoryWrite(i,0,1,true);}
 static Dictionary<uint,ushort> Empty(){return new Dictionary<uint,ushort>();}
 static Database.ItemMoveResult Run(FakeDb db,Dictionary<uint,ushort> snapshot,params Database.InventoryWrite[] writes){
    return Database.ExecuteInventoryTransaction(db,700,snapshot,writes,()=>true);
 }
 static int Main(){
  var a=Insert(100);
  Assert("null_connection",Database.ExecuteInventoryTransaction(null,700,Empty(),new[]{a},()=>true)==Database.ItemMoveResult.Rejected);
  var eng=new FakeDb{Engine=1};Assert("engine_guard",Run(eng,Empty(),a)==Database.ItemMoveResult.Rejected && eng.Begins==0);
  var owner=new FakeDb{MissingOwner=true};Assert("missing_owner_rollback",Run(owner,Empty(),a)==Database.ItemMoveResult.Rejected&&owner.Rollbacks==1&&owner.Commits==0);
  var snapshot=new FakeDb();Assert("missing_snapshot_rollback",Run(snapshot,null,a)==Database.ItemMoveResult.Rejected&&snapshot.Rollbacks==1);
  var duplicate=new FakeDb();Assert("duplicate_uid_rollback",Run(duplicate,Empty(),a,Insert(100))==Database.ItemMoveResult.Rejected&&duplicate.Rollbacks==1);
  var tooMany=new Database.InventoryWrite[41];for(int i=0;i<41;i++)tooMany[i]=Insert((uint)(i+100));
  var capacity=new FakeDb();Assert("capacity_rollback",Run(capacity,Empty(),tooMany)==Database.ItemMoveResult.Rejected&&capacity.Rollbacks==1);
  var conflict=new FakeDb{Affected=0};Assert("write_conflict_rollback",Run(conflict,Empty(),a)==Database.ItemMoveResult.Rejected&&conflict.Rollbacks==1);
  var rollbackFail=new FakeDb{MissingOwner=true,RollbackThrows=true};Assert("rollback_failure_indeterminate",Run(rollbackFail,Empty(),a)==Database.ItemMoveResult.Indeterminate&&rollbackFail.Rollbacks==1);
  var okay=new FakeDb();Assert("successful_fake_commit",Run(okay,Empty(),a)==Database.ItemMoveResult.Committed&&okay.Commits==1&&okay.Rollbacks==0);
  var commitFail=new FakeDb{CommitThrows=true};Assert("commit_failure_indeterminate",Run(commitFail,Empty(),a)==Database.ItemMoveResult.Indeterminate&&commitFail.Commits==1&&commitFail.Rollbacks==1);
  Console.WriteLine("T43B_ASSERTIONS="+passed+"/"+(passed+failed));
  Console.WriteLine("FAKE_CONNECTION_ONLY_NO_SQL_NETWORK");
  return failed==0?0:1;
 }
}
"""
path=base/'T43B.ExactTransaction.cs'
path.write_text(head+'\n'+fake,encoding='utf-8')
print('GENERATED='+str(path))
print('TRANSACTION_SOURCE_SHA256='+hashlib.sha256(method.encode()).hexdigest().upper())
print('ASSERTIONS=10')
