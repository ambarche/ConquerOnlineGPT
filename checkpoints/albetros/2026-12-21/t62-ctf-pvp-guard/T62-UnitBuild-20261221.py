from pathlib import Path
import hashlib, os, re, subprocess, json, sys

cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
prior=cp/'T61-PvP-AIGuard-20261221'
stage=cp/'T62-CTFPvPGuard-20261221'
source=prior/'Handler.cs'
rsp0=prior/'Game.rsp'
fixture0=prior/'T61.GuardFixture.cs'
base=source.read_text(encoding='utf-8-sig')
if stage.exists():raise SystemExit('FAIL T62 stage already exists')
if '2. T62 [NEXT]' not in (repo/'docs'/'STATUS.md').read_text(encoding='utf-8-sig'):
    raise SystemExit('FAIL T62 queue changed')
if subprocess.run(['git','-C',str(repo),'status','--porcelain'],capture_output=True,text=True,check=True).stdout.strip():
    raise SystemExit('FAIL Git worktree dirty')

def get_method(data):
    mark='public static bool ValidTarget(Entity attacker, Entity attacked)'
    a=data.index(mark)
    b=data.index('{',a)
    depth=0
    for j in range(b,len(data)):
        if data[j]=='{':depth+=1
        elif data[j]=='}':
            depth-=1
            if depth==0:return data[a:j+1]
    raise ValueError('Unclosed method')

method=get_method(base)
# Security gap: enabled CTF map immediately returned true, skipping revival
# protection, NoPKMap and event-team checks. Retain CTF opponent PK exemption
# but evaluate generic safety guards and Tournament teammate guard first.
main_rx=r'var main = attacker as Player;'
if method.count(main_rx)!=1:raise SystemExit('FAIL main block ambiguous')
fixed=method.replace(main_rx,main_rx+'\n                bool ctfOpposingPlayer = false;',1)
rx=r'if \(Kernel\.CQMAP\.ContainsKey\(attacker\.MapID\)\)\s*\{\s*return \(!Kernel\.CQMAP\[attacker\.MapID\]\.ContainsFlag\(MapTypeFlags\.PkDisable\)\);\s*\}'
repl=('if (Kernel.CQMAP.ContainsKey(attacker.MapID))\n'
      '                        {\n'
      '                            if (Kernel.CQMAP[attacker.MapID].ContainsFlag(MapTypeFlags.PkDisable))\n'
      '                                return false;\n'
      '                            ctfOpposingPlayer = true;\n'
      '                        }')
fixed,n=re.subn(rx,repl,fixed,count=1)
if n!=1:raise SystemExit('FAIL PkDisable early return contract drift')
rx_tournament=r'(#endregion\s*)(switch \(main\.AttackMode\))'
fixed,n=re.subn(rx_tournament,r'\1if (ctfOpposingPlayer) return true;\n                    \2',fixed,count=1)
if n!=1:raise SystemExit('FAIL Tournament/AttackMode boundary missing')
if fixed.count('ctfOpposingPlayer')!=3:raise SystemExit('FAIL ctf boolean count wrong')
updated=base.replace(method,fixed,1)

stub=fixture0.read_text(encoding='utf-8-sig')
if stub.count('public bool ContainsFlag(MapTypeFlags flag){return false;}')!=1:
    raise SystemExit('FAIL existing fixture map lacks standard stub')
stub=stub.replace('public bool ContainsFlag(MapTypeFlags flag){return false;}',
                  'public bool PkDisabled;\n public bool ContainsFlag(MapTypeFlags flag){return PkDisabled && flag==MapTypeFlags.PkDisable;}')
st=stub.index('static class Fixtures {')
stub=stub[:st]+r'''static class Fixtures {
 static int pass,fail;
 static Player Attacker(PkMode pk=PkMode.Peace,TournamentType tournament=TournamentType.None) {
     return new Player{UID=100,MapID=2060,Map=new WorldMap{ID=2060},
          CtfTeam=new CtfTeam(),AttackMode=pk,Tournament=tournament,
          Name="Attacker",Spouse="NONE"};
 }
 static Player Target(){
     return new Player{UID=200,MapID=2060,Map=new WorldMap{ID=2060},
          CtfTeam=new CtfTeam(),Name="Opponent",Spouse="OTHER"};
 }
 static void Assert(string name,Player attacker,Player target,bool oldExpected,bool newExpected){
     bool legacy=OriginalTarget.ValidTarget(attacker,target);
     bool current=PatchedTarget.ValidTarget(attacker,target);
     if(legacy==oldExpected && current==newExpected)pass++;
     else { fail++; Console.WriteLine("FAIL "+name+" legacy="+legacy+" new="+current); }
 }
 static void Reset(bool register=true,bool disable=false){
     Kernel.CQMAP.Clear();Kernel.NoPkMap.Clear();
     if(register)Kernel.CQMAP[2060]=new WorldMap{ID=2060,PkDisabled=disable};
 }
 static int Main() {
     Reset();Assert("ctf_enemy_pk",Attacker(PkMode.Pk),Target(),true,true);
     Reset();Assert("ctf_enemy_peace_override",Attacker(PkMode.Peace),Target(),true,true);
     Reset();var protectedTarget=Target();protectedTarget.StatusSet[StatusType.ReviveProtection]=true;
     Assert("ctf_revive_protection_not_bypassed",Attacker(PkMode.Pk),protectedTarget,true,false);
     Reset();Kernel.NoPkMap.Add(2060);
     Assert("ctf_NoPkMap_not_bypassed",Attacker(PkMode.Pk),Target(),true,false);
     Reset(true,true);Assert("ctf_PkDisable_rejected",Attacker(PkMode.Pk),Target(),false,false);
     Reset();var a=Attacker(PkMode.Pk);var same=Target();same.CtfTeam=a.CtfTeam;
     Assert("ctf_same_team_rejected",a,same,false,false);
     Reset();var a2=Attacker(PkMode.Pk,TournamentType.TeamDeathmatch);
     var t2=Target();var evt=new object();a2.EventTeam=evt;t2.EventTeam=evt;
     Assert("ctf_tdm_same_event_team_rejected",a2,t2,true,false);
     Reset();var a3=Attacker(PkMode.Pk,TournamentType.TeamDeathmatch);
     var t3=Target();a3.EventTeam=new object();t3.EventTeam=new object();
     Assert("ctf_tdm_other_event_team_allowed",a3,t3,true,true);
     Reset(false);Assert("ctf_unregistered_peace_fallback",Attacker(PkMode.Peace),Target(),false,false);
     Reset();var a4=Attacker(PkMode.Pk);a4.Map=new WorldMap{ID=1002};a4.MapID=1002;
     Assert("ordinary_pk_unchanged",a4,Target(),true,true);
     Console.WriteLine("T62_ASSERTIONS="+pass+"/"+(pass+fail));
     Console.WriteLine("T62_CTF_GUARDS_LIVE_UNVERIFIED");
     return fail==0?0:1;
 }
}
'''
original_fixture=get_method(fixture0.read_text(encoding='utf-8-sig'))
# fixture T61 contains two methods; replace each by class-based extraction
start_orig=stub.index('static class OriginalTarget {')
start_patch=stub.index('static class PatchedTarget {')
orig_class=stub[start_orig:start_patch]
if orig_class.count('public static bool ValidTarget')!=1:
    raise SystemExit('FAIL OriginalTarget signature unexpected')
original_from_fixture=get_method(orig_class)
stub=stub.replace(original_from_fixture,method,1)
start_patch=stub.index('static class PatchedTarget {')
patched_from_fixture=get_method(stub[start_patch:])
if stub.count(patched_from_fixture)!=2:
    raise SystemExit('FAIL patched method marker ambiguity')
stub=stub[:start_patch]+stub[start_patch:].replace(patched_from_fixture,fixed,1)
if stub.count('public static bool ValidTarget')!=2:
    raise SystemExit('FAIL fixture method count')

rsp=rsp0.read_text(encoding='utf-8-sig')
old_input='"'+str(prior/'Handler.cs')+'"'
new_input='"'+str(stage/'Handler.cs')+'"'
old_output='"'+str(prior/'Build'/'Albetros.Game.exe')+'"'
new_output='"'+str(stage/'Build'/'Albetros.Game.exe')+'"'
if rsp.count(old_input)!=1 or rsp.count(old_output)!=1:raise SystemExit('FAIL Game.rsp expected previous stage')
rsp=rsp.replace(old_input,new_input).replace(old_output,new_output)
stage.mkdir()
(stage/'Build').mkdir()
(stage/'Handler.cs').write_text(updated,encoding='utf-8')
(stage/'T62.GuardFixture.cs').write_text(stub,encoding='utf-8')
(stage/'Game.rsp').write_text(rsp,encoding='utf-8')

fixture_compiler=Path(r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe')
exe=stage/'Build'/'T62.GuardFixture.exe'
p=subprocess.run([str(fixture_compiler),'/nologo','/target:exe','/warnaserror+','/nowarn:0649',
 '/optimize+','/out:'+str(exe),str(stage/'T62.GuardFixture.cs')],capture_output=True,text=True)
(stage/'Build'/'T62.FixtureCompile.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode:print('FIXTURE_BUILD_FAIL '+(p.stdout+p.stderr)[-650:]);sys.exit(1)
p=subprocess.run([str(exe)],capture_output=True,text=True)
(stage/'Build'/'T62.GuardFixture.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode or 'T62_ASSERTIONS=10/10' not in p.stdout:
    print('FIXTURE_ASSERT_FAIL '+(p.stdout+p.stderr)[-750:]);sys.exit(1)

game_compiler=Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
p=subprocess.run([str(game_compiler),'/noconfig','@'+str(stage/'Game.rsp')],capture_output=True,text=True)
(stage/'Build'/'T62.GameBuild.log').write_text(p.stdout+p.stderr,encoding='utf-8')
game=stage/'Build'/'Albetros.Game.exe'
if p.returncode or not game.is_file():
    print('GAME_BUILD_FAIL '+(p.stdout+p.stderr)[-750:]);sys.exit(1)
warnings=[x for x in (p.stdout+p.stderr).splitlines() if 'warning CS' in x]
result={'Unit':'T62','Fixture':'10/10','GameBuild':'PASS','Warnings':len(warnings),
        'SourceParentSHA256':hashlib.sha256(source.read_bytes()).hexdigest().upper(),
        'SourcePatchSHA256':hashlib.sha256((stage/'Handler.cs').read_bytes()).hexdigest().upper(),
        'GameSHA256':hashlib.sha256(game.read_bytes()).hexdigest().upper(),
        'Client':'UNCHANGED','Runtime':'NOT_STARTED','SQL':'NOT_TOUCHED'}
(stage/'T62.Result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('T62_BUILD=PASS')
print('T62_ASSERTIONS=10/10')
print('T62_CUMULATIVE_GAME=PASS')
print('T62_WARNINGS='+str(len(warnings)))
print('T62_GAME_SHA256='+result['GameSHA256'])
print('NO_PROMOTION=YES')
