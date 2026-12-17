[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$source='D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Structures\Guild.cs'
$cp='D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03'
$rsp=Join-Path $cp 'Combat5517-Portal5517\Game.rsp'
$stage=Join-Path $cp 'Guild5517-RestrictionFixture'
$compiler='F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe'
$utf=New-Object Text.UTF8Encoding($false)
if((Get-FileHash -LiteralPath $source).Hash -ne '5510F6FF80D0C2E15095AB3A57C7A10EA9B433B8AE6E71AE00B27BDE9DEF17E5'){throw 'T35_SOURCE_CHANGED'}
if(!([IO.File]::ReadAllText($rsp)).Contains('"'+$source+'"')){throw 'T35_NOT_CUMULATIVE_SOURCE'}
$body=[IO.File]::ReadAllText($source)
$join=[regex]::Matches($body,'(?ms)^            public bool CanJoin\(Player user\)\s*\{.*?^            \}')
$kick=[regex]::Matches($body,'(?ms)^            public bool ApplyKickoutMember\(Player leader, Player target\)\s*\{.*?^            \}')
if($join.Count -ne 1 -or $kick.Count -ne 1){throw 'T35_EXTRACT_FAILED'}
$tests=@'
using System;
enum ProfessionSort { Trojan,Warrior,InternTaoist,WaterTaoist,FireTaoist,Archer,Ninja,Monk }
enum GuildRank { Member,GuildLeader }
class Player {
 public int Level,Reborn,GuildId;
 public ProfessionSort ProfessionSort;
 public GuildRank GuildRank;
 public Guild Guild;
}
class Guild {
 public int RequiredLevel,RequiredMetempsychosis,RequiredProfession;
 SOURCE_METHODS
}
class Fixture {
 static int n;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;}
 static int Main(){
  try{
   var g=new Guild{RequiredLevel=10,RequiredMetempsychosis=1,RequiredProfession=0};
   var p=new Player{Level=10,Reborn=1,ProfessionSort=ProfessionSort.Trojan};
   Check(g.CanJoin(p),"unrestricted");
   p.Level=9;Check(!g.CanJoin(p),"min_level");
   p.Level=10;p.Reborn=0;Check(!g.CanJoin(p),"rebirth");
   p.Reborn=1;g.RequiredProfession=1;Check(g.CanJoin(p),"BUG_forbidden_trojan_allowed");
   g.RequiredProfession=2;Check(!g.CanJoin(p),"BUG_allowed_trojan_rejected");
   p.GuildId=7;p.GuildRank=GuildRank.GuildLeader;p.Guild=g;
   var target=new Player{GuildId=7};
   Check(g.ApplyKickoutMember(p,target),"leader_same_guild");
   target.GuildId=8;Check(!g.ApplyKickoutMember(p,target),"other_guild");
   target.GuildId=7;p.GuildRank=GuildRank.Member;Check(!g.ApplyKickoutMember(p,target),"nonleader");
   Console.WriteLine("T35_GUILD_RESTRICTION_BUG_REPRODUCED "+n);return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
 }
}
'@
$null=New-Item -Path $stage -ItemType Directory -Force
$src=Join-Path $stage 'GuildRestrictionBaseline.cs'
$exe=Join-Path $stage 'GuildRestrictionBaseline.exe'
[IO.File]::WriteAllText($src,$tests.Replace('SOURCE_METHODS',$join[0].Value+[Environment]::NewLine+$kick[0].Value),$utf)
$out=@(& $compiler '/noconfig' '/target:exe' ('/out:'+$exe) $src 2>&1)
if($LASTEXITCODE -ne 0){$out|Select-Object -Last 12;throw 'T35_COMPILE_FAILED'}
$result=@(& $exe 2>&1)
if($LASTEXITCODE -ne 0 -or $result -notcontains 'T35_GUILD_RESTRICTION_BUG_REPRODUCED 8'){$result|Select-Object -Last 12;throw 'T35_TEST_FAILED'}
$receipt=[ordered]@{Unit='T35';Status='PASS:BUG_REPRODUCED';Fixture='PASS:8';SourceSHA256=(Get-FileHash -LiteralPath $source).Hash;Failure='RequiredProfession uses (mask & ~classBit)!=0, unlike zf forbidden class bit (mask & classBit)!=0';KickoutChecks='PASS:3';NativeClient='UNCHANGED';Stage='BASELINE_ONLY'}
[IO.File]::WriteAllText((Join-Path $stage 'T35-result.json'),($receipt|ConvertTo-Json -Depth 3),$utf)
'T35_GUILD_RESTRICTION_BUG_REPRODUCED_8'
