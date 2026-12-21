from pathlib import Path
import hashlib,json,re,subprocess,sys,shutil

repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
prev=cp/'T62-CTFPvPGuard-20261221'
stage=cp/'T63-CTFSOB-GuildWar-20261221'
if stage.exists():raise SystemExit('FAIL T63 stage exists, do not overwrite')
if '2. T63 [NEXT]' not in (repo/'docs'/'STATUS.md').read_text(encoding='utf-8-sig'):
 raise SystemExit('FAIL T63 queue has changed')
if subprocess.run(['git','-C',str(repo),'status','--porcelain'],capture_output=True,text=True,check=True).stdout.strip():
 raise SystemExit('FAIL Git worktree dirty')
before=(prev/'Handler.cs').read_text(encoding='utf-8-sig')
signature='public static bool ValidTarget(Entity attacker, Entity attacked)'
def block(source,start):
 p=source.index(signature,start)
 b=source.index('{',p)
 depth=0
 for j in range(b,len(source)):
  if source[j]=='{':depth+=1
  elif source[j]=='}':
   depth-=1
   if depth==0:return (p,j+1,source[p:j+1])
 raise RuntimeError('Unbalanced source method')
a,b,method=block(before,0)
legacy_piece='''                        else if (attacked is SOB)
                        {
                            var minor = attacked as SOB;
                            if (main.CtfTeam.Flag == minor)
                                return false;
                        }'''
new_piece='''                        else if (attacked is SOB)
                        {
                            var minor = attacked as SOB;
                            if (main.CtfTeam == null || main.CtfTeam.Flag == minor)
                                return false;
                            // CTF flags must obey the same map attack-disable gates as CTF players.
                            if (Kernel.NoPkMap.Contains(attacker.Map.ID))
                                return false;
                            if (Kernel.CQMAP.ContainsKey(attacker.MapID) &&
                                Kernel.CQMAP[attacker.MapID].ContainsFlag(MapTypeFlags.PkDisable))
                                return false;
                        }'''
if method.count(legacy_piece)!=1:raise SystemExit('FAIL source CTF/SOB guard drift')
fixed=method.replace(legacy_piece,new_piece)
if method.count('GuildWar.CurrentWinner == main.Guild')!=1 or fixed.count('GuildWar.CurrentWinner == main.Guild')!=1:
 raise SystemExit('FAIL GuildWar rule change detected')
updated=before[:a]+fixed+before[b:]
fixture=(prev/'T62.GuardFixture.cs').read_text(encoding='utf-8-sig')
head=fixture[:fixture.index('static class Fixtures {')]
x,y,first=block(head,head.index('static class OriginalTarget {'))
head=head[:x]+method+head[y:]
x,y,second=block(head,head.index('static class PatchedTarget {'))
head=head[:x]+fixed+head[y:]
tests=r'''static class Fixtures {
 static int pass,fail;
 static Player Attacker(uint map=2060) {
   return new Player {UID=100, MapID=map, Map=new WorldMap{ID=map},
       CtfTeam=new CtfTeam(),AttackMode=PkMode.Pk,
       Name="Attacker",Spouse="NONE"};
 }
 static SOB Flag() {return new SOB{UID=300};}
 static void Reset() {Kernel.CQMAP.Clear();Kernel.NoPkMap.Clear();GuildWar.CurrentWinner=null;}
 static void Check(string label,Player a,SOB flag,bool before,bool expected) {
   bool legacy=OriginalTarget.ValidTarget(a,flag);
   bool actual=PatchedTarget.ValidTarget(a,flag);
   if(legacy==before && actual==expected)pass++;
   else{fail++;Console.WriteLine("FAIL "+label+" legacy="+legacy+" new="+actual);}
 }
 static int Main(){
   Reset();var a=Attacker();var flag=Flag();a.CtfTeam.Flag=flag;
   Check("ctf_own_flag_denied",a,flag,false,false);
   Reset();Check("ctf_other_flag_default",Attacker(),Flag(),true,true);
   Reset();Kernel.CQMAP[2060]=new WorldMap{ID=2060,PkDisabled=true};
   Check("ctf_disabled_map_denied",Attacker(),Flag(),true,false);
   Reset();Kernel.NoPkMap.Add(2060);
   Check("ctf_no_pk_map_denied",Attacker(),Flag(),true,false);
   Reset();var absent=Attacker();absent.CtfTeam=null;
   Check("ctf_unassigned_team_denied",absent,Flag(),false,false);
   Reset();Check("ctf_no_map_registration",Attacker(),Flag(),true,true);
   Reset();var winner=new Guild();GuildWar.CurrentWinner=winner;var owner=Attacker(1038);owner.Guild=winner;
   Check("guild_war_winner_flag_guard",owner,Flag(),false,false);
   Reset();var otherGuild=new Guild();GuildWar.CurrentWinner=new Guild();var opponent=Attacker(1038);opponent.Guild=otherGuild;
   Check("guild_war_opponent_allowed",opponent,Flag(),true,true);
   Reset();Check("guild_war_no_winner",Attacker(1038),Flag(),true,true);
   Reset();var winOutside=new Guild();GuildWar.CurrentWinner=winOutside;var offMap=Attacker(1002);offMap.Guild=winOutside;
   Check("guild_war_other_map_unchanged",offMap,Flag(),true,true);
   Console.WriteLine("T63_ASSERTIONS="+pass+"/"+(pass+fail));
   Console.WriteLine("T63_GUILDWAR_SOURCE_PARITY_AND_CTF_SOB_SECURITY");
   return fail==0?0:1;
 }
}
'''
fixture=head+tests
# Verify T62 stub maps read both Map.ID and MapID, and no duplicate definitions.
if fixture.count('class Guild {')!=1 or fixture.count('class SOB:Entity')!=1 or fixture.count(signature)!=2:
 raise SystemExit('FAIL inherited T62 fixture changed')
rsp=(prev/'Game.rsp').read_text(encoding='utf-8-sig')
old_file='"'+str(prev/'Handler.cs')+'"'
new_file='"'+str(stage/'Handler.cs')+'"'
old_exe='"'+str(prev/'Build'/'Albetros.Game.exe')+'"'
new_exe='"'+str(stage/'Build'/'Albetros.Game.exe')+'"'
if rsp.count(old_file)!=1 or rsp.count(old_exe)!=1:raise SystemExit('FAIL cumulative rsp drift')
rsp=rsp.replace(old_file,new_file).replace(old_exe,new_exe)
stage.mkdir();(stage/'Build').mkdir()
(stage/'Handler.cs').write_text(updated,encoding='utf-8')
(stage/'T63.GuardFixture.cs').write_text(fixture,encoding='utf-8')
(stage/'Game.rsp').write_text(rsp,encoding='utf-8')
csc=Path(r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe')
fixture_exe=stage/'Build'/'T63.GuardFixture.exe'
result=subprocess.run([str(csc),'/nologo','/target:exe','/warnaserror+','/nowarn:0649',
 '/optimize+','/out:'+str(fixture_exe),str(stage/'T63.GuardFixture.cs')],capture_output=True,text=True)
(stage/'Build'/'T63.FixtureCompile.log').write_text(result.stdout+result.stderr,encoding='utf-8')
if result.returncode:
 print('FIXTURE_BUILD_FAIL '+(result.stdout+result.stderr)[-650:]);sys.exit(1)
result=subprocess.run([str(fixture_exe)],capture_output=True,text=True)
(stage/'Build'/'T63.GuardFixture.log').write_text(result.stdout+result.stderr,encoding='utf-8')
if result.returncode or 'T63_ASSERTIONS=10/10' not in result.stdout:
 print('FIXTURE_ASSERT_FAIL '+(result.stdout+result.stderr)[-650:]);sys.exit(1)
buildcsc=Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
result=subprocess.run([str(buildcsc),'/noconfig','@'+str(stage/'Game.rsp')],capture_output=True,text=True)
(stage/'Build'/'T63.GameBuild.log').write_text(result.stdout+result.stderr,encoding='utf-8')
game=stage/'Build'/'Albetros.Game.exe'
if result.returncode or not game.is_file():
 print('GAME_BUILD_FAIL '+(result.stdout+result.stderr)[-650:]);sys.exit(1)
warnings=[l for l in (result.stdout+result.stderr).splitlines() if 'warning CS' in l]
data={'Unit':'T63','Assertions':'10/10','GameBuild':'PASS','Warnings':len(warnings),
 'PreviousSHA256':hashlib.sha256((prev/'Handler.cs').read_bytes()).hexdigest().upper(),
 'CurrentSHA256':hashlib.sha256((stage/'Handler.cs').read_bytes()).hexdigest().upper(),
 'GameSHA256':hashlib.sha256(game.read_bytes()).hexdigest().upper(),
 'OriginalClient':'UNCHANGED','ActiveServer':'UNCHANGED','LiveGameplay':'UNVERIFIED'}
(stage/'T63.Result.json').write_text(json.dumps(data,indent=2),encoding='utf-8')
print('T63_BUILD=PASS')
print('T63_ASSERTIONS=10/10')
print('T63_CUMULATIVE_GAME=PASS')
print('T63_WARNINGS='+str(len(warnings)))
print('T63_GAME_SHA256='+data['GameSHA256'])
print('NO_PROMOTION=YES')
