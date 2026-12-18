from pathlib import Path
root=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03\T43-TypedInventoryFixture-20261218')
prior=(root/'T43B.ExactTransaction.cs').read_text(encoding='utf-8-sig')
marker='static class T43B {'
assert prior.count(marker)==1
prefix=prior[:prior.index(marker)]
cases=r'''
static class T43C {
 static int pass,fail;
 static void Assert(string name,bool valid){
  if(valid)pass++;else{fail++;Console.WriteLine("FAIL "+name);}
 }
 static Database.InventoryWrite Insert(uint uid){
  return new Database.InventoryWrite(new Structures.ItemInfo { UniqueID=uid,StaticID=100001,Location=0,Amount=1 },0,1,true);
 }
 static Dictionary<uint,ushort> Rows(){return new Dictionary<uint,ushort>();}
 static Database.ItemMoveResult Run(FakeDb db,Func<bool> owns) {
  return Database.ExecuteInventoryTransaction(db,700,Rows(),new[]{Insert(100)},owns);
 }
 static int Main(){
  FakeDb early=new FakeDb();
  Assert("preflight_ownership_rejected_before_open",Run(early,()=>false)==Database.ItemMoveResult.Rejected && early.Begins==0 && early.OpenCount==0);
  FakeDb locked=new FakeDb();int a=0;
  Assert("owner_change_after_lock_rolls_back",Run(locked,()=>++a==1)==Database.ItemMoveResult.Rejected && locked.Begins==1 && locked.Rollbacks==1 && locked.Commits==0);
  FakeDb precommit=new FakeDb();int b=0;
  Assert("owner_change_before_commit_rolls_back",Run(precommit,()=>++b<=2)==Database.ItemMoveResult.Rejected && b==3 && precommit.Rollbacks==1 && precommit.Commits==0);
  FakeDb readbackMissing=new FakeDb{Readback=0};
  Assert("readback_missing_rejected",Run(readbackMissing,()=>true)==Database.ItemMoveResult.Rejected && readbackMissing.Rollbacks==1 && readbackMissing.Commits==0);
  FakeDb readbackDuplicate=new FakeDb{Readback=2};
  Assert("readback_duplicate_rejected",Run(readbackDuplicate,()=>true)==Database.ItemMoveResult.Rejected && readbackDuplicate.Rollbacks==1);
  FakeDb extraRows=new FakeDb{Affected=2};
  Assert("affected_rows_two_rejected",Run(extraRows,()=>true)==Database.ItemMoveResult.Rejected && extraRows.Rollbacks==1);
  FakeDb badEngine=new FakeDb{Engine=3};
  Assert("engine_count_wrong_no_transaction",Run(badEngine,()=>true)==Database.ItemMoveResult.Rejected && badEngine.Begins==0);
  FakeDb failBoth=new FakeDb{CommitThrows=true,RollbackThrows=true};
  Assert("commit_and_rollback_ambiguous",Run(failBoth,()=>true)==Database.ItemMoveResult.Indeterminate && failBoth.Commits==1 && failBoth.Rollbacks==1);
  Console.WriteLine("T43C_ASSERTIONS="+pass+"/"+(pass+fail));
  Console.WriteLine("NO_SQL_NETWORK_OR_ACTIVE_DATABASE");
  return fail==0?0:1;
 }
}
'''
outfile=root/'T43C.ExactTransaction.cs'
outfile.write_text(prefix+cases,encoding='utf-8')
print('T43C_CASES=8')
print('OUTPUT='+str(outfile))
