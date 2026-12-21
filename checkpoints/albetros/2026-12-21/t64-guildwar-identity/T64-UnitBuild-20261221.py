from pathlib import Path
import hashlib,json,subprocess,sys

repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
prior=cp/'T63-CTFSOB-GuildWar-20261221'
stage=cp/'T64-GuildWarSOB-20261221'
source=prior/'Handler.cs'
if stage.exists():raise SystemExit('FAIL T64 already staged; no overwrite')
if '2. T64 [NEXT]' not in (repo/'docs'/'STATUS.md').read_text(encoding='utf-8-sig'):
 raise SystemExit('FAIL T64 no longer NEXT')
if subprocess.run(['git','-C',str(repo),'status','--porcelain'],capture_output=True,text=True,check=True).stdout.strip():
 raise SystemExit('FAIL Git worktree dirty')
original=source.read_text(encoding='utf-8-sig')
signature='public static bool ValidTarget(Entity attacker, Entity attacked)'
def method(text,start=0):
 p=text.index(signature,start)
 b=text.index('{',p)
 n=0
 for j in range(b,len(text)):
  if text[j]=='{':n+=1
  elif text[j]=='}':
   n-=1
   if n==0:return p,j+1,text[p:j+1]
 raise RuntimeError('Unclosed ValidTarget')
p,q,actual=method(original)
old='if (GuildWar.CurrentWinner == main.Guild)'
new='if (main.GuildId != 0 && GuildWar.CurrentWinner.Id == main.GuildId)'
if actual.count(old)!=1:raise SystemExit('FAIL GuildWar check drift')
changed=actual.replace(old,new)
patched=original[:p]+changed+original[q:]
stub=(prior/'T63.GuardFixture.cs').read_text(encoding='utf-8-sig')
guild='class Guild {\n public bool IsAllied(uint id){return false;}\n}'
newguild='class Guild {\n public uint Id;\n public bool IsAllied(uint id){return false;}\n}'
if stub.count(guild)!=1:raise SystemExit('FAIL fixture Guild class drift')
stub=stub.replace(guild,newguild)
at=stub.index('static class OriginalTarget {')
a,b,_=method(stub,at)
stub=stub[:a]+actual+stub[b:]
at=stub.index('static class PatchedTarget {')
a,b,_=method(stub,at)
stub=stub[:a]+changed+stub[b:]
fixture=stub[:stub.index('static class Fixtures {')]+r'''static class Fixtures {
 static int pass,fail;
 static Player Attacker(uint guildId,uint map=1038,Guild cached=null){
   return new Player{UID=100,GuildId=guildId,Guild=cached,MapID=map,
       Map=new WorldMap{ID=map},AttackMode=PkMode.Pk,Name="Attacker",Spouse="NONE"};
 }
 static SOB Flag(){return new SOB{UID=300};}
 static void Test(string name,Player player,SOB target,bool before,bool after){
   bool legacy=OriginalTarget.ValidTarget(player,target);
   bool current=PatchedTarget.ValidTarget(player,target);
   if(legacy==before && current==after)pass++;
   else{fail++;Console.WriteLine("FAIL "+name+" legacy="+legacy+" new="+current);}
 }
 static int Main(){
   var winner=new Guild{Id=900};
   GuildWar.CurrentWinner=winner;
   Test("winner_same_object",Attacker(900,1038,winner),Flag(),false,false);
   Test("winner_other_instance_same_id",Attacker(900,1038,new Guild{Id=900}),Flag(),true,false);
   Test("winner_null_cached_guild",Attacker(900),Flag(),true,false);
   Test("winner_wrong_cached_object_same_membership",Attacker(900,1038,new Guild{Id=901}),Flag(),true,false);
   Test("opponent_different_membership",Attacker(901,1038,new Guild{Id=901}),Flag(),true,true);
   Test("opponent_clone_winner_cached_but_id_differs",Attacker(901,1038,winner),Flag(),false,true);
   Test("no_guild_zero_id",Attacker(0),Flag(),true,true);
   GuildWar.CurrentWinner=null;
   Test("no_winner",Attacker(900),Flag(),true,true);
   GuildWar.CurrentWinner=winner;
   Test("winner_other_map",Attacker(900,1002,winner),Flag(),true,true);
   var ctf=Attacker(900,2060,winner);ctf.CtfTeam=new CtfTeam();
   var ownFlag=Flag();ctf.CtfTeam.Flag=ownFlag;
   Test("ctf_own_flag_still_denied",ctf,ownFlag,false,false);
   Console.WriteLine("T64_ASSERTIONS="+pass+"/"+(pass+fail));
   Console.WriteLine("T64_GUILD_ID_MEMBERSHIP_AUTHORITY");
   return fail==0?0:1;
 }
}
'''
if fixture.count(signature)!=2:raise SystemExit('FAIL fixture target methods !=2')
rsp=(prior/'Game.rsp').read_text(encoding='utf-8-sig')
old_file='"'+str(source)+'"'
new_file='"'+str(stage/'Handler.cs')+'"'
old_out='"'+str(prior/'Build'/'Albetros.Game.exe')+'"'
new_out='"'+str(stage/'Build'/'Albetros.Game.exe')+'"'
if rsp.count(old_file)!=1 or rsp.count(old_out)!=1:raise SystemExit('FAIL Game.rsp cumulative input drift')
rsp=rsp.replace(old_file,new_file).replace(old_out,new_out)
stage.mkdir()
(stage/'Build').mkdir()
(stage/'Handler.cs').write_text(patched,encoding='utf-8')
(stage/'T64.GuardFixture.cs').write_text(fixture,encoding='utf-8')
(stage/'Game.rsp').write_text(rsp,encoding='utf-8')
csc=Path(r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe')
fixtureexe=stage/'Build'/'T64.GuardFixture.exe'
result=subprocess.run([str(csc),'/nologo','/target:exe','/warnaserror+','/nowarn:0649','/optimize+',
 '/out:'+str(fixtureexe),str(stage/'T64.GuardFixture.cs')],capture_output=True,text=True)
(stage/'Build'/'T64.FixtureCompile.log').write_text(result.stdout+result.stderr,encoding='utf-8')
if result.returncode:
 print('FIXTURE_BUILD_FAIL '+(result.stdout+result.stderr)[-600:]);sys.exit(1)
result=subprocess.run([str(fixtureexe)],capture_output=True,text=True)
(stage/'Build'/'T64.GuardFixture.log').write_text(result.stdout+result.stderr,encoding='utf-8')
if result.returncode or 'T64_ASSERTIONS=10/10' not in result.stdout:
 print('FIXTURE_ASSERT_FAIL '+(result.stdout+result.stderr)[-650:]);sys.exit(1)
compiler=Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
result=subprocess.run([str(compiler),'/noconfig','@'+str(stage/'Game.rsp')],capture_output=True,text=True)
(stage/'Build'/'T64.GameBuild.log').write_text(result.stdout+result.stderr,encoding='utf-8')
game=stage/'Build'/'Albetros.Game.exe'
if result.returncode or not game.is_file():
 print('GAME_BUILD_FAIL '+(result.stdout+result.stderr)[-650:]);sys.exit(1)
warnings=[x for x in (result.stdout+result.stderr).splitlines() if 'warning CS' in x]
data={'Unit':'T64','Assertions':'10/10','GameBuild':'PASS','Warnings':len(warnings),
 'PreviousSHA256':hashlib.sha256(source.read_bytes()).hexdigest().upper(),
 'CurrentSHA256':hashlib.sha256((stage/'Handler.cs').read_bytes()).hexdigest().upper(),
 'GameSHA256':hashlib.sha256(game.read_bytes()).hexdigest().upper(),
 'OriginalClient':'UNCHANGED','ActiveServer':'UNCHANGED','GuildWarRuntime':'UNVERIFIED'}
(stage/'T64.Result.json').write_text(json.dumps(data,indent=2),encoding='utf-8')
print('T64_BUILD=PASS')
print('T64_ASSERTIONS=10/10')
print('T64_CUMULATIVE_GAME=PASS')
print('T64_WARNINGS='+str(len(warnings)))
print('T64_GAME_SHA256='+data['GameSHA256'])
print('PROMOTION=NOT_EXECUTED')
