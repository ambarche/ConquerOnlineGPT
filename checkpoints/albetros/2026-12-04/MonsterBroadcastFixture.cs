using System;
using System.Linq;
using System.Collections.Generic;
interface ILocatableObject {}
class SocketStub { public bool Connected; }
class Player : ILocatableObject {
 public bool FinishedLogin=true; public SocketStub Client; public int Sends;
 public void Send(byte[] data) { Sends++; data[0]=99; }
}
class Other : ILocatableObject {}
class MapStub {
 public ILocatableObject[] Items; public int Queries, Removes;
 public IEnumerable<ILocatableObject> QueryScreen(Monster m) { Queries++; return Items; }
 public void Remove(Player p,bool b) { Removes++; }
}
static class Extensions { public static byte[] UnsafeClone(this byte[] bytes) { return (byte[])bytes.Clone(); } }
abstract class Entity { public abstract void SendToScreen(byte[] data,bool self); }
class Monster : Entity {
 public MapStub Map;
 public override void SendToScreen(byte[] data, bool self)
        {
            try
            {
                if (Map == null)
                    return;
                var toSend = from I in Map.QueryScreen(this)
                             where I is Player && (I as Player).FinishedLogin
                             select I;

                // Snapshot once; disconnected observers must not abort the broadcast.
                foreach (ILocatableObject i in toSend.ToArray())
                {
                    Player role = i as Player;
                    if (role != null )
                    {
                        if (role.Client == null || !role.Client.Connected) continue;
                        if(role.FinishedLogin)
                        role.Send(data.UnsafeClone());
                    }
                }
            }
            catch (Exception P) { Console.WriteLine(P); }
        }
}
class Fixture {
 static int n;
 static void Check(bool b,string m){if(!b)throw new Exception(m);n++;}
 static Player P(bool connected){return new Player{Client=new SocketStub{Connected=connected}};}
 static void Main(){
 var a=P(true);var b=P(false);var c=P(true);var d=new Player();var e=P(true);e.FinishedLogin=false;
 var map=new MapStub{Items=new ILocatableObject[]{a,b,c,d,e,new Other(),null}};
 var mob=new Monster{Map=map};var frame=new byte[]{1};
 mob.SendToScreen(frame,false);
 Check(a.Sends==1,"first connected");
 Check(b.Sends==0,"disconnected skipped");
 Check(c.Sends==1,"subsequent connected");
 Check(d.Sends==0,"null socket skipped");
 Check(e.Sends==0,"unfinished login skipped");
 Check(map.Removes==0,"no unrelated map removal");
 Check(map.Queries==1,"one query");
 Check(frame[0]==1,"original packet unmodified");
 map.Items=new ILocatableObject[]{b,d,a};
 mob.SendToScreen(frame,false);Check(a.Sends==2,"disconnected first");
 mob.Map=null;mob.SendToScreen(frame,false);Check(a.Sends==2,"null map");
 Console.WriteLine("MONSTER_BROADCAST_FIXTURE_PASS "+n);
 }
}
