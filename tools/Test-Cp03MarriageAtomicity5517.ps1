[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$source='D:\CQ GPT\Albetros1.1 source\Albetros.Game\Packet\PacketHandler.cs'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$stage=Join-Path $cp 'Marriage5517-AtomicityFixture'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object Text.UTF8Encoding($false)
$text=[IO.File]::ReadAllText($source)
$start=$text.IndexOf('case InteractAction.Marry:')
if($start -lt 0){throw 'T37_MARRIAGE_BRANCH_MISSING'}
$segment=$text.Substring($start,[Math]::Min(2000,$text.Length-$start))
$a='Database.ModifyCharacter(user.Spouse, "Spouse", user.UID);'
$b='Database.ModifyCharacter(role.Spouse, "Spouse", role.UID);'
if($segment.IndexOf($a) -lt 0 -or $segment.IndexOf($a) -ge $segment.IndexOf($b)){throw 'T37_TWO_WRITES_NOT_PROVEN'}
if($segment.Contains('BeginTransaction') -or $segment.Contains('TransactionScope')){throw 'T37_TRANSACTION_PRESENT_REVIEW'}
$fixture=@'
using System;
using System.Collections.Generic;
class FakeStore {
 internal Dictionary<string,string> Database=new Dictionary<string,string>{{"a","None"},{"b","None"}};
 internal int WriteCount;
 internal bool FailSecond;
 internal void ModifyCharacter(string key,string mate) {
  WriteCount++;
  if(FailSecond && WriteCount==2)throw new InvalidOperationException("injected second write failure");
  Database[key]=mate;
 }
}
class Fixture {
 static int n;
 static void Check(bool yes,string label){if(!yes)throw new Exception(label);n++;}
 static int Main(){
  try {
   var store=new FakeStore{FailSecond=true};
   string first="b",second="a";
   try {
    store.ModifyCharacter("a",first);
    store.ModifyCharacter("b",second);
   }catch(InvalidOperationException){}
   Check(store.WriteCount==2,"two_independent_operations");
   Check(store.Database["a"]=="b","first_spouse_persisted");
   Check(store.Database["b"]=="None","second_spouse_not_persisted");
   Check(store.Database["a"]!="None" && store.Database["b"]=="None","half_marriage_is_possible_without_transaction");
   Console.WriteLine("T37_MARRIAGE_PARTIAL_COMMIT_REPRODUCED "+n);return 0;
  }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
 }
}
'@
$null=New-Item -ItemType Directory -Path $stage -Force
$testSrc=Join-Path $stage 'MarriagePartialCommitFixture.cs'
$testExe=Join-Path $stage 'MarriagePartialCommitFixture.exe'
[IO.File]::WriteAllText($testSrc,$fixture,$utf)
$build=@(& $compiler '/noconfig' '/reference:System.Core.dll' '/target:exe' ('/out:'+$testExe) $testSrc 2>&1)
if($LASTEXITCODE -ne 0){$build|Select-Object -Last 14;throw 'T37_FIXTURE_BUILD_FAILED'}
$tested=@(& $testExe 2>&1)
if($LASTEXITCODE -ne 0 -or $tested -notcontains 'T37_MARRIAGE_PARTIAL_COMMIT_REPRODUCED 4'){$tested|Select-Object -Last 14;throw 'T37_FIXTURE_FAILED'}
$receipt=[ordered]@{Unit='T37';Status='PASS:FAILURE_REPRODUCED';Fixture='PASS:4';OriginalSourceSHA256=(Get-FileHash -LiteralPath $source).Hash;Observed='two independent DB updates, no transaction in marriage branch';SimulatedFailure='second spouse write fails, first persists';ActualDatabase='NOT_TOUCHED';NativeClient='UNCHANGED';Fix='Not staged; transactional reciprocal update pending'}
[IO.File]::WriteAllText((Join-Path $stage 'T37-result.json'),($receipt|ConvertTo-Json -Depth 4),$utf)
'T37_MARRIAGE_PARTIAL_COMMIT_REPRODUCED_4'
