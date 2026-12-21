from pathlib import Path
import hashlib,json,subprocess,sys

repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
previous=cp/'T64-GuildWarSOB-20261221'
stage=cp/'T65-GuildWarAffiliation-20261221'
src=previous/'Handler.cs'
if stage.exists():raise SystemExit('FAIL T65 already staged: no overwrite')
if '2. T65 [NEXT]' not in (repo/'docs'/'STATUS.md').read_text(encoding='utf-8-sig'):
 raise SystemExit('FAIL active queue changed')
if subprocess.run(['git','-C',str(repo),'status','--porcelain'],capture_output=True,text=True,check=True).stdout.strip():
 raise SystemExit('FAIL Git dirty')
# Confirm domain contracts against authoritative Albetros 1.1 source.
guild=(Path(r'D:\CQ GPT\Albetros1.1 source\Albetros.Game\Structures\Guild.cs').read_text(encoding='utf-8-sig'))
manager=(Path(r'D:\CQ GPT\Albetros1.1 source\Albetros.Game\Managers\GuildManager.cs').read_text(encoding='utf-8-sig'))
player=(Path(r'D:\CQ GPT\Albetros1.1 source\Albetros.Game\Objects\Player.cs').read_text(encoding='utf-8-sig'))
if not ('public uint MasterGuildId { get { return FealtyGuild != 0 ? FealtyGuild : Id; } }' in guild
  and 'public static Structures.Guild GetGuild(uint id)' in manager
  and 'public uint GuildId { get { return GuildAttribute.GuildId; } }' in player):
 raise SystemExit('FAIL authoritative guild/member contract changed')
text=src.read_text(encoding='utf-8-sig')
signature='public static bool ValidTarget(Entity attacker, Entity attacked)'
def method_block(source,from_index=0):
 start=source.index(signature,from_index)
 brace=source.index('{',start)
 level=0
 for k in range(brace,len(source)):
  if source[k]=='{':level+=1
  elif source[k]=='}':
   level-=1
   if level==0:return start,k+1,source[start:k+1]
 raise ValueError('Unbalanced ValidTarget')
begin,end,current=method_block(text)
existing='''                        if (GuildWar.CurrentWinner.Id == main.GuildId)
                            return false;'''
# source might have no 24-space indent? identify exact normalized stanza from actual previous code
key='if (main.GuildId != 0 && GuildWar.CurrentWinner.Id == main.GuildId)'
if current.count(key)!=1:raise SystemExit('FAIL T64 winner guard changed')
replacement='''if (main.GuildId != 0)
                        {
                            var winningGuild = GuildWar.CurrentWinner;
                            if (winningGuild.Id == main.GuildId)
                                return false;
                            var memberGuild = GuildManager.GetGuild(main.GuildId);
                            // Membership without a current GuildManager entry is stale.
                            if (memberGuild == null)
                                return false;
                            // The verified fealty/master-guild contract defines this affiliation,
                            // not the cached Player.Guild object or guessed ally semantics.
                            if (memberGuild.MasterGuildId == winningGuild.MasterGuildId)
                                return false;
                        }'''
fixed=current.replace(key+'\n                                return false;',replacement,1)
if fixed==current or fixed.count('memberGuild.MasterGuildId == winningGuild.MasterGuildId')!=1:
 raise SystemExit('FAIL unable to apply bounded guild/fealty guard')
patched=text[:begin]+fixed+text[end:]
prior=(previous/'T64.GuardFixture.cs').read_text(encoding='utf-8-sig')
gfrom='''class Guild {
 public uint Id;
 public bool IsAllied(uint id){return false;}
}'''
gto='''class Guild {
 public uint Id,FealtyGuild;
 public uint MasterGuildId {get {return FealtyGuild != 0 ? FealtyGuild : Id;}}
 public bool IsAllied(uint id){return false;}
}'''
mfrom='static class GuildManager {public static Guild GetGuild(uint id){return null;}}'
mto='''static class GuildManager {
 public static readonly Dictionary<uint,Guild> Records=new Dictionary<uint,Guild>();
 public static Guild GetGuild(uint id){Guild value;return Records.TryGetValue(id,out value)?value:null;}
}'''
if prior.count(gfrom)!=1 or prior.count(mfrom)!=1:raise SystemExit('FAIL fixture stubs changed')
fixture=prior.replace(gfrom,gto).replace(mfrom,mto)
loc=fixture.index('static class OriginalTarget {')
first,stop,_=method_block(fixture,loc)
fixture=fixture[:first]+current+fixture[stop:]
loc=fixture.index('static class PatchedTarget {')
first,stop,_=method_block(fixture,loc)
fixture=fixture[:first]+fixed+fixture[stop:]
fixture=fixture[:fixture.index('static class Fixtures {')]+r'''static class Fixtures {
 static int pass,fail;
 static Player Player(uint guildId,uint map=1038,Guild cached=null) {
  return new Player{UID=100,GuildId=guildId,Guild=cached,MapID=map,
     Map=new WorldMap{ID=map},AttackMode=PkMode.Pk,Name="Attacker",Spouse="NONE"};
 }
 static SOB Flag(){return new SOB{UID=300};}
 static void Assert(string name,Player attacker,SOB target,bool oldExpected,bool newExpected) {
  bool legacy=OriginalTarget.ValidTarget(attacker,target);
  bool actual=PatchedTarget.ValidTarget(attacker,target);
  if(legacy==oldExpected && actual==newExpected){pass++;}
  else{fail++;Console.WriteLine("FAIL "+name+" before="+legacy+" new="+actual);}
 }
 static void Reset(Guild winner){
  GuildWar.CurrentWinner=winner;GuildManager.Records.Clear();
 }
 static int Main(){
  var winner=new Guild{Id=900};
  Reset(winner);GuildManager.Records[900]=winner;
  Assert("winner_identity_denied",Player(900,1038,winner),Flag(),false,false);
  Assert("winner_stale_cache_denied",Player(900,1038,new Guild{Id=900}),Flag(),false,false);
  var sub=new Guild{Id=901,FealtyGuild=900};
  Reset(winner);GuildManager.Records[901]=sub;
  Assert("direct_fealty_child_denied",Player(901,1038,new Guild{Id=999}),Flag(),true,false);
  var childWinner=new Guild{Id=901,FealtyGuild=900};
  Reset(childWinner);GuildManager.Records[902]=new Guild{Id=902,FealtyGuild=900};
  Assert("sibling_fealty_denied",Player(902),Flag(),true,false);
  Reset(winner);
  Assert("stale_nonzero_membership_denied",Player(901),Flag(),true,false);
  Reset(winner);GuildManager.Records[902]=new Guild{Id=902};
  Assert("independent_guild_allowed",Player(902),Flag(),true,true);
  Reset(winner);
  Assert("unguilded_allowed",Player(0),Flag(),true,true);
  Reset(null);
  Assert("no_winner_allowed",Player(901),Flag(),true,true);
  Reset(winner);
  Assert("other_map_unaffected",Player(901,1002),Flag(),true,true);
  Reset(winner);var ctf=Player(901,2060);ctf.CtfTeam=new CtfTeam();
  var own=Flag();ctf.CtfTeam.Flag=own;
  Assert("ctf_own_flag_still_denied",ctf,own,false,false);
  Console.WriteLine("T65_ASSERTIONS="+pass+"/"+(pass+fail));
  Console.WriteLine("GUILD_MANAGER_MEMBERSHIP_ID_AND_FEALTY");
  return fail==0?0:1;
 }
}
'''
if fixture.count(signature)!=2:raise SystemExit('FAIL fixture requires two exact source methods')
rsp=(previous/'Game.rsp').read_text(encoding='utf-8-sig')
oldinp='"'+str(previous/'Handler.cs')+'"'
newinp='"'+str(stage/'Handler.cs')+'"'
oldout='"'+str(previous/'Build'/'Albetros.Game.exe')+'"'
newout='"'+str(stage/'Build'/'Albetros.Game.exe')+'"'
if rsp.count(oldinp)!=1 or rsp.count(oldout)!=1:raise SystemExit('FAIL cumulative Game.rsp drift')
rsp=rsp.replace(oldinp,newinp).replace(oldout,newout)
stage.mkdir();(stage/'Build').mkdir()
(stage/'Handler.cs').write_text(patched,encoding='utf-8')
(stage/'T65.GuardFixture.cs').write_text(fixture,encoding='utf-8')
(stage/'Game.rsp').write_text(rsp,encoding='utf-8')
csc=Path(r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe')
fixtureexe=stage/'Build'/'T65.GuardFixture.exe'
p=subprocess.run([str(csc),'/nologo','/target:exe','/warnaserror+','/nowarn:0649',
 '/optimize+','/out:'+str(fixtureexe),str(stage/'T65.GuardFixture.cs')],capture_output=True,text=True)
(stage/'Build'/'T65.FixtureCompile.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode:
 print('FIXTURE_BUILD_FAIL '+(p.stdout+p.stderr)[-650:]);sys.exit(1)
p=subprocess.run([str(fixtureexe)],capture_output=True,text=True)
(stage/'Build'/'T65.GuardFixture.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode or 'T65_ASSERTIONS=10/10' not in p.stdout:
 print('FIXTURE_ASSERT_FAIL '+(p.stdout+p.stderr)[-650:]);sys.exit(1)
gamecsc=Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
p=subprocess.run([str(gamecsc),'/noconfig','@'+str(stage/'Game.rsp')],capture_output=True,text=True)
(stage/'Build'/'T65.GameBuild.log').write_text(p.stdout+p.stderr,encoding='utf-8')
game=stage/'Build'/'Albetros.Game.exe'
if p.returncode or not game.is_file():
 print('GAME_BUILD_FAIL '+(p.stdout+p.stderr)[-650:]);sys.exit(1)
warnings=[x for x in (p.stdout+p.stderr).splitlines() if 'warning CS' in x]
result={'Unit':'T65','Assertions':'10/10','CumulativeBuild':'PASS','Warnings':len(warnings),
        'BeforeSHA256':hashlib.sha256(src.read_bytes()).hexdigest().upper(),
        'AfterSHA256':hashlib.sha256((stage/'Handler.cs').read_bytes()).hexdigest().upper(),
        'GameSHA256':hashlib.sha256(game.read_bytes()).hexdigest().upper(),
        'OriginalClient':'UNCHANGED','LiveServer':'NOT_TOUCHED','Gameplay':'UNVERIFIED'}
(stage/'T65.Result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('T65_BUILD=PASS')
print('T65_ASSERTIONS=10/10')
print('T65_CUMULATIVE_GAME=PASS')
print('T65_WARNINGS='+str(len(warnings)))
print('T65_GAME_SHA256='+result['GameSHA256'])
print('NO_LIVE_PROMOTION')
