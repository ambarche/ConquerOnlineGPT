from pathlib import Path
import hashlib,json,re,subprocess,sys

repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
previous=cp/'T65-GuildWarAffiliation-20261221'
stage=cp/'T66-GuildRegistry-20261221'
base=Path(r'D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Managers\GuildManager.cs')
if stage.exists():raise SystemExit('FAIL T66 stage already exists')
if '2. T66 [NEXT]' not in (repo/'docs'/'STATUS.md').read_text(encoding='utf-8-sig'):raise SystemExit('FAIL T66 not NEXT')
if subprocess.run(['git','-C',str(repo),'status','--porcelain'],capture_output=True,text=True,check=True).stdout.strip():raise SystemExit('FAIL working tree not clean')
source=base.read_text(encoding='utf-8-sig')
replacements={
 'using System.Collections.Generic;\n':'using System.Collections.Generic;\nusing System.Collections.Concurrent;\n',
 'private static readonly IDictionary<uint, Structures.Guild> _guilds;':'private static readonly ConcurrentDictionary<uint, Structures.Guild> _guilds;',
 '_guilds = new Dictionary<uint, Structures.Guild>();':'_guilds = new ConcurrentDictionary<uint, Structures.Guild>();',
 '_guilds.Add(guild.Id, guild);':'if (!_guilds.TryAdd(guild.Id, guild))\n                    throw new InvalidOperationException("Duplicate guild ID in registry.");',
 'if (id == 0 || !_guilds.ContainsKey(id)) return null;\n            return _guilds[id];':'Structures.Guild guild;\n            return id != 0 && _guilds.TryGetValue(id, out guild) ? guild : null;',
 'return _guilds.Values.Where(predicate);':'return _guilds.Values.Where(predicate).ToArray();',
 'var masterGuild = _guilds[guildId];\n            masterGuild.DeleteFlag = true;':'var masterGuild = GetGuild(guildId);\n            if (masterGuild == null) return false;\n            masterGuild.DeleteFlag = true;',
 '_guilds.Remove(guildId);':'Structures.Guild removedGuild;\n                _guilds.TryRemove(guildId, out removedGuild);',
}
patched=source
for old,new in replacements.items():
 count=patched.count(old)
 expected=2 if old=='_guilds.Add(guild.Id, guild);' else 1
 if count!=expected:raise SystemExit('FAIL registry source drift '+old[:45]+' count='+str(count))
 patched=patched.replace(old,new)
if patched.count('ConcurrentDictionary<uint, Structures.Guild>')!=2:raise SystemExit('FAIL concurrent dictionary shape')
if patched.count('TryAdd(guild.Id, guild)')!=2 or patched.count('TryRemove(guildId, out removedGuild)')!=1:raise SystemExit('FAIL atomic write guard missing')
if '_guilds[guildId]' in patched:raise SystemExit('FAIL unsafe guild indexer still present')
# Compile exact new GetGuild, GetGuildByName and Select member methods as C# fixture, not analogues.
def method(code,signature):
 i=code.index(signature)
 j=code.index('{',i)
 depth=0
 for k in range(j,len(code)):
  if code[k]=='{':depth+=1
  elif code[k]=='}':
   depth-=1
   if depth==0:return code[i:k+1]
 raise RuntimeError('Unbalanced source method')
get=method(patched,'public static Structures.Guild GetGuild(uint id)')
byname=method(patched,'public static Structures.Guild GetGuildByName(string name)')
select=method(patched,'public static IEnumerable<Structures.Guild> Select(Func<Structures.Guild, bool> predicate)')
fixture=r'''using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace Albetros.Game.Structures {
 public sealed class Guild {public uint Id;public string Name;public uint FealtyGuild;}
}
namespace Albetros.Game.Managers {
 public static class GuildManager {
  private static readonly ConcurrentDictionary<uint,Albetros.Game.Structures.Guild> _guilds=
       new ConcurrentDictionary<uint,Albetros.Game.Structures.Guild>();
  /*GET*/
  /*NAME*/
  /*SELECT*/
  internal static bool Add(Albetros.Game.Structures.Guild g){return _guilds.TryAdd(g.Id,g);}
  internal static bool Remove(uint id,out Albetros.Game.Structures.Guild g){return _guilds.TryRemove(id,out g);}
  internal static void Reset(){foreach(uint id in _guilds.Keys){Albetros.Game.Structures.Guild g;_guilds.TryRemove(id,out g);}}
 }
}
class Tests {
 static int pass,fail;
 static void Assert(string name,bool ok) {if(ok){pass++;}else{fail++;Console.WriteLine("FAIL "+name);}}
 static Albetros.Game.Structures.Guild Guild(uint id,string name="G"){return new Albetros.Game.Structures.Guild{Id=id,Name=name};}
 static int Main(){
  var gm=typeof(Albetros.Game.Managers.GuildManager);
  var init=Albetros.Game.Managers.GuildManager.GetGuild(0);
  Assert("zero_id_rejected",init==null);
  Assert("missing_id_null",Albetros.Game.Managers.GuildManager.GetGuild(100)==null);
  var first=Guild(100,"first");Albetros.Game.Managers.GuildManager.Add(first);
  Assert("existing_id_identity",Object.ReferenceEquals(first,Albetros.Game.Managers.GuildManager.GetGuild(100)));
  Assert("name_resolution",Object.ReferenceEquals(first,Albetros.Game.Managers.GuildManager.GetGuildByName("first")));
  var second=Guild(200,"second");Albetros.Game.Managers.GuildManager.Add(second);
  Assert("filtered_select",Albetros.Game.Managers.GuildManager.Select(g=>g.Id==200).Single().Id==200);
  var snapshot=Albetros.Game.Managers.GuildManager.Select(g=>true);
  Albetros.Game.Structures.Guild removed;Albetros.Game.Managers.GuildManager.Remove(200,out removed);
  Assert("select_snapshot_stable",snapshot.Count()==2 && snapshot.Any(g=>g.Id==200));
  Assert("duplicate_add_rejected",!Albetros.Game.Managers.GuildManager.Add(Guild(100,"duplicate")));
  Assert("atomic_remove",Albetros.Game.Managers.GuildManager.Remove(100,out removed) &&
       Object.ReferenceEquals(removed,first) && Albetros.Game.Managers.GuildManager.GetGuild(100)==null);
  Exception concurrencyError=null;
  try {Parallel.For(0,4000,i=>{
    uint id=(uint)(300+(i%37));
    if(i%3==0){Albetros.Game.Managers.GuildManager.Add(Guild(id));}
    if(i%3==1){Albetros.Game.Structures.Guild dropped;Albetros.Game.Managers.GuildManager.Remove(id,out dropped);}
    if(i%3==2){var g=Albetros.Game.Managers.GuildManager.GetGuild(id);
      foreach(var x in Albetros.Game.Managers.GuildManager.Select(v=>v.Id>0)) {uint ignored=x.Id;}
    }
  });}catch(Exception e){concurrencyError=e;}
  Assert("concurrent_reads_mutations_no_exceptions",concurrencyError==null);
  Albetros.Game.Managers.GuildManager.Reset();
  int acquired=0;Parallel.For(0,1000,i=>{if(Albetros.Game.Managers.GuildManager.Add(Guild(888,"race")))Interlocked.Increment(ref acquired);});
  Assert("concurrent_single_winner_insert",acquired==1);
  Console.WriteLine("T66_ASSERTIONS="+pass+"/"+(pass+fail));
  Console.WriteLine("SOURCE_EXACT_GET_SELECT_CONCURRENCY");
  return fail==0?0:1;
 }
}
'''
fixture=fixture.replace('/*GET*/',get).replace('/*NAME*/',byname).replace('/*SELECT*/',select)
if '/*GET*/' in fixture or fixture.count('public static Structures.Guild GetGuild(uint id)')!=1:raise SystemExit('FAIL fixture generation')
rsp=(previous/'Game.rsp').read_text(encoding='utf-8-sig')
old_src='"'+str(base)+'"';new_src='"'+str(stage/'GuildManager.cs')+'"'
old_exe='"'+str(previous/'Build'/'Albetros.Game.exe')+'"'
new_exe='"'+str(stage/'Build'/'Albetros.Game.exe')+'"'
if rsp.count(old_src)!=1 or rsp.count(old_exe)!=1:raise SystemExit('FAIL cumulative RSP path drift')
rsp=rsp.replace(old_src,new_src).replace(old_exe,new_exe)
stage.mkdir();(stage/'Build').mkdir()
(stage/'GuildManager.cs').write_text(patched,encoding='utf-8')
(stage/'T66.RegistryFixture.cs').write_text(fixture,encoding='utf-8')
(stage/'Game.rsp').write_text(rsp,encoding='utf-8')
csc=Path(r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe')
test_exe=stage/'Build'/'T66.RegistryFixture.exe'
p=subprocess.run([str(csc),'/nologo','/target:exe','/warnaserror+','/nowarn:0649',
 '/optimize+','/out:'+str(test_exe),str(stage/'T66.RegistryFixture.cs')],capture_output=True,text=True)
(stage/'Build'/'T66.FixtureCompile.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode:print('FIXTURE_BUILD_FAIL '+(p.stdout+p.stderr)[-650:]);sys.exit(1)
p=subprocess.run([str(test_exe)],capture_output=True,text=True)
(stage/'Build'/'T66.RegistryFixture.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode or 'T66_ASSERTIONS=10/10' not in p.stdout:
 print('FIXTURE_ASSERT_FAIL '+(p.stdout+p.stderr)[-650:]);sys.exit(1)
game_csc=Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
p=subprocess.run([str(game_csc),'/noconfig','@'+str(stage/'Game.rsp')],capture_output=True,text=True)
(stage/'Build'/'T66.GameBuild.log').write_text(p.stdout+p.stderr,encoding='utf-8')
exe=stage/'Build'/'Albetros.Game.exe'
if p.returncode or not exe.is_file():
 print('GAME_BUILD_FAIL '+(p.stdout+p.stderr)[-1000:]);sys.exit(1)
warnings=[v for v in (p.stdout+p.stderr).splitlines() if 'warning CS' in v]
result={'Unit':'T66','Assertions':'10/10','CumulativeBuild':'PASS','Warnings':len(warnings),
 'SourceBaselineSHA256':hashlib.sha256(base.read_bytes()).hexdigest().upper(),
 'SourcePatchedSHA256':hashlib.sha256((stage/'GuildManager.cs').read_bytes()).hexdigest().upper(),
 'GameSHA256':hashlib.sha256(exe.read_bytes()).hexdigest().upper(),
 'ActiveServer':'NOT_TOUCHED','OriginalClient':'UNCHANGED','DB':'NOT_TOUCHED','LiveRaceStress':'UNVERIFIED'}
(stage/'T66.Result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('T66_BUILD=PASS')
print('T66_ASSERTIONS=10/10')
print('T66_CUMULATIVE_GAME=PASS')
print('T66_WARNINGS='+str(len(warnings)))
print('T66_GAME_SHA256='+result['GameSHA256'])
print('NO_LIVE_PROMOTION')
