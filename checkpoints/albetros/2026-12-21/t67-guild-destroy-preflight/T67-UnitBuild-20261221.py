from pathlib import Path
import hashlib,json,subprocess,sys

repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
prev=cp/'T66-GuildRegistry-20261221'
stage=cp/'T67-GuildDestroy-20261221'
source=prev/'GuildManager.cs'
if stage.exists():raise SystemExit('FAIL T67 stage already exists')
if '2. T67 [NEXT]' not in (repo/'docs'/'STATUS.md').read_text(encoding='utf-8-sig'):
 raise SystemExit('FAIL T67 no longer NEXT')
if subprocess.run(['git','-C',str(repo),'status','--porcelain'],capture_output=True,text=True,check=True).stdout.strip():
 raise SystemExit('FAIL Git working tree dirty')
code=source.read_text(encoding='utf-8-sig')
def extract_method(source,signature,start=0):
 p=source.index(signature,start)
 b=source.index('{',p);depth=0
 for i in range(b,len(source)):
  if source[i]=='{':depth+=1
  elif source[i]=='}':
   depth-=1
   if depth==0:return p,i+1,source[p:i+1]
 raise RuntimeError('Unbalanced method: '+signature)
signature='public static bool DestroyGuild(uint guildId, uint targetId)'
a,b,original=extract_method(code,signature)
replacement=r'''private static bool TryCollectDestroyOrder(uint guildId,
            HashSet<uint> visiting, HashSet<uint> visited, List<uint> order)
        {
            if (guildId == 0 || visited.Contains(guildId) || !visiting.Add(guildId))
                return false;
            var guild = GetGuild(guildId);
            if (guild == null)
                return false;
            // Snapshot and deterministic child ordering: validate the entire tree first.
            foreach (var child in _guilds.Values
                .Where(g => g != null && g.FealtyGuild == guildId)
                .OrderBy(g => g.Id).ToArray())
            {
                if (!TryCollectDestroyOrder(child.Id, visiting, visited, order))
                    return false;
            }
            visiting.Remove(guildId);
            visited.Add(guildId);
            order.Add(guildId);
            return true;
        }

        public static bool DestroyGuild(uint guildId, uint targetId)
        {
            if (guildId == 0)
                return false;

            var order = new List<uint>();
            if (!TryCollectDestroyOrder(guildId, new HashSet<uint>(), new HashSet<uint>(), order))
                return false;
            // Reject a missing destination and a destination scheduled for deletion,
            // before any SaveInfo(), membership change or broadcast is performed.
            if (targetId != 0 && (GetGuild(targetId) == null || order.Contains(targetId)))
                return false;

            foreach (var id in order)
            {
                var guild = GetGuild(id);
                if (guild == null)
                    return false;
                guild.DeleteFlag = true;
                guild.SaveInfo();
                UserManager.BroadcastMsg(string.Format("Guild {0} has been terminated.", guild.Name));
                UserManager.BroadcastMsg(GuildPacket.Create(GuildAction.DestroySyndicate, id, 0));
                foreach (var user in UserManager.Select(p => p != null && p.GuildAttribute.GuildId == id))
                {
                    if (targetId == 0)
                        user.GuildAttribute.LeaveGuild(false, false);
                    else
                        user.GuildAttribute.SetIdRank(targetId, GuildRank.Member, false);
                }
                Structures.Guild removedGuild;
                _guilds.TryRemove(id, out removedGuild);
            }
            return true;
        }'''
if code.count(original)!=1 or 'foreach (var g in _guilds.Values)' not in original:
 raise SystemExit('FAIL previous GuildManager DestroyGuild shape changed')
patched=code[:a]+replacement+code[b:]
if patched.count('TryCollectDestroyOrder(')!=3 or patched.count('public static bool DestroyGuild(')!=1:
 raise SystemExit('FAIL T67 helper shape changed')
# Source-exact fixture: helper, DestroyGuild, and T66 GetGuild extracted literally.
_,_,getter=extract_method(patched,'public static Structures.Guild GetGuild(uint id)')
_,_,helper=extract_method(patched,'private static bool TryCollectDestroyOrder(')
_,_,destroy=extract_method(patched,signature)
stub=r'''using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
namespace Albetros.Core.Enum { public enum GuildRank { Member } }
namespace Albetros.Game.Packet {
 public enum GuildAction { DestroySyndicate }
 public static class GuildPacket {
  public static object Create(GuildAction action,uint id,uint data){return "packet:"+id;}
 }
}
namespace Albetros.Game.Structures {
 public sealed class Guild {
  public uint Id,FealtyGuild;public string Name="Guild";public bool DeleteFlag;
  public void SaveInfo(){Tests.Events.Add("save:"+Id);}
 }
 public sealed class GuildAttribute {
  public uint GuildId;public GuildAttribute(uint id){GuildId=id;}
  public bool LeaveGuild(bool del,bool sync){Tests.Events.Add("leave:"+GuildId);GuildId=0;return true;}
  public bool SetIdRank(uint id,Albetros.Core.Enum.GuildRank rank,bool sync){
   Tests.Events.Add("transfer:"+GuildId+">"+id);GuildId=id;return true;
  }
 }
 public sealed class Player {
  public GuildAttribute GuildAttribute;
  public Player(uint guildId){GuildAttribute=new GuildAttribute(guildId);}
 }
}
namespace Albetros.Game.Managers {
 using Albetros.Core.Enum;
 using Albetros.Game.Packet;
 public static class UserManager {
  public static readonly List<Structures.Player> Users=new List<Structures.Player>();
  public static void BroadcastMsg(object message){Tests.Events.Add("broadcast");}
  public static IEnumerable<Structures.Player> Select(Func<Structures.Player,bool> p){
   return Users.Where(p).ToArray();
  }
 }
 public static class GuildManager {
  private static readonly ConcurrentDictionary<uint,Structures.Guild> _guilds=
      new ConcurrentDictionary<uint,Structures.Guild>();
  /*GET*/
  /*COLLECT*/
  /*DESTROY*/
  public static void Seed(Structures.Guild guild){_guilds.TryAdd(guild.Id,guild);}
  public static void Reset(){
   foreach(uint key in _guilds.Keys){Structures.Guild removed;_guilds.TryRemove(key,out removed);}
   UserManager.Users.Clear();Tests.Events.Clear();
  }
 }
}
static class Tests {
 public static readonly List<string> Events=new List<string>();
 static int pass=0,fail=0;
 static Albetros.Game.Structures.Guild G(uint id,uint parent=0){
  return new Albetros.Game.Structures.Guild{Id=id,FealtyGuild=parent,Name="guild"+id};
 }
 static void Assert(string name,bool ok) {
  if(ok)pass++;else{fail++;Console.WriteLine("FAIL "+name);}
 }
 static void SeedTree(){
  Albetros.Game.Managers.GuildManager.Seed(G(100));
  Albetros.Game.Managers.GuildManager.Seed(G(101,100));
  Albetros.Game.Managers.GuildManager.Seed(G(102,101));
  Albetros.Game.Managers.GuildManager.Seed(G(200));
 }
 static int Main(){
  var gm=typeof(Albetros.Game.Managers.GuildManager);
  Albetros.Game.Managers.GuildManager.Reset();
  Assert("reject_zero_source",!Albetros.Game.Managers.GuildManager.DestroyGuild(0,0));
  Assert("reject_missing_source",!Albetros.Game.Managers.GuildManager.DestroyGuild(777,0)
      && Events.Count==0);
  Albetros.Game.Managers.GuildManager.Reset();SeedTree();
  Assert("reject_missing_transfer_target_before_effects",
      !Albetros.Game.Managers.GuildManager.DestroyGuild(100,999) && Events.Count==0
      && Albetros.Game.Managers.GuildManager.GetGuild(100)!=null);
  Albetros.Game.Managers.GuildManager.Reset();SeedTree();
  Assert("reject_destination_descendant_before_effects",
      !Albetros.Game.Managers.GuildManager.DestroyGuild(100,101) && Events.Count==0);
  Albetros.Game.Managers.GuildManager.Reset();SeedTree();
  Assert("reject_destination_self_before_effects",
      !Albetros.Game.Managers.GuildManager.DestroyGuild(100,100) && Events.Count==0);
  Albetros.Game.Managers.GuildManager.Reset();
  Albetros.Game.Managers.GuildManager.Seed(G(100,101));
  Albetros.Game.Managers.GuildManager.Seed(G(101,100));
  Assert("reject_cycle_before_effects",
      !Albetros.Game.Managers.GuildManager.DestroyGuild(100,0) && Events.Count==0);
  Albetros.Game.Managers.GuildManager.Reset();SeedTree();
  var a=new Albetros.Game.Structures.Player(100);
  var b=new Albetros.Game.Structures.Player(101);
  var c=new Albetros.Game.Structures.Player(102);
  Albetros.Game.Managers.UserManager.Users.AddRange(new[]{a,b,c});
  bool deleted=Albetros.Game.Managers.GuildManager.DestroyGuild(100,200);
  string saves=string.Join(",",Events.Where(x=>x.StartsWith("save:")));
  Assert("valid_descendant_first_order",deleted && saves=="save:102,save:101,save:100");
  Assert("transfer_all_members_to_valid_destination",
      a.GuildAttribute.GuildId==200 && b.GuildAttribute.GuildId==200
      && c.GuildAttribute.GuildId==200);
  Assert("remove_subtree_keep_independent",
      Albetros.Game.Managers.GuildManager.GetGuild(100)==null
      && Albetros.Game.Managers.GuildManager.GetGuild(101)==null
      && Albetros.Game.Managers.GuildManager.GetGuild(102)==null
      && Albetros.Game.Managers.GuildManager.GetGuild(200)!=null);
  Albetros.Game.Managers.GuildManager.Reset();
  Albetros.Game.Managers.GuildManager.Seed(G(123));
  var member=new Albetros.Game.Structures.Player(123);
  Albetros.Game.Managers.UserManager.Users.Add(member);
  Assert("delete_without_destination_leaves_guild",
      Albetros.Game.Managers.GuildManager.DestroyGuild(123,0)
      && member.GuildAttribute.GuildId==0);
  Console.WriteLine("T67_ASSERTIONS="+pass+"/"+(pass+fail));
  Console.WriteLine("GUILD_DESTROY_PREFLIGHT_SOURCE_EXACT");
  return fail==0?0:1;
 }
}
'''
fixture=stub.replace('/*GET*/',getter).replace('/*COLLECT*/',helper).replace('/*DESTROY*/',destroy)
if any(x in fixture for x in ('/*GET*/','/*COLLECT*/','/*DESTROY*/')):raise SystemExit('FAIL fixture marker remains')
rsp=(prev/'Game.rsp').read_text(encoding='utf-8-sig')
old_source='"'+str(source)+'"'
new_source='"'+str(stage/'GuildManager.cs')+'"'
old_bin='"'+str(prev/'Build'/'Albetros.Game.exe')+'"'
new_bin='"'+str(stage/'Build'/'Albetros.Game.exe')+'"'
if rsp.count(old_source)!=1 or rsp.count(old_bin)!=1:raise SystemExit('FAIL cumulative Game.rsp changed')
rsp=rsp.replace(old_source,new_source).replace(old_bin,new_bin)
stage.mkdir();(stage/'Build').mkdir()
(stage/'GuildManager.cs').write_text(patched,encoding='utf-8')
(stage/'T67.DestroyFixture.cs').write_text(fixture,encoding='utf-8')
(stage/'Game.rsp').write_text(rsp,encoding='utf-8')
test_csc=Path(r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe')
test_exe=stage/'Build'/'T67.DestroyFixture.exe'
p=subprocess.run([str(test_csc),'/nologo','/target:exe','/warnaserror+','/nowarn:0649',
 '/optimize+','/out:'+str(test_exe),str(stage/'T67.DestroyFixture.cs')],capture_output=True,text=True)
(stage/'Build'/'T67.FixtureCompile.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode:print('FIXTURE_COMPILE_FAILED '+(p.stdout+p.stderr)[-800:]);sys.exit(1)
p=subprocess.run([str(test_exe)],capture_output=True,text=True)
(stage/'Build'/'T67.DestroyFixture.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode or 'T67_ASSERTIONS=10/10' not in p.stdout:
 print('FIXTURE_ASSERTIONS_FAILED '+(p.stdout+p.stderr)[-800:]);sys.exit(1)
csc=Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
p=subprocess.run([str(csc),'/noconfig','@'+str(stage/'Game.rsp')],capture_output=True,text=True)
(stage/'Build'/'T67.GameBuild.log').write_text(p.stdout+p.stderr,encoding='utf-8')
exe=stage/'Build'/'Albetros.Game.exe'
if p.returncode or not exe.is_file():
 print('CUMULATIVE_GAME_BUILD_FAILED '+(p.stdout+p.stderr)[-1000:]);sys.exit(1)
warnings=[line for line in (p.stdout+p.stderr).splitlines() if 'warning CS' in line]
result={'Unit':'T67','Assertions':'10/10','CumulativeBuild':'PASS','Warnings':len(warnings),
 'PreviousSourceSHA256':hashlib.sha256(source.read_bytes()).hexdigest().upper(),
 'PatchedSourceSHA256':hashlib.sha256((stage/'GuildManager.cs').read_bytes()).hexdigest().upper(),
 'GameSHA256':hashlib.sha256(exe.read_bytes()).hexdigest().upper(),
 'ActiveServer':'NOT_TOUCHED','DB':'NOT_TOUCHED','Client':'UNCHANGED','LiveGuildPersistence':'UNVERIFIED'}
(stage/'T67.Result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('T67_GAME_BUILD=PASS')
print('T67_ASSERTIONS=10/10')
print('T67_WARNINGS='+str(len(warnings)))
print('T67_GAME_SHA256='+result['GameSHA256'])
print('T67_NO_LIVE_PROMOTION=YES')
