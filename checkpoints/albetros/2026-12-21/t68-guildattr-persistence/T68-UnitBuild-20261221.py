from pathlib import Path
import hashlib,json,subprocess,sys

repo=Path(r'D:\CQ GPT\ConquerOnlineGPT-CP03')
cp=Path(r'D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\LauncherCandidate\CP03')
prev=cp/'T67-GuildDestroy-20261221'
stage=cp/'T68-GuildAttr-20261221'
guild_source=prev/'GuildManager.cs'
attr_source=Path(r'D:\CQ GPT\Albetros-Validation\ManagedLegacyIntegration-Checkpoint02-20261206\Source\Albetros.Game\Structures\GuildAttr.cs')
if stage.exists():raise SystemExit('FAIL stage exists')
if '2. T68 [NEXT]' not in (repo/'docs'/'STATUS.md').read_text(encoding='utf-8-sig'):raise SystemExit('FAIL status drift')
if subprocess.run(['git','-C',str(repo),'status','--porcelain'],capture_output=True,text=True,check=True).stdout.strip():raise SystemExit('FAIL repo not clean')
guild=guild_source.read_text(encoding='utf-8-sig')
attr=attr_source.read_text(encoding='utf-8-sig')
def method(txt,sig,start=0):
 pos=txt.index(sig,start);br=txt.index('{',pos);level=0
 for i in range(br,len(txt)):
  if txt[i]=='{':level+=1
  elif txt[i]=='}':
   level-=1
   if level==0:return txt[pos:i+1]
 raise RuntimeError('unbalanced '+sig)
leave=method(attr,'public bool LeaveGuild(bool deleteRecord = true, bool synchro = true)')
setrank=method(attr,'public bool SetIdRank(uint guildId, GuildRank rank, bool synchro = true)')
save=method(attr,'public void SaveInfo()')
get=method(guild,'public static Structures.Guild GetGuild(uint id)')
collect=method(guild,'private static bool TryCollectDestroyOrder(')
destroy=method(guild,'public static bool DestroyGuild(uint guildId, uint targetId)')
old_leave='user.GuildAttribute.LeaveGuild(false, false);'
old_set='user.GuildAttribute.SetIdRank(targetId, GuildRank.Member, false);'
if guild.count(old_leave)!=1 or guild.count(old_set)!=1:raise SystemExit('FAIL original destroy calls drift')
old_block='''                    if (targetId == 0)
                        user.GuildAttribute.LeaveGuild(false, false);
                    else
                        user.GuildAttribute.SetIdRank(targetId, GuildRank.Member, false);'''
new_block='''                    if (targetId == 0)
                    {
                        if (!user.GuildAttribute.LeaveGuild(true, false)) return false;
                    }
                    else
                    {
                        if (!user.GuildAttribute.SetIdRank(targetId, GuildRank.Member, false)) return false;
                    }'''
if guild.count(old_block)!=1:raise SystemExit('FAIL DestroyGuild source contract')
patched_guild=guild.replace(old_block,new_block,1)
target='''            {
                _data.GuildId = guildId;'''
if setrank.count(target)!=1:raise SystemExit('FAIL SetIdRank method drift')
fixedrank=setrank.replace(target,'''            {
                // Never dereference a departed member or assign a missing guild.
                if (_data == null || guildId == 0 || GuildManager.GetGuild(guildId) == null)
                    return false;
                _data.GuildId = guildId;''',1)
if fixedrank==setrank:raise SystemExit('FAIL SetIdRank patch no-op')
patched_attr=attr.replace(setrank,fixedrank,1)
fixture=r'''using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Albetros.Game.Managers;
namespace Albetros.Core.Enum { public enum GuildRank { Member } }
namespace Albetros.Game.Packet {
 public enum GuildAction { DestroySyndicate }
 public static class GuildPacket {
  public static object Create(GuildAction action,uint id,uint data){return id;}
 }
}
namespace Albetros.Game {
 public static class ServerDatabase {
  public static readonly ContextObject Context=new ContextObject();
 }
 public sealed class ContextObject {
  public readonly Table GuildAttributes=new Table();
 }
 public sealed class Table {
  public readonly Dictionary<uint,Structures.DbGuildAttr> Rows=new Dictionary<uint,Structures.DbGuildAttr>();
  public void Remove(Structures.DbGuildAttr d){Rows.Remove(d.Id);Tests.Events.Add("db-remove:"+d.Id);}
  public void AddOrUpdate(Structures.DbGuildAttr d){Rows[d.Id]=new Structures.DbGuildAttr{Id=d.Id,GuildId=d.GuildId,Rank=d.Rank};Tests.Events.Add("db-upsert:"+d.Id+":"+d.GuildId);}
 }
}
namespace Albetros.Game.Structures {
 using Albetros.Core.Enum;
 public sealed class DbGuildAttr {public uint Id,GuildId;public GuildRank Rank;}
 public sealed class Guild {
  public uint Id,FealtyGuild,Amount=1;public string Name="G";public bool DeleteFlag;
  public void SaveInfo(){Tests.Events.Add("save:"+Id);}
  public void RemoveMemberList(string name){Tests.Events.Add("list:"+Id);}
 }
 public sealed class Player {
  public uint UID;public string Name;
  public GuildAttr GuildAttribute;
  public Player(uint id,uint gid){UID=id;Name="P"+id;GuildAttribute=new GuildAttr(this,gid);}
 }
 public sealed class GuildAttr {
  private readonly Player _client;
  private DbGuildAttr _data;
  public uint GuildId {get{return _data!=null?_data.GuildId:0;}}
  public GuildAttr(Player owner,uint gid){
   _client=owner;_data=new DbGuildAttr{Id=owner.UID,GuildId=gid};
   Albetros.Game.ServerDatabase.Context.GuildAttributes.AddOrUpdate(_data);
  }
  public void SynchroInfo(){Tests.Events.Add("sync:"+_client.UID);}
  /*SAVE*/
  /*LEAVE*/
  /*RANK*/
 }
}
namespace Albetros.Game.Managers {
 using Albetros.Core.Enum;
 using Albetros.Game.Packet;
 public static class UserManager {
  public static readonly List<Structures.Player> Users=new List<Structures.Player>();
  public static void BroadcastMsg(object msg){Tests.Events.Add("broadcast");}
  public static IEnumerable<Structures.Player> Select(Func<Structures.Player,bool> pred){return Users.Where(pred).ToArray();}
 }
 public static class GuildManager {
  private static readonly ConcurrentDictionary<uint,Structures.Guild> _guilds=new ConcurrentDictionary<uint,Structures.Guild>();
  /*GET*/
  /*COLLECT*/
  /*DESTROY*/
  public static void Seed(Structures.Guild g){_guilds.TryAdd(g.Id,g);}
  public static void Clear(){foreach(uint k in _guilds.Keys){Structures.Guild g;_guilds.TryRemove(k,out g);}UserManager.Users.Clear();}
 }
}
static class Tests {
 public static readonly List<string> Events=new List<string>();
 static int pass,fail;
 static void Check(string n,bool ok){if(ok)pass++;else{fail++;Console.WriteLine("FAIL "+n);}}
 static Albetros.Game.Structures.Guild G(uint id,uint parent=0){return new Albetros.Game.Structures.Guild{Id=id,FealtyGuild=parent};}
 static void Reset(){
  Albetros.Game.Managers.GuildManager.Clear();
  Albetros.Game.ServerDatabase.Context.GuildAttributes.Rows.Clear();Events.Clear();
 }
 static void SeedTree(){
  Albetros.Game.Managers.GuildManager.Seed(G(10));
  Albetros.Game.Managers.GuildManager.Seed(G(11,10));
  Albetros.Game.Managers.GuildManager.Seed(G(12,11));
  Albetros.Game.Managers.GuildManager.Seed(G(20));
 }
 static Albetros.Game.Structures.Player User(uint id,uint guild){
  var p=new Albetros.Game.Structures.Player(id,guild);
  Albetros.Game.Managers.UserManager.Users.Add(p);
  return p;
 }
 static uint Row(uint id){
  Albetros.Game.Structures.DbGuildAttr v;
  return Albetros.Game.ServerDatabase.Context.GuildAttributes.Rows.TryGetValue(id,out v)?v.GuildId:0;
 }
 static bool Has(uint id){return Albetros.Game.ServerDatabase.Context.GuildAttributes.Rows.ContainsKey(id);}
 static int Main(){
  Reset();SeedTree();var p=User(1,10);Events.Clear();
  Check("preflight_invalid_transfer_preserves_db",!Albetros.Game.Managers.GuildManager.DestroyGuild(10,999)&&Row(1)==10&&Events.Count==0);
  Reset();SeedTree();var q=User(2,10);Events.Clear();
  Check("preflight_self_transfer_preserves_db",!Albetros.Game.Managers.GuildManager.DestroyGuild(10,10)&&Row(2)==10&&Events.Count==0);
  Reset();SeedTree();var one=User(3,10);Events.Clear();
  Check("delete_removes_db_membership",Albetros.Game.Managers.GuildManager.DestroyGuild(10,0)&&!Has(3)&&one.GuildAttribute.GuildId==0);
  Reset();SeedTree();var a=User(4,10);var b=User(5,11);var c=User(6,12);Events.Clear();
  Check("delete_nested_removes_all_db_memberships",Albetros.Game.Managers.GuildManager.DestroyGuild(10,0)&&!Has(4)&&!Has(5)&&!Has(6));
  Check("delete_nested_child_first",string.Join(",",Events.Where(s=>s.StartsWith("save:")))=="save:12,save:11,save:10");
  Reset();SeedTree();var d=User(7,10);var e=User(8,12);Events.Clear();
  Check("transfer_persists_memberships",Albetros.Game.Managers.GuildManager.DestroyGuild(10,20)&&Row(7)==20&&Row(8)==20);
  Reset();SeedTree();var f=User(9,10);Events.Clear();
  Check("setrank_rejects_missing_guild",!f.GuildAttribute.SetIdRank(777,Albetros.Core.Enum.GuildRank.Member,false)&&Row(9)==10);
  Check("setrank_rejects_zero_id",!f.GuildAttribute.SetIdRank(0,Albetros.Core.Enum.GuildRank.Member,false)&&Row(9)==10);
  f.GuildAttribute.LeaveGuild(true,false);
  Check("setrank_rejects_departed_member",!f.GuildAttribute.SetIdRank(20,Albetros.Core.Enum.GuildRank.Member,false)&&!Has(9));
  Reset();SeedTree();var g=User(10,10);g.GuildAttribute.LeaveGuild(false,false);
  Check("leave_no_delete_keeps_db_existing_contract",Has(10)&&Row(10)==10);
  Console.WriteLine("T68_ASSERTIONS="+pass+"/"+(pass+fail));
  Console.WriteLine("EXACT_GUILDATTR_METHODS_AND_GUILD_DESTROY");
  return fail==0?0:1;
 }
}
'''
for marker,func in [('/*GET*/',get),('/*COLLECT*/',collect),('/*DESTROY*/',method(patched_guild,'public static bool DestroyGuild(uint guildId, uint targetId)')),
                    ('/*SAVE*/',save),('/*LEAVE*/',leave),('/*RANK*/',fixedrank)]:
 if fixture.count(marker)!=1:raise SystemExit('FAIL fixture marker '+marker)
 fixture=fixture.replace(marker,func)
rsp=(prev/'Game.rsp').read_text(encoding='utf-8-sig')
old_guild='"'+str(guild_source)+'"';new_guild='"'+str(stage/'GuildManager.cs')+'"'
old_attr='"'+str(attr_source)+'"';new_attr='"'+str(stage/'GuildAttr.cs')+'"'
old_binary='"'+str(prev/'Build'/'Albetros.Game.exe')+'"'
new_binary='"'+str(stage/'Build'/'Albetros.Game.exe')+'"'
for old,new in [(old_guild,new_guild),(old_attr,new_attr),(old_binary,new_binary)]:
 if rsp.count(old)!=1:raise SystemExit('FAIL cumulative rsp source/output path drift: '+old)
 rsp=rsp.replace(old,new)
stage.mkdir();(stage/'Build').mkdir()
(stage/'GuildManager.cs').write_text(patched_guild,encoding='utf-8')
(stage/'GuildAttr.cs').write_text(patched_attr,encoding='utf-8')
(stage/'T68.PersistenceFixture.cs').write_text(fixture,encoding='utf-8')
(stage/'Game.rsp').write_text(rsp,encoding='utf-8')
test_csc=Path(r'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe')
test_exe=stage/'Build'/'T68.PersistenceFixture.exe'
p=subprocess.run([str(test_csc),'/nologo','/target:exe','/warnaserror+','/nowarn:0649','/optimize+',
 '/out:'+str(test_exe),str(stage/'T68.PersistenceFixture.cs')],capture_output=True,text=True)
(stage/'Build'/'T68.FixtureCompile.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode:print('FIXTURE_COMPILE_FAILED '+(p.stdout+p.stderr)[-800:]);sys.exit(1)
p=subprocess.run([str(test_exe)],capture_output=True,text=True)
(stage/'Build'/'T68.PersistenceFixture.log').write_text(p.stdout+p.stderr,encoding='utf-8')
if p.returncode or 'T68_ASSERTIONS=10/10' not in p.stdout:
 print('FIXTURE_ASSERT_FAILED '+(p.stdout+p.stderr)[-800:]);sys.exit(1)
csc=Path(r'F:\VisualStudio - Product\MSBuild\Current\Bin\Roslyn\csc.exe')
p=subprocess.run([str(csc),'/noconfig','@'+str(stage/'Game.rsp')],capture_output=True,text=True)
(stage/'Build'/'T68.GameBuild.log').write_text(p.stdout+p.stderr,encoding='utf-8')
exe=stage/'Build'/'Albetros.Game.exe'
if p.returncode or not exe.is_file():
 print('GAME_BUILD_FAILED '+(p.stdout+p.stderr)[-1100:]);sys.exit(1)
warnings=[x for x in (p.stdout+p.stderr).splitlines() if 'warning CS' in x]
result={'Unit':'T68','FixtureAssertions':'10/10','GameBuild':'PASS','Warnings':len(warnings),
 'BeforeGuildManagerSHA256':hashlib.sha256(guild_source.read_bytes()).hexdigest().upper(),
 'AfterGuildManagerSHA256':hashlib.sha256((stage/'GuildManager.cs').read_bytes()).hexdigest().upper(),
 'BeforeGuildAttrSHA256':hashlib.sha256(attr_source.read_bytes()).hexdigest().upper(),
 'AfterGuildAttrSHA256':hashlib.sha256((stage/'GuildAttr.cs').read_bytes()).hexdigest().upper(),
 'GameSHA256':hashlib.sha256(exe.read_bytes()).hexdigest().upper(),
 'ActualMySQL':'NOT_RUN','ActiveServer':'NOT_TOUCHED','NativeClient':'UNCHANGED'}
(stage/'T68.Result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
print('T68_GAME_BUILD=PASS')
print('T68_ASSERTIONS=10/10')
print('T68_WARNINGS='+str(len(warnings)))
print('T68_GAME_SHA256='+result['GameSHA256'])
print('NO_LIVE_PROMOTION=YES')
