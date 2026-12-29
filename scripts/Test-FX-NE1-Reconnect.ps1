# FX-NE1-QA (docs/FX-NE1-REVIEW.md, 6b769592): an exchange whose database result is unknown. Starts no server, client or database.
# Test doubles only: FxReconnectDb answers the SQL of Database.ExecuteInventoryTransaction from an in-memory bag and can lose the
# commit answer before or after the commit applies. Player objects are built without a session. Nothing reaches MySQL.
# Run with 32-bit PowerShell: C:\Windows\SysWOW64\WindowsPowerShell\v1.0\powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\Test-FX-NE1-Reconnect.ps1
$ErrorActionPreference = 'Stop'
$relayOutput = if ($env:CE_RELAY_STAGE -eq '1') { 'build-next' } else { 'build' }
$game = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\Albetros.Game.exe" | Resolve-Path).Path)
$all = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$failed = 0; $count = 0
function Check([string]$name, [bool]$ok) { $script:count++; if ($ok) { "PASS $name" } else { $script:failed++; "FAIL $name" } }
function New-Raw($type) { [Runtime.Serialization.FormatterServices]::GetUninitializedObject($type) }
function Find-Field($type, [string]$name) { while ($type) { $f = $type.GetField($name, $all); if ($f) { return $f }; $type = $type.BaseType } }
function Set-Field($object, [string]$name, $value) { (Find-Field $object.GetType() $name).SetValue($object, $value) }
function Get-Field($object, [string]$name) { (Find-Field $object.GetType() $name).GetValue($object) }

Add-Type -ReferencedAssemblies 'System.Data', 'System.Xml' -TypeDefinition @"
using System; using System.Collections; using System.Collections.Generic; using System.Data; using System.Linq;
// One character with a bag (UID -> ID, Amount) and silver. Durable is what a reconnect loads; the transaction works on a copy.
public class FxReconnectDb : IDbConnection, IDbTransaction {
    public uint Owner; public Dictionary<uint, uint[]> Durable = new Dictionary<uint, uint[]>(); public uint DurableMoney, DurableCp;
    public Dictionary<uint, uint[]> Work; public uint WorkMoney, WorkCp;
    public int CommitMode; // 0 commits, 1 applies then loses the answer, 2 loses the answer before it applies
    public bool Applied, RolledBack; public int Commits; public List<string> Log = new List<string>();
    public void Seed(uint uid, uint id, uint amount) { Durable[uid] = new uint[] { id, amount }; }
    public int Count(uint id) { return Durable.Values.Count(v => v[0] == id); }
    public string ConnectionString { get; set; } public int ConnectionTimeout { get { return 0; } } public string Database { get { return "fx"; } }
    public ConnectionState State { get { return ConnectionState.Open; } }
    public IDbTransaction BeginTransaction() { return BeginTransaction(IsolationLevel.Serializable); }
    public IDbTransaction BeginTransaction(IsolationLevel l) { Work = Durable.ToDictionary(p => p.Key, p => (uint[])p.Value.Clone()); WorkMoney = DurableMoney; WorkCp = DurableCp; return this; }
    public void ChangeDatabase(string d) {} public void Close() {} public void Open() {} public void Dispose() {}
    public IDbCommand CreateCommand() { return new FxCommand(this); }
    public IDbConnection Connection { get { return this; } } public IsolationLevel IsolationLevel { get { return IsolationLevel.Serializable; } }
    public void Commit() {
        Commits++;
        if (CommitMode != 2) { Durable = Work; DurableMoney = WorkMoney; DurableCp = WorkCp; Applied = true; }
        if (CommitMode != 0) throw new System.IO.IOException("FX double: connection lost while waiting for COMMIT");
    }
    public void Rollback() { RolledBack = true; Work = null; }
}
public class FxParameters : ArrayList, IDataParameterCollection { public bool Contains(string n) { return IndexOf(n) >= 0; }
    public int IndexOf(string n) { for (int i = 0; i < Count; i++) if (((IDataParameter)this[i]).ParameterName == n) return i; return -1; }
    public void RemoveAt(string n) { int i = IndexOf(n); if (i >= 0) RemoveAt(i); } public object this[string n] { get { int i = IndexOf(n); return i < 0 ? null : this[i]; } set {} } }
public class FxParameter : IDbDataParameter { public byte Precision { get; set; } public byte Scale { get; set; } public int Size { get; set; } public DbType DbType { get; set; }
    public ParameterDirection Direction { get; set; } public bool IsNullable { get { return true; } } public string ParameterName { get; set; } public string SourceColumn { get; set; }
    public DataRowVersion SourceVersion { get; set; } public object Value { get; set; } }
public class FxCommand : IDbCommand {
    FxReconnectDb db; FxParameters list = new FxParameters(); public FxCommand(FxReconnectDb d) { db = d; }
    public string CommandText { get; set; } public int CommandTimeout { get; set; } public CommandType CommandType { get; set; } public IDbConnection Connection { get; set; }
    public IDbTransaction Transaction { get; set; } public UpdateRowSource UpdatedRowSource { get; set; } public IDataParameterCollection Parameters { get { return list; } }
    public void Cancel() {} public IDbDataParameter CreateParameter() { return new FxParameter(); } public void Prepare() {} public void Dispose() {}
    uint P(string n) { var p = (IDataParameter)list[n]; if (p == null) throw new NotSupportedException("FX double: missing " + n + " in " + CommandText); return Convert.ToUInt32(p.Value); }
    Dictionary<uint, uint[]> Bag { get { if (db.Work == null) throw new NotSupportedException("FX double: write outside the transaction: " + CommandText); return db.Work; } }
    bool Row(out uint[] row) { return Bag.TryGetValue(P("@uid"), out row) && row[0] == P("@id") && row[1] == P("@expected"); }
    public object ExecuteScalar() {
        string q = CommandText; db.Log.Add(q);
        if (q.Contains("information_schema.TABLES")) return q.Contains("IN ('items','characters')") ? 2L : 1L;
        if (q.Contains("information_schema.COLUMNS")) return 0L;
        if (q == "SELECT UID FROM Characters WHERE UID=@owner FOR UPDATE") return P("@owner") == db.Owner ? (object)db.Owner : null;
        if (q.StartsWith("SELECT COUNT(*) FROM Items WHERE Owner=@owner AND UID=@uid")) {
            uint[] row; bool there = P("@owner") == db.Owner && Bag.TryGetValue(P("@uid"), out row) && (!q.Contains("AND Amount=@next") || row[0] == P("@id") && row[1] == P("@next"));
            return there ? 1L : 0L; }
        if (q == "SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Money=@money AND CP=@cp") return db.WorkMoney == P("@money") && db.WorkCp == P("@cp") ? 1L : 0L;
        throw new NotSupportedException("FX double: scalar " + q);
    }
    public IDataReader ExecuteReader(CommandBehavior b) { return ExecuteReader(); }
    public IDataReader ExecuteReader() {
        string q = CommandText; db.Log.Add(q); var t = new DataTable();
        if (q.StartsWith("SELECT UID,Amount FROM Items WHERE Owner=@owner AND Position=0")) { t.Columns.Add("UID", typeof(uint)); t.Columns.Add("Amount", typeof(uint)); foreach (var p in Bag.OrderBy(p => p.Key)) t.Rows.Add(p.Key, p.Value[1]); }
        else if (q.StartsWith("SELECT Money,CP FROM Characters")) { t.Columns.Add("Money", typeof(uint)); t.Columns.Add("CP", typeof(uint)); t.Rows.Add(db.WorkMoney, db.WorkCp); }
        else throw new NotSupportedException("FX double: reader " + q);
        return t.CreateDataReader();
    }
    public int ExecuteNonQuery() {
        string q = CommandText; db.Log.Add(q); uint[] row;
        if (q.StartsWith("INSERT INTO Items")) { uint uid = P("@p0"); if (P("@p1") != db.Owner || P("@p3") != 0 || Bag.ContainsKey(uid)) return 0; Bag[uid] = new uint[] { P("@p2"), P("@p12") }; return 1; }
        if (q.StartsWith("UPDATE Items SET Amount=@next")) { if (!Row(out row)) return 0; row[1] = P("@next"); return 1; }
        if (q.StartsWith("DELETE FROM Items")) { if (!Row(out row)) return 0; Bag.Remove(P("@uid")); return 1; }
        if (q.StartsWith("UPDATE Characters SET Money=@money,CP=@cp")) { if (db.WorkMoney != P("@oldMoney") || db.WorkCp != P("@oldCp")) return 0; db.WorkMoney = P("@money"); db.WorkCp = P("@cp"); return 1; }
        throw new NotSupportedException("FX double: write " + q);
    }
}
"@

$playerType = $game.GetType('Albetros.Game.Player', $true)
$kernel = $game.GetType('Albetros.Game.Kernel', $true)
$dbType = $game.GetType('Albetros.Game.Database', $true)
$writeType = $game.GetType('Albetros.Game.Database+InventoryWrite', $true)
$currencyType = $game.GetType('Albetros.Game.Database+CurrencyWrite', $true)
$itemType = $game.GetType('Albetros.Game.Structures+ItemInfo', $true)
$typeType = $game.GetType('Albetros.Game.Structures+Itemtype', $true)
$dataField = $itemType.GetField('ItemtypeData', $all)
$bagField = Find-Field $playerType 'Inventory'
$bagType = $bagField.FieldType.Assembly.GetType('Albetros.Core.Util.ThreadSafeDictionary`2', $true).MakeGenericType($bagField.FieldType.GetGenericArguments())
$listType = [Collections.Generic.List`1].MakeGenericType($writeType)
$plan = $playerType.GetMethod('PlanCanyonExchange', $all)
$commit = $playerType.GetMethod('CommitNativeInventoryWrites', $all)
$execute = $dbType.GetMethod('ExecuteInventoryTransaction', $all)
$accepts = $playerType.GetMethod('CanAcceptSessionInput', $all)
$uncertain = Find-Field $playerType 'itemPositionUncertain'
$clients = $kernel.GetField('Clients', $all).GetValue($null)
$types = $kernel.GetField('Itemtypes', $all).GetValue($null)
$kernel.GetField('NextItemUID', $all).SetValue($null, (New-Raw $game.GetType('Albetros.Game.Kernel+NextUid', $true)))
$gems = [uint32[]]@(700001,700011,700021,700031,700041,700051,700061)
$water = [uint32]721258; $stone = [uint32]721259; $task = [uint32]721127
foreach ($id in ($gems + $water + $stone + $task)) {
    if ($types.ContainsKey([uint32]$id)) { [void]$types.Remove([uint32]$id) }
    $t = [Activator]::CreateInstance($typeType)
    foreach ($v in @('Id', [uint32]$id), @('Name', "item$id")) { $typeType.GetField($v[0], $all).SetValue($t, $v[1]) }
    $types.Add([uint32]$id, $t)
}
# No database scope in this process: MySqlHandler.Connections.ConnectionString throws inside the Player's commit, before any
# connection exists, which the Player must treat as an unknown result. The check below proves the throw first.
$handler = [Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot "..\$relayOutput\ClassicEvolution.Native\MySqlHandler.dll" | Resolve-Path).Path)
$noDatabase = $false
try { [void]$handler.GetType('MySqlHandler.Connections', $true).GetProperty('ConnectionString').GetValue($null, $null) }
catch { $noDatabase = $_.Exception.InnerException -is [InvalidOperationException] }

$script:nextUid = 880000; $script:nextOwner = 10000800
function New-Hero([uint32[]]$kinds, [uint32]$money) {
    $h = New-Raw $playerType
    foreach ($name in 'nativeCryptographer', 'persistenceGate') {
        $f = Find-Field $playerType $name
        $f.SetValue($h, $(if ($f.FieldType -eq [object]) { New-Object object } else { New-Raw $f.FieldType }))
    }
    $bagField.SetValue($h, [Activator]::CreateInstance($bagType, [object[]]@(40)))
    foreach ($k in $kinds) { $script:nextUid++; Add-Thing $h ([uint32]$script:nextUid) $k }
    $script:nextOwner++; $h.UID = [uint32]$script:nextOwner; $h.FinishedLogin = $true
    Set-Field $h '_money' $money; Set-Field $h '_cp' ([uint32]0); Set-Field $h 'nativeCurrencyLoaded' $true
    [void]$clients.TryAdd($h.UID, $h)
    $h
}
function Add-Thing($h, [uint32]$uid, [uint32]$kind) {
    $i = New-Raw $itemType
    foreach ($pair in @('UniqueID', $uid), @('StaticID', $kind), @('CurrentDura', [uint16]10), @('MaximumDura', [uint16]20)) {
        $m = $itemType.GetMember($pair[0], $all)[0]
        if ($m -is [Reflection.PropertyInfo]) { $m.SetValue($i, $pair[1], $null) } else { $m.SetValue($i, $pair[1]) }
    }
    $dataField.SetValue($i, $types[$kind])
    [void]$h.Inventory.Add($uid, $i)
}
function Plan-Hero($h, [uint32]$npc, [string]$text, [uint32]$silver) {
    $w = [Activator]::CreateInstance($listType)
    $a = [object[]]@($npc, $text, $silver, $w, $null)
    [pscustomobject]@{ Ok = [bool]$plan.Invoke($h, $a); Why = [string]$a[4]; Writes = $w }
}
function Rows($h) { $r = New-Object 'System.Collections.Generic.Dictionary[uint32,uint16]'; foreach ($i in $h.Inventory.Values) { $r.Add($i.UniqueID, $i.Amount) }; , $r }
function State($h) { "$($h.Inventory.Count)/$(Get-Field $h '_money')/" + (@($h.Inventory.Values | Sort-Object UniqueID | ForEach-Object { "$($_.UniqueID):$($_.StaticID):$($_.Amount)" }) -join ',') }
function Db-From($h) { $d = New-Object FxReconnectDb; $d.Owner = $h.UID; foreach ($i in $h.Inventory.Values) { $d.Seed($i.UniqueID, $i.StaticID, $i.Amount) }; $d.DurableMoney = [uint32](Get-Field $h '_money'); $d }
# The next login: a new session loads only what the database holds.
function Reconnect($d) {
    $h = New-Hero @() $d.DurableMoney
    foreach ($p in $d.Durable.GetEnumerator()) { Add-Thing $h ([uint32]$p.Key) ([uint32]$p.Value[0]) }
    $d.Owner = $h.UID; $h
}
function Transact($d, $h, $planned, [uint32]$silver) {
    $writes = $planned.Writes.ToArray()
    $money = [uint32](Get-Field $h '_money')
    $cur = if ($silver -eq 0) { $null } else { $currencyType.GetConstructors($all)[0].Invoke([object[]]@($money, [uint32]0, [uint32]($money + $silver), [uint32]0, $null)) }
    $a = New-Object object[] 9; $a[0] = $d.PSObject.BaseObject; $a[1] = [uint32]$h.UID; $a[2] = (Rows $h).PSObject.BaseObject; $a[3] = $writes; $a[4] = [Func[bool]] { $true }; $a[5] = $cur
    [string]$execute.Invoke($null, $a)
}
$results = @()

try {
    $stoneBag = [uint32[]]($gems + $water)
    # 1. The double is faithful: a normal commit of the 20005 plan is accepted and stored once.
    $h = New-Hero $stoneBag 100; $p = Plan-Hero $h 20005 '' 0; $d = Db-From $h
    Check 'FX-NE1-QA control: the planned CelestialStone commits through the double' ($p.Ok -and (Transact $d $h $p 0) -eq 'Committed' -and
        $d.Count($stone) -eq 1 -and $d.Durable.Count -eq 1 -and $d.Commits -eq 1)

    # 2. Database level: the COMMIT answer is lost after or before it applied. Both are Indeterminate, never Rejected or Committed.
    foreach ($mode in 1, 2) {
        $h = New-Hero $stoneBag 100; $p = Plan-Hero $h 20005 '' 0; $d = Db-From $h; $d.CommitMode = $mode
        $r = Transact $d $h $p 0
        Check "FX-NE1-QA lost COMMIT answer (mode $mode) is Indeterminate" ($r -eq 'Indeterminate' -and $d.Commits -eq 1 -and $d.Applied -eq ($mode -eq 1))
        $results += [pscustomobject]@{ Kind = 'stone'; Mode = $mode; Db = $d }
    }
    $h = New-Hero ([uint32[]]@($task)) 100; $p = Plan-Hero $h 30102 '502/721127 money += 1000 ' 1000; $d = Db-From $h
    Check 'FX-NE1-QA control: 30102 pays 1000 silver once through the double' ($p.Ok -and (Transact $d $h $p 1000) -eq 'Committed' -and $d.DurableMoney -eq 1100 -and $d.Count($task) -eq 0)
    foreach ($mode in 1, 2) {
        $h = New-Hero ([uint32[]]@($task)) 100; $p = Plan-Hero $h 30102 '502/721127 money += 1000 ' 1000; $d = Db-From $h; $d.CommitMode = $mode
        $r = Transact $d $h $p 1000
        Check "FX-NE1-QA lost COMMIT answer with silver (mode $mode) is Indeterminate" ($r -eq 'Indeterminate' -and
            $d.DurableMoney -eq $(if ($mode -eq 1) { 1100 } else { 100 }))
        $results += [pscustomobject]@{ Kind = 'silver'; Mode = $mode; Db = $d }
    }

    # 3. Player level: an unknown result quarantines the session, publishes nothing and refuses the next exchange in that session.
    Check 'FX-NE1-QA this process has no database settings' $noDatabase
    if ($noDatabase) {
        $planType = [Func`1].MakeGenericType($writeType.MakeArrayType())
        $payType = [Func`1].MakeGenericType($currencyType)
        foreach ($case in @(@{ Npc = 20005; Text = ''; Silver = 0; Bag = $stoneBag }, @{ Npc = 30102; Text = '502/721127 money += 1000 '; Silver = 1000; Bag = [uint32[]]@($task) })) {
            $h = New-Hero $case.Bag 100; $before = State $h; $script:asked = 0
            $first = [Management.Automation.LanguagePrimitives]::ConvertTo({ $script:asked++; $q = Plan-Hero $h $case.Npc $case.Text $case.Silver; , $q.Writes.ToArray() }, $planType)
            $pay = if ($case.Silver -eq 0) { $null } else { [Management.Automation.LanguagePrimitives]::ConvertTo({ $currencyType.GetConstructors($all)[0].Invoke([object[]]@([uint32]100, [uint32]0, [uint32]1100, [uint32]0, $null)) }, $payType) }
            $ok = [bool]$commit.Invoke($h, [object[]]@($first, $pay, $null, $null, $null, $null))
            Check "FX-NE1-QA $($case.Npc) unknown result is quarantined without publication" (!$ok -and $script:asked -eq 1 -and
                [int]$uncertain.GetValue($h) -eq 1 -and (State $h) -ceq $before -and !$accepts.Invoke($h, $null))
            $again = [bool]$commit.Invoke($h, [object[]]@($first, $pay, $null, $null, $null, $null))
            Check "FX-NE1-QA $($case.Npc) no second exchange in the quarantined session" (!$again -and $script:asked -eq 1 -and (State $h) -ceq $before)
            $gone = $null; [void]$clients.TryRemove($h.UID, [ref]$gone)
        }
    }

    # 4. Reconnect: the new session sees only the database. Whether the lost commit applied or not, the task pays once.
    foreach ($x in $results) {
        $h = Reconnect $x.Db; $x.Db.CommitMode = 0
        $fresh = [int]$uncertain.GetValue($h) -eq 0 -and [bool]$accepts.Invoke($h, $null)
        if ($x.Kind -eq 'stone') {
            $p = Plan-Hero $h 20005 '' 0
            $r = if ($p.Ok) { Transact $x.Db $h $p 0 } else { 'Refused' }
            Check "FX-NE1-QA reconnect after mode $($x.Mode): exactly one CelestialStone, gems used once" ($fresh -and $x.Db.Count($stone) -eq 1 -and
                @($x.Db.Durable.Values | Where-Object { $gems -contains $_[0] }).Count -eq 0 -and $(if ($x.Mode -eq 1) { $r -eq 'Refused' -and $p.Why -ceq $playerType.GetField('CanyonGems', $all).GetRawConstantValue() } else { $r -eq 'Committed' }))
        } else {
            $p = Plan-Hero $h 30102 '502/721127 money += 1000 ' 1000
            $r = if ($p.Ok) { Transact $x.Db $h $p 1000 } else { 'Refused' }
            Check "FX-NE1-QA reconnect after mode $($x.Mode): 1000 silver once" ($fresh -and $x.Db.DurableMoney -eq 1100 -and $x.Db.Count($task) -eq 0 -and
                $(if ($x.Mode -eq 1) { $r -eq 'Refused' } else { $r -eq 'Committed' }))
        }
    }

    # 5. Recorded gap, not a fix: the quarantined session refuses input, so Npc.Talk shows no page and CanyonUncertain is not seen.
    $talk = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\src\ClassicEvolution.NativeBaseline\Game\Handlers\Npc.cs'))
    Check 'FX-NE1-QA known gap still as reviewed: the refusal page needs CanAcceptSessionInput' $talk.Contains('if (user.CanAcceptSessionInput()) NpcServices.Page(user, page.Face, user.NpcRefusal, "I see.", 255);')
}
finally {
    foreach ($id in ($gems + $water + $stone + $task)) { [void]$types.Remove([uint32]$id) }
}
"FX_NE1_RECONNECT " + $(if ($failed -eq 0) { "PASS $count/$count" } else { "FAIL $($count - $failed)/$count" })
if ($failed -ne 0) { exit 1 }
