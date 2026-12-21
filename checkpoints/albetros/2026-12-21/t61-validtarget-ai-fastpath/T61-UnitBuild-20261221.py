from pathlib import Path
import hashlib, os, re, subprocess, json, sys, shutil

repo = Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
cp = Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
baseline = Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\SPELLTABLE-01\Source\Handlers\Attack\Handler.cs')
rsp_base = cp/'Combat5517-GuildMagicDef'/'Game.rsp'
stage = cp/'T61-PvP-AIGuard-20261221'
game_compiler = Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
fixture_compiler = Path(r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe')
if not baseline.is_file() or not rsp_base.is_file() or not game_compiler.is_file():
    raise SystemExit('FAIL expected source/compiler missing')
status = (repo/'docs'/'STATUS.md').read_text(encoding='utf-8-sig')
if '2. T61 [NEXT]' not in status:
    raise SystemExit('FAIL T61 no longer current')
dirty = subprocess.run(['git','-C',str(repo),'status','--porcelain'],capture_output=True,text=True,check=True).stdout
if dirty.strip():raise SystemExit('FAIL Git worktree not clean')
if stage.exists():raise SystemExit('FAIL T61 stage exists: refuse overwrite')

def method_block(source):
    signature='public static bool ValidTarget(Entity attacker, Entity attacked)'
    pos=source.find(signature)
    if pos<0 or source.find(signature,pos+1)>=0:raise ValueError('ValidTarget signature missing/ambiguous')
    opening=source.find('{',pos)
    depth=0
    for i in range(opening,len(source)):
        if source[i]=='{':depth+=1
        elif source[i]=='}':
            depth-=1
            if depth==0:return source[pos:i+1]
    raise ValueError('Unbalanced ValidTarget method')

original=baseline.read_text(encoding='utf-8-sig')
method=method_block(original)
pattern=re.compile(r'(?m)^([ \t]*)var minor = attacked as Player;[ \t]*\n([ \t]*)#region Tournament Checks')
if len(pattern.findall(method))!=1:raise SystemExit('FAIL target Player cast not unique')
def replace_cast(match):
    indent=match.group(1)
    next_indent=match.group(2)
    return (indent+'var minor = attacked as Player;\n'
            +indent+'// AI has no Player tournament/team state. Preserve legacy deny outcomes\n'
            +indent+'// without throwing NullReferenceException into the per-hit catch.\n'
            +indent+'if (minor == null)\n'
            +indent+'    return main.Tournament != TournamentType.TeamDeathmatch && main.AttackMode == PkMode.Pk;\n'
            +next_indent+'#region Tournament Checks')
new_method=pattern.sub(replace_cast,method,count=1)
if new_method==method or new_method.count('if (minor == null)')!=1:raise SystemExit('FAIL method patch unexpectedly ambiguous')
updated=original.replace(method,new_method,1)
if updated.count('if (minor == null)') < original.count('if (minor == null)')+1:
    raise SystemExit('FAIL source patch not injected exactly once')

stub=r'''using System;
using System.Collections.Generic;
enum StatusType { ReviveProtection }
enum TournamentType { None, TeamDeathmatch, Other }
enum PkMode { Pk, Capture, Peace, Team }
enum Effect1 { BlueName, BlackName }
enum MapTypeFlags { PkDisable }
class WorldMap {
 public uint ID=1002;
 public bool ContainsFlag(MapTypeFlags flag){return false;}
}
class Entity {
 public uint UID, MapID=1002;
 public bool FinishedLogin=true, Alive=true;
 public WorldMap Map=new WorldMap();
 public Dictionary<StatusType,bool> StatusSet=new Dictionary<StatusType,bool>();
 public bool Blue,Black;
 public bool ContainsFlag1(Effect1 flag) {return flag==Effect1.BlueName?Blue:Black;}
}
class AI:Entity {}
class Monster:Entity {public bool Guard;}
class SOB:Entity {}
class CtfTeam { public SOB Flag; }
class Guild {
 public bool IsAllied(uint id){return false;}
}
class Player:Entity {
 public CtfTeam CtfTeam;
 public object EventTeam;
 public TournamentType Tournament;
 public PkMode AttackMode;
 public uint GuildId,MasterGuildId;
 public Guild Guild;
 public string Spouse="", Name="";
 public HashSet<uint> Friends=new HashSet<uint>();
 public object GetFriend(uint uid){return Friends.Contains(uid)?new object():null;}
}
static class Kernel {
 public static readonly Dictionary<uint,WorldMap> CQMAP=new Dictionary<uint,WorldMap>();
 public static readonly HashSet<uint> NoPkMap=new HashSet<uint>();
 public static void WriteLine(string line){}
}
static class GuildManager {public static Guild GetGuild(uint id){return null;}}
static class GuildWar {public static Guild CurrentWinner;}
static class OriginalTarget {
 public static bool IsGuard(Monster m){return m.Guard;}
 /*ORIGINAL_METHOD*/
}
static class PatchedTarget {
 public static bool IsGuard(Monster m){return m.Guard;}
 /*PATCHED_METHOD*/
}
static class Fixtures {
 static int pass=0,fail=0;
 static Player Attacker(PkMode mode,TournamentType tour=TournamentType.None) {
   return new Player {UID=100,AttackMode=mode,Tournament=tour, Name="Attacker",Spouse="NOBODY"};
 }
 static AI Ai(){return new AI{UID=200};}
 static Player Enemy(){return new Player{UID=200,Name="Enemy",Spouse="NONE"};}
 static void Test(string name,Player src,Entity dest,bool expected){
   bool legacy=OriginalTarget.ValidTarget(src,dest);
   bool current=PatchedTarget.ValidTarget(src,dest);
   if(legacy==expected && current==expected){pass++;}
   else{fail++;Console.WriteLine("FAIL "+name+" legacy="+legacy+" patched="+current+" expected="+expected);}
 }
 static int Main(){
   Test("AI_PK",Attacker(PkMode.Pk),Ai(),true);
   Test("AI_TDM_PK",Attacker(PkMode.Pk,TournamentType.TeamDeathmatch),Ai(),false);
   Test("AI_CAPTURE",Attacker(PkMode.Capture),Ai(),false);
   Test("AI_TEAM",Attacker(PkMode.Team),Ai(),false);
   Test("AI_PEACE",Attacker(PkMode.Peace),Ai(),false);
   Test("AI_TDM_TEAM",Attacker(PkMode.Team,TournamentType.TeamDeathmatch),Ai(),false);
   var team=new object();
   var player=Attacker(PkMode.Pk,TournamentType.TeamDeathmatch);player.EventTeam=team;
   var same=Enemy();same.EventTeam=team;
   Test("TDM_SAME_TEAM",player,same,false);
   var other=Enemy();other.EventTeam=new object();
   Test("TDM_OTHER_TEAM",player,other,true);
   var friends=Attacker(PkMode.Team);friends.Friends.Add(200);
   Test("TEAM_FRIEND_DENIED",friends,Enemy(),false);
   Test("TEAM_UNRELATED_ALLOWED",Attacker(PkMode.Team),Enemy(),true);
   Console.WriteLine("T61_ASSERTIONS="+pass+"/"+(pass+fail));
   Console.WriteLine("T61_SOURCE_EXACT_BRANCH_PARITY");
   return fail==0?0:1;
 }
}
'''
fixture=stub.replace('/*ORIGINAL_METHOD*/',method).replace('/*PATCHED_METHOD*/',new_method)
if '/*PATCHED_METHOD*/' in fixture or '/*ORIGINAL_METHOD*/' in fixture:
    raise SystemExit('FAIL fixture source substitution')

rsp=rsp_base.read_text(encoding='utf-8-sig')
old_source='"'+str(baseline)+'"'
new_source='"'+str(stage/'Handler.cs')+'"'
if rsp.count(old_source)!=1:raise SystemExit('FAIL cumulative Game.rsp source not exactly one')
old_output = '"'+str(cp/'Combat5517-GuildMagicDef'/'Build'/'Albetros.Game.exe')+'"'
new_output = '"'+str(stage/'Build'/'Albetros.Game.exe')+'"'
if rsp.count(old_output)!=1:raise SystemExit('FAIL cumulative Game.rsp output drift')
rsp = rsp.replace(old_source,new_source).replace(old_output,new_output)

stage.mkdir()
(stage/'Build').mkdir()
(stage/'Handler.cs').write_text(updated,encoding='utf-8')
(stage/'ValidTarget.Original.txt').write_text(method+'\n',encoding='utf-8')
(stage/'ValidTarget.Patched.txt').write_text(new_method+'\n',encoding='utf-8')
(stage/'T61.GuardFixture.cs').write_text(fixture,encoding='utf-8')
(stage/'Game.rsp').write_text(rsp,encoding='utf-8')
fixture_path=stage/'Build'/'T61.GuardFixture.exe'
fixture_cmd=[str(fixture_compiler),'/nologo','/target:exe','/optimize+','/warnaserror+','/nowarn:0649',
              '/out:'+str(fixture_path),str(stage/'T61.GuardFixture.cs')]
p1=subprocess.run(fixture_cmd,capture_output=True,text=True)
(stage/'Build'/'T61.FixtureCompile.log').write_text(p1.stdout+p1.stderr,encoding='utf-8')
if p1.returncode:
    print('FIXTURE_BUILD_FAILED='+(p1.stderr+p1.stdout)[-600:])
    sys.exit(1)
p2=subprocess.run([str(fixture_path)],capture_output=True,text=True)
(stage/'Build'/'T61.GuardFixture.log').write_text(p2.stdout+p2.stderr,encoding='utf-8')
if p2.returncode or 'T61_ASSERTIONS=10/10' not in p2.stdout:
    print('FIXTURE_TEST_FAILED='+(p2.stdout+p2.stderr)[-600:])
    sys.exit(1)
game_cmd=[str(game_compiler),'/noconfig','@'+str(stage/'Game.rsp')]
p3=subprocess.run(game_cmd,capture_output=True,text=True)
(stage/'Build'/'T61.GameBuild.log').write_text(p3.stdout+p3.stderr,encoding='utf-8')
exe=stage/'Build'/'Albetros.Game.exe'
if p3.returncode or not exe.is_file():
    print('GAME_BUILD_FAILED='+str(p3.returncode)+' '+(p3.stderr+p3.stdout)[-1000:])
    sys.exit(1)
warning_lines=[line for line in (p3.stdout+p3.stderr).splitlines() if 'warning CS' in line]
result={
 'Unit':'T61',
 'Source':str(baseline),'BaselineSHA256':hashlib.sha256(baseline.read_bytes()).hexdigest().upper(),
 'PatchFile':str(stage/'Handler.cs'),
 'PatchSHA256':hashlib.sha256((stage/'Handler.cs').read_bytes()).hexdigest().upper(),
 'OriginalMethodSHA256':hashlib.sha256(method.encode()).hexdigest().upper(),
 'PatchedMethodSHA256':hashlib.sha256(new_method.encode()).hexdigest().upper(),
 'UnitBuild':'PASS','Assertions':'10/10','CumulativeGameBuild':'PASS',
 'GameSHA256':hashlib.sha256(exe.read_bytes()).hexdigest().upper(),
 'GameBuildWarnings':len(warning_lines),
 'RuntimePromotion':'NOT_EXECUTED',
 'LiveGameplay':'UNVERIFIED',
 'NetSQL':'NOT_TOUCHED',
}
(stage/'T61.Result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('T61_FIXTURE_BUILD=PASS')
print('T61_ASSERTIONS=10/10')
print('T61_GAME_BUILD=PASS')
print('T61_BUILD_WARNINGS='+str(len(warning_lines)))
print('T61_GAME_SHA='+result['GameSHA256'])
print('T61_ISOLATED_NO_PROMOTION=PASS')
