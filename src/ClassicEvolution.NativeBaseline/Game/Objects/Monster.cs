using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Game.Packet;
using Albetros.Core;
using Albetros.Core.Space;
using Albetros.Core.Enum;
namespace Albetros.Game
{
   public  class Monster: Entity
   {
       public bool Companion = false;
       #region what's added/edited is in side the region
       public uint ActiveTarget = 0;
       public int SpawnX, SpawnY;
       public bool Killed, Removed;
       Point centerSpawn;
       ushort spread;
       public DateTime Died, ReadyToBeRemoved, ReadytoBeRevived;
       public Core.Util.ThreadSafeList<uint> Targets = new Core.Util.ThreadSafeList<uint>();
       public static uint _mobCounter = 400000;
       public int RespawnRate;
       internal static bool BossCell(IMap map, int x, int y, int first, int last, Monster self, out Point spot)
       {
           spot = new Point(x, y);
           if (map == null || !Kernel.DmapHandler.Maps.ContainsKey((int)map.ID)) return false;
           for (int d = first; d <= last; d++)
               for (int a = x - d; a <= x + d; a++)
                   for (int b = y - d; b <= y + d; b++)
                   {
                       if (Math.Max(Math.Abs(a-x), Math.Abs(b-y)) != d || !Handlers.NewTwinCity.Free(map.ID,a,b)) continue;
                       var candidate = new Point(a,b);
                       if (map.QueryArea(new Rectangle(candidate,1,1)).Any(o => o != self &&
                           o.Location.X == a && o.Location.Y == b)) continue;
                       spot = candidate;
                       return true;
                   }
           return false;
       }
       internal void ReportBoss(string state)
       {
           Kernel.WriteLine("BOSS {0} map={1} x={2} y={3} {4}", BaseMonster.Name, Map.ID, X, Y, state);
           if ((BaseMonster.Id < 3587 || BaseMonster.Id > 3589) && !Database.IsLabyrinthBoss(BaseMonster.Id)) return;
           if (state == "alive" || state == "returned" || state == "summoned" || state == "fell")
               Kernel.SendToServer(BaseMonster.Name + (state == "fell" ? " fell" : " appeared") +
                   " on map " + Map.ID + " at (" + X + "," + Y + ").", null, 0xffffff, ChatType.System);
       }
       // One shared rectangle and respawn budget per cq_generator row.
       internal sealed class LabyrinthArea
       {
           internal int X, Y, Width, Height, Batch;
           readonly Queue<DateTime> returns = new Queue<DateTime>();

           internal bool Place(IMap map, Monster self, HashSet<int> occupied, out Point spot)
           {
               spot = new Point(X, Y);
               int size = Width * Height, start = Kernel.RandomNext(size);
               for (int i = 0; i < size; i++)
               {
                   int cell = (start + i) % size;
                   int x = X + cell % Width, y = Y + cell / Width;
                   if (occupied == null)
                   {
                       if (BossCell(map, x, y, 0, 0, self, out spot)) return true;
                   }
                   else if (Handlers.NewTwinCity.Free(map.ID, x, y) && occupied.Add((x << 16) | y))
                   {
                       spot = new Point(x, y);
                       return true;
                   }
               }
               return false;
           }

           internal bool ReviveAt(Monster mob, out Point spot)
           {
               lock (returns)
               {
                   DateTime now = DateTime.Now;
                   while (returns.Count > 0 && returns.Peek() <= now) returns.Dequeue();
                   spot = mob.Location;
                   if (returns.Count >= Batch)
                   {
                       mob.ReadytoBeRevived = returns.Peek();
                       return false;
                   }
                   if (!Place(mob.Map, mob, null, out spot))
                   {
                       mob.ReadytoBeRevived = now.AddSeconds(mob.RespawnRate);
                       return false;
                   }
                   returns.Enqueue(now.AddSeconds(mob.RespawnRate));
                   return true;
               }
           }
       }
       LabyrinthArea labyrinth;
       public static void Generate(Structures.MonsterInfo info, ushort Amount, ushort spread, ushort x, ushort y, uint Map, int respawntime)
       {
           GenerateGroup(info, Amount, spread, x, y, Map, respawntime, null, null);
       }
       internal static void GenerateGroup(Structures.MonsterInfo info, ushort Amount, ushort spread, ushort x, ushort y, uint Map, int respawntime, LabyrinthArea area, HashSet<int> occupied)
       {
           for (int i = 0; i < Amount; i++)
           {
               try
               {
                   var monster = new Monster(info);
                   monster.centerSpawn = new Point(x, y);
                   monster.spread = spread;
                   monster.StatusEffect1 = 0;
                   monster.StatusEffect2 = 0;
                   monster.Map = Kernel.Maps[Map];
                   var spawnPoint = new Point(Kernel.RND.Next(x - spread, x + spread), Kernel.RND.Next(y - spread, y + spread));
                   for (var tries = 0; area == null && tries < 10 && !Kernel.DmapHandler.Maps[(int)monster.Map.ID].Check(spawnPoint.X, spawnPoint.Y); tries++)
                   {
                       spawnPoint = new Point(Kernel.RND.Next(x - spread, x + spread), Kernel.RND.Next(y - spread, y + spread));
                   }
                   if (!Kernel.DmapHandler.Maps.ContainsKey((int)monster.Map.ID)) Kernel.WriteLine("NO MAP FOR ID: " + monster.Map.ID);
                   if (area != null)
                   {
                       monster.labyrinth = area;
                       if (!area.Place(monster.Map, null, occupied, out spawnPoint)) break;
                   }
                   else if (info.Boss)
                   {
                       if (!BossCell(monster.Map, x, y, 0, 60, null, out spawnPoint))
                       {
                           Kernel.WriteLine("BOSS {0} map={1} no free cell within 60", info.Name, Map);
                           continue;
                       }
                   }
                   else if (!Kernel.DmapHandler.Maps[(int)monster.Map.ID].Check(spawnPoint.X, spawnPoint.Y)) continue;
                   monster.SpawnX = spawnPoint.X;
                   monster.SpawnY = spawnPoint.Y;
                   monster.Location = spawnPoint;
                   monster.Direction = (byte)Kernel.RND.Next(0, 8);
                   monster.UID = _mobCounter++;
                   monster.RespawnRate = respawntime;
                   if (!monster.Map.Insert(monster))
                   {
                       if (info.Boss) monster.ReportBoss("insert failed");
                       continue;
                   }
                   Kernel.Monsters.Add(monster.UID, monster);
                   if (info.Boss) monster.ReportBoss(monster.Alive && monster.Map.Search(monster.UID) == monster ? "alive" : "not visible");

               }
               catch (Exception ex) { if (info.Boss) Kernel.WriteLine("BOSS {0} map={1} {2}", info.Name, Map, ex.Message); }
           }
       }
       // The kinds a boss can drop. The original picked the refinery with the length of the soul list (90 against 75),
       // so a strong boss could end in an exception and lose the rest of its loot.
       internal static uint[] BossDrops(uint first, uint last, int belowLevel)
       {
           return Kernel.Itemtypes.Values.Where(t => t.Id >= first && t.Id <= last && t.Requirements.Level < belowLevel).Select(t => t.Id).ToArray();
       }
       internal static uint AnyOf(uint[] kinds) { return kinds[Kernel.RandomNext(0, kinds.Length)]; }
       internal static uint GemDropKind(uint normal, int roll)
       {
           return roll == 1 ? normal + 1u : normal;
       }

       internal static uint SilverPileKind(uint money)
       {
           if (money > 10000) return 1091020;
           if (money > 5000) return 1091010;
           if (money > 1000) return 1091000;
           if (money > 100) return 1090020;
           if (money > 50) return 1090010;
           return 1090000;
       }

       internal static uint PlusStoneKind(int increments)
       {
           return 730001u + (uint)increments;
       }
       // Canyon 5035501/21/41/61 repeat each petal twice in the eight choices.
       private static readonly uint[] FlowerParts = { 722733, 722733, 722734, 722735, 722737, 722737, 722738, 722739 };
       internal static uint FlowerDrop(uint action, int roll)
       {
           if (action != 5035500 && action != 5035520 && action != 5035540 && action != 5035560) return 0;
           return roll >= 0 && roll < FlowerParts.Length ? FlowerParts[roll] : 0;
       }

       // Import-Albetros monsterinfos.action -> Canyon cq_action 121 then 801.
       internal static uint LabyrinthDrop(uint map, uint action, out int odds)
       {
           odds = 150;
           switch (action)
           {
               case 1050020: odds = 50; return map == 1351 ? 721533u : 0;
               case 1050025: return map == 1351 ? 721537u : 0;
               case 1050035: odds = 70; return map == 1352 ? 721534u : 0;
               case 1050040: return map == 1352 ? 721538u : 0;
               case 1050050: odds = 100; return map == 1353 ? 721535u : 0;
               case 1050055: return map == 1353 ? 721539u : 0;
               case 1050100: odds = 250; return map == 1354 ? 721536u : 0;
               default: return 0;
           }
       }
       // Import-Albetros actions select one of eight Canyon cq_action 801 drops.
       internal static uint LabyrinthBossDrop(uint action, int draw)
       {
           switch (action)
           {
               case 1050030: return new uint[] {150076,152086,160076,120086,900006,121086,113016,721537}[draw];
               case 1050045: return new uint[] {131036,133026,130036,134036,111046,114046,117046,721538}[draw];
               case 1050060: return new uint[] {150097,152107,160097,120097,900027,121097,113027,721539}[draw];
               case 1050110: return new uint[] {131057,133037,130057,134057,111057,114057,117057,721536}[draw];
               default: return 0;
           }
       }
       void DropItems(Entity killer)
       {
           if (killer is Player)
           {
               var role = killer as Player;
               #region CP Award
               if (BaseMonster.Level / 3 > 0)
                   if (Level + 6 >= killer.Level && Calculations.Damage.PercentSuccess(1.5))
                   {
                       var cp = Kernel.RandomNext(1, 16);
                       if (cp > 15)
                           return;
                       if (role.UsesNative5987Game)
                       {
                           if (role.TryCreditNativeCurrency(0, (uint)cp))
                               role.SendMessage("SYSTEM", role.Name, "You received " + cp + " cps for killing a(n) " + BaseMonster.Name, uint.MaxValue, ChatType.System);
                       }
                       else
                       {
                           role.SendMessage("SYSTEM", role.Name, "You received " + cp + " cps for killing a(n) " + BaseMonster.Name, uint.MaxValue, ChatType.System);
                           role.CP += (uint)(cp);
                       }
                   }
               #endregion
               #region Boss
               if (Boss)
               {
                   if (Level > 125)
                   {
                       Kernel.SendToServer(new TalkPacket("SYSTEM", "ALLUSERS", "Praise " + role.Name + " for riding the world of the loathsome " + BaseMonster.Name + "!", "", 0xffffff, ChatType.Center));
                       role.GainExp(1200);//two exp balls
                       role.AddItem(1088000);
                       Point dropLoc = Calculations.Movement.FindItemLoc(this);
                       for (int I = 0; I < 3; I++)
                       {
                           dropLoc = Calculations.Movement.FindItemLoc(this);
                           if (Calculations.Movement.ItemCheck(Map, dropLoc))
                           {
                               GroundItem gi = new GroundItem(new Structures.ItemInfo(1088000), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, killer is Player ? killer.UID : 0);
                               SendToScreen(Packet.GroundItem.Create(gi, 1), false);
                           }
                       }
                   }
                   if (Level + 5 >= role.Level)
                   {
                       //Minor bosses need to give exp AND drop soul/refinery
                       var team = role.Team;
                       if (team != null)
                       {
                           foreach (Player m in team.Members)
                               if (Calculations.Movement.Distance(m, role) < 18)
                                   m.GainExpBall(300, true);
                           if (Calculations.Movement.Distance(role, team.Leader) < 18)
                               team.Leader.GainExpBall(300, true);
                       }
                       else
                           role.GainExpBall(300, true);//half exp ball
                       var souls = BossDrops(800000, 800612, Level + 10);
                       if (souls.Length > 0)
                       {
                           for (int i = 0; i < Calculations.Items.ProgressiveCount(3, 75); i++)
                           {
                               uint soulDrop = AnyOf(souls);
                               Point dropLoc = Calculations.Movement.FindItemLoc(this);
                               if (Calculations.Movement.ItemCheck(Map, dropLoc))
                               {
                                   GroundItem gi = new GroundItem(new Structures.ItemInfo(soulDrop), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, killer is Player ? killer.UID : 0);
                                   SendToScreen(Packet.GroundItem.Create(gi, 1), false);
                               }
                               else
                                   break;
                           }
                       }
                       var refineries = BossDrops(721350, 721499, int.MaxValue);
                       if (refineries.Length > 0)
                           for (int i = 0; i < Calculations.Items.ProgressiveCount(3, 75); i++)
                           {
                               uint refineryDrop = AnyOf(refineries);
                               Point dropLoc = Calculations.Movement.FindItemLoc(this);
                               if (Calculations.Movement.ItemCheck(Map, dropLoc))
                               {
                                   GroundItem gi = new GroundItem(new Structures.ItemInfo(refineryDrop), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, killer is Player ? killer.UID : 0);
                                   SendToScreen(Packet.GroundItem.Create(gi, 1), false);
                               }
                               else
                                   break;
                           }
                   }
               }
               #endregion               
               #region Drop ItemTypes
               int odds;
               uint treasure = LabyrinthDrop(Map.ID, BaseMonster.BornAction, out odds);
               if (Boss && Database.IsLabyrinthBoss(BaseMonster.Id))
               {
                   treasure = LabyrinthBossDrop(BaseMonster.BornAction, Kernel.RandomNext(8));
                   odds = 1;
               }
               if (treasure != 0 && (odds == 1 || Kernel.RandomNext(odds) == 0) && Kernel.Itemtypes.ContainsKey(treasure))
               {
                   Point dropLoc = Calculations.Movement.FindItemLoc(this);
                   if (Calculations.Movement.ItemCheck(Map, dropLoc))
                   {
                       var loot = new GroundItem(new Structures.ItemInfo(treasure), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, role.UID);
                       SendToScreen(Packet.GroundItem.Create(loot, 1), false);
                   }
               }
               // One chance in ten per kill, independent of the ordinary loot.
               if (FlowerDrop(BaseMonster.BornAction, 0) != 0 && Kernel.RandomNext(10) == 0)
               {
                   uint part = FlowerDrop(BaseMonster.BornAction, Kernel.RandomNext(FlowerParts.Length));
                   Point dropLoc = Calculations.Movement.FindItemLoc(this);
                   if (Kernel.Itemtypes.ContainsKey(part) && Calculations.Movement.ItemCheck(Map, dropLoc))
                   {
                       var flower = new GroundItem(new Structures.ItemInfo(part), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, role.UID);
                       SendToScreen(Packet.GroundItem.Create(flower, 1), false);
                   }
               }
               // Albetros WaterLord action, Canyon 530140 (1/3) -> 530141 (dropitem).
               if (BaseMonster.BornAction == 530140 && Kernel.Itemtypes.ContainsKey(721258) && Kernel.RandomNext(3) == 0)
               {
                   Point dropLoc = Calculations.Movement.FindItemLoc(this);
                   if (Calculations.Movement.ItemCheck(Map, dropLoc))
                   {
                       var water = new GroundItem(new Structures.ItemInfo(721258), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, role.UID);
                       SendToScreen(Packet.GroundItem.Create(water, 1), false);
                   }
               }
               if (BaseMonster.DropRules != null && BaseMonster.DropRules.Count > 0)
               {
                   if (!Boss || Level + 5 >= role.Level)
                       foreach (Structures.DropRule i in BaseMonster.DropRules)
                       {
                           if (Structures.ClosedClasses.Item(i.ItemID)) continue;
                           while (Calculations.Damage.PercentSuccess(i.Chance))
                           {
                               Point dropLoc = Calculations.Movement.FindItemLoc(this);
                               if (Calculations.Movement.ItemCheck(Map, dropLoc))
                               {
                                   GroundItem gi = new GroundItem(new Structures.ItemInfo(i.ItemID), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, killer is Player ? killer.UID : 0);
                                   SendToScreen(Packet.GroundItem.Create(gi, 1), false);
                               }
                               else
                                   break;
                           }
                       }
               }
           }
               #endregion
           #region DropGems
           if (Calculations.Damage.PercentSuccess(.4))
           {
               uint dropID = Kernel.NormalGemIDs[Kernel.RandomNext(0, Kernel.NormalGemIDs.Count)];
               dropID = GemDropKind(dropID, Kernel.RandomNext(99));
               Point dropLoc = Calculations.Movement.FindItemLoc(this);
               if (Calculations.Movement.ItemCheck(Map, dropLoc))
               {
                   GroundItem gi = new GroundItem(new Structures.ItemInfo(dropID), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, killer is Player ? killer.UID : 0);
                   SendToScreen(Packet.GroundItem.Create(gi, 1), false);
               }
           }
           #endregion
           #region Normal Drops
           for (int i = 0; i < Calculations.Items.ProgressiveCount(4, 10); i++)
           {
               Structures.ItemInfo drop;
               if (Calculations.Items.GenerateItemDrop(this, out drop))
               {
                   if(drop.StaticID % 10 == 9)
                       Kernel.SupersDropped++;
                   if (drop.StaticID % 10 == 8)
                       Kernel.ElitesDropped++;
                   if (drop.Plus > 0)
                       Kernel.PlusItemsDropped++;
                   Point dropLoc = Calculations.Movement.FindItemLoc(this);
                   if (!Calculations.Movement.ItemCheck(Map, dropLoc))
                       break;
                   GroundItem gi = new GroundItem(drop, (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, killer is Player ? killer.UID : 0);
                   SendToScreen(Packet.GroundItem.Create(gi, 1), false);
               }
               else
                   break;
           }
           #endregion  
           #region Drop Gold
           for (int i = 0; i < Calculations.Items.ProgressiveCount(4, 20); i++)
           {

               uint money = (uint)Kernel.RandomNext(BaseMonster.Level, BaseMonster.Level * 105);
               if (money > 100000)
                   money = 100000;
               uint itemID = SilverPileKind(money);

               Structures.ItemInfo drop;
               if (Calculations.Items.GenerateItemDrop(this, out drop))
               {
                   Point dropLoc = Calculations.Movement.FindItemLoc(this);
                   if (!Calculations.Movement.ItemCheck(Map, dropLoc))
                       break;
                   GroundItem gi = new GroundItem(itemID, money, dropLoc, (Map)Map, killer is Player ? killer.UID : 0);
                   SendToScreen(Packet.GroundItem.Create(gi, 1), false);
               }
               else
                   break;
           }
           #endregion
           #region DropPlusStone
           if (Calculations.Damage.PercentSuccess(.3))
           {
               uint dropid = PlusStoneKind(Calculations.Items.ProgressiveCount(3, 15));
               if (!Kernel.Itemtypes.ContainsKey(dropid))
               { Kernel.WriteLine("ERROR: Cannot drop item id: " + dropid); return; }
               Point dropLoc = Calculations.Movement.FindItemLoc(this);
               if (Calculations.Movement.ItemCheck(Map, dropLoc))
               {
                   Kernel.PlusStonesDropped++;
                   GroundItem gi = new GroundItem(new Structures.ItemInfo(dropid), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, killer is Player ? killer.UID : 0);
                   SendToScreen(Packet.GroundItem.Create(gi, 1), false);
               }
           }
           #endregion
           #region DropMeteor
           if (Calculations.Damage.PercentSuccess(.8))
           {
               Point dropLoc = Calculations.Movement.FindItemLoc(this);
               if (Calculations.Movement.ItemCheck(Map, dropLoc))
               {
                   Kernel.MetsDropped++;
                   GroundItem gi = new GroundItem(new Structures.ItemInfo(1088001), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, killer is Player ? killer.UID : 0);
                   SendToScreen(Packet.GroundItem.Create(gi, 1), false);
               }
           }
           #endregion
           #region DropDragonBall
           if (Calculations.Damage.PercentSuccess(.09))//was .085
           {
               Point dropLoc = Calculations.Movement.FindItemLoc(this);
               if (Calculations.Movement.ItemCheck(Map, dropLoc))
               {
                   Kernel.DbsDropped++;
                   if (killer is Player)
                   {
                       Player role = killer as Player;
                       role.Send(Packet.DataPacket.Create(role.UID, DataAction.DragonBallDropped, 0, 0, 0, 0, 0, 0, 0));
                       Kernel.SendToServer(new Packet.TalkPacket("SYSTEM", "ALLUSERS", "A monster killed by " + role.Name + " has dropped a DragonBall!", "", 0xffffff, ChatType.Center));
                   }                  
                   GroundItem gi = new GroundItem(new Structures.ItemInfo(1088000), (ushort)dropLoc.X, (ushort)dropLoc.Y, (Map)Map, killer is Player ? killer.UID : 0);
                   SendToScreen(Packet.GroundItem.Create(gi, 1), false);
               }
           }
           #endregion        
       }  
       internal bool SingleFight;
       private int deathClaimed;
       private volatile bool rewardsFinished;

       internal bool DismissBoss()
       {
           if (!Boss || !Alive || Map == null || System.Threading.Interlocked.Exchange(ref deathClaimed, 1) != 0) return false;
           ReadyToBeRemoved = Died = DateTime.Now;
           ReadytoBeRevived = Died.AddSeconds(RespawnRate);
           Killed = true;
           Removed = false;
           Health = 0;
           BroadcastToScreen(DataPacket.Create(UID, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0), RespawnPublication.Remove);
           if (SingleFight)
           {
               rewardsFinished = true;
               Revive();
           }
           else if (!Kernel.ActiveMonsters.Contains(this)) Kernel.ActiveMonsters.Add(this);
           return true;
       }
       public override void Kill(Entity killer)
       {
           if ((SingleFight || Boss) && System.Threading.Interlocked.Exchange(ref deathClaimed, 1) != 0) return;
           try
           {
               Kernel.MobsKilled++;
               if (killer is Player)
               {
                   var k = killer as Player;
                   Calculations.Experience.GiveKillExperience(this, k);
                   if (k.UsesNative5987Game) DemonQuest.Killed(k, this);
               }
               StatusEffect1 = 32;
               Removed = true; Killed = true; Health = 0; Died = DateTime.Now;
               var randomExtra = Kernel.RandomNext(100, 2000);
               ReadyToBeRemoved = DateTime.Now.AddMilliseconds(randomExtra);
               ReadytoBeRevived = DateTime.Now.AddSeconds(RespawnRate).AddMilliseconds(randomExtra);
               if (Boss) ReportBoss("fell");
               // Only the worker takes the corpse away and revives it, and it forgets a monster whose hunters stand outside its
               // ViewRange (10 for many, arrows reach 15). After the timers, so that it never sees those of the last death.
               if (!Kernel.ActiveMonsters.Contains(this)) Kernel.ActiveMonsters.Add(this);
               DropItems(killer);
               KilledAt = DateTime.Now.AddMilliseconds(randomExtra);
           }
           catch { }
           finally
           {
               if (SingleFight) rewardsFinished = true;
           }
       }
       public void Revive()
       {
           try
           {
               if (Alive || Map == null) return;
               // The worker reaches this after the corpse timer. Keep the UID until loot has settled.
               if (SingleFight)
               {
                   if (rewardsFinished && Map.Remove(this, true)) Kernel.ActiveMonsters.Remove(this);
                   return;
               }
               if (!Kernel.DmapHandler.Maps.ContainsKey((int)Map.ID))
               {
                   Kernel.WriteLine("NO MAP FOR ID: " + Map.ID);
                   return;
               }
               Point newLoc = new Core.Space.Point(Kernel.RND.Next(centerSpawn.X - spread, centerSpawn.X + spread), Kernel.RND.Next(centerSpawn.Y - spread, centerSpawn.Y + spread));
               for (int tries = 0; labyrinth == null && tries < 10 && !Kernel.DmapHandler.Maps[(int)Map.ID].Check(newLoc.X, newLoc.Y); tries++)
               {
                   newLoc = new Core.Space.Point(Kernel.RND.Next(centerSpawn.X - spread, centerSpawn.X + spread), Kernel.RND.Next(centerSpawn.Y - spread, centerSpawn.Y + spread));
               } 
               if (labyrinth != null && !labyrinth.ReviveAt(this, out newLoc)) return;
               if (Boss && labyrinth == null && !BossCell(Map, centerSpawn.X, centerSpawn.Y, 0, 60, this, out newLoc)) return;
               if (!Kernel.DmapHandler.Maps[(int)Map.ID].Check(newLoc.X, newLoc.Y)) newLoc = Location;
               if (!Kernel.DmapHandler.Maps[(int) Map.ID].Check(newLoc.X, newLoc.Y)) return;
               BroadcastToScreen(DataPacket.Create(UID, DataAction.RemoveEntity, 0, 0, 0, 0, 0, 0), RespawnPublication.Remove);
               StatusEffect1 = 0;
               _stateff2 = 0;
               Location = newLoc;
               // A revived monster must not be processed by its previous death timers.
               Killed = false;
               Removed = false;
               if (Boss) System.Threading.Interlocked.Exchange(ref deathClaimed, 0);
               StartLife(Difficulty.Percent);
               if (Boss) ReportBoss("returned");
               this.NextAttack = DateTime.Now.AddSeconds(2);
               this.NextMove = DateTime.Now.AddSeconds(2);
               BroadcastToScreen(SpawnPlayerPacket.Create(this), RespawnPublication.Spawn);
               BroadcastToScreen(Packet.DataPacket.GeneralDataA(UID, 0, 0, 0, 134, 1, (ushort) Location.X, (ushort) this.Location.Y), RespawnPublication.Followup);
           }
           catch
           {
           }
       }

       #endregion
       internal static class Difficulty
       {
           private static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClassicEvolution", "monsters.txt");
           private static readonly object Gate = new object();
           internal static volatile int Percent = Load();

           private static int Load()
           {
               try
               {
                   if (!File.Exists(FileName)) return 75;
                   int value;
                   if (int.TryParse(File.ReadAllText(FileName), out value) && value >= 10 && value <= 200)
                       return value;
               }
               catch (IOException) { }
               catch (UnauthorizedAccessException) { }
               Console.WriteLine("Invalid or unreadable monsters.txt, using 75%");
               return 75;
           }

           internal static bool Save(int value)
           {
               if (value < 10 || value > 200) return false;
               lock (Gate)
               {
                   try
                   {
                       Directory.CreateDirectory(Path.GetDirectoryName(FileName));
                       string temp = FileName + ".tmp";
                       File.WriteAllText(temp, value.ToString());
                       if (File.Exists(FileName)) File.Replace(temp, FileName, null);
                       else File.Move(temp, FileName);
                       Percent = value;
                       return true;
                   }
                   catch (IOException) { return false; }
                   catch (UnauthorizedAccessException) { return false; }
               }
           }
       }

       private uint originalHp;
       private int originalMin, originalMax;
       internal uint OriginalHp { get { return originalHp == 0 ? MaxHealth : originalHp; } }

       private void StartLife(int percent)
       {
           if (originalHp == 0)
           {
               originalHp = BaseMonster.MaxHp;
               originalMin = BaseMonster.MinAtk;
               originalMax = BaseMonster.MaxAtk;
           }
           if (Boss || BaseMonster.Mesh == 900 || AttackType == MonsterAttackType.Guard || originalHp == 0)
               percent = 100;
           BaseMonster.MaxHp = percent == 100 ? originalHp :
               (uint)Math.Max(1L, Math.Min(uint.MaxValue, (long)originalHp * percent / 100));
           BaseMonster.MinAtk = ScaleAttack(originalMin, percent);
           BaseMonster.MaxAtk = ScaleAttack(originalMax, percent);
           Health = MaxHealth;
       }

       private static int ScaleAttack(int attack, int percent)
       {
           return attack <= 0 ? attack : (int)Math.Max(1L, Math.Min(int.MaxValue, (long)attack * percent / 100));
       }

       public Monster(Structures.MonsterInfo info)
       {
           BaseMonster = info;
           Boss = info.Boss;
           StartLife(Difficulty.Percent);
           NextMove = NextAttack = DateTime.Now;
           Owner = null;
           if (BaseMonster.Mesh == 900)
               AttackType = MonsterAttackType.Guard;
           if (BaseMonster.Skills.Count > 0)
           foreach (ushort s in BaseMonster.Skills)           
               Skills.Add(s, new Structures.ProficiencySpellStructure(s, 0, 0));    
           if (info.MagicType > 0)
               Skills.Add((ushort)info.MagicType, new Structures.ProficiencySpellStructure((ushort)info.MagicType, 0, 0));
       }
       public Monster(Structures.MonsterInfo info, Spawn owner)
       {
           BaseMonster = info;
           Boss = info.Boss;
           StartLife(Difficulty.Percent);
           NextMove = NextAttack = DateTime.Now;
           Owner = owner;
           if (Boss)
               AttackType = MonsterAttackType.Boss;
           if (BaseMonster.Mesh == 900)
               AttackType = MonsterAttackType.Guard;
           if (BaseMonster.Skills.Count > 0)
               foreach (ushort s in BaseMonster.Skills)
               {
                   Skills.Add(s, new Structures.ProficiencySpellStructure(s, 0, 0));
               } 
           if (info.MagicType > 0)
               Skills.Add((ushort)info.MagicType, new Structures.ProficiencySpellStructure((ushort)info.MagicType, 0, 0));
       }
       public DateTime RevivedAt = DateTime.Now;
       public override uint LastJump { get; set; }
       public override uint LastAttack { get; set; }
       public override uint LastWalk { get; set; }
       public bool Boss = false;                 
       public override void Send(byte[] packet)
       { }
       public override uint MaxHealth
       {
           get
           {
               return BaseMonster.MaxHp;
           }
       }
       private byte _stam = 100;
       public override byte Level
       {
           get
           {
               return BaseMonster.Level;
           }
           set
           {
               BaseMonster.Level = value;
           }
       }
       public override byte Stamina
       {
           get
           {
               return _stam;
           }
           set
           {
               _stam = value;
           }
       }
       public override ushort MaxMana
       {
           get { return 1000; }
       }
       public override ushort Mana
       {
           get
           {
               return 1000;
           }
           set           { }
       }
       public override bool FinishedLogin
       {
           get { return true; }
           set{}
       }     
       public MonsterAttackType AttackType = MonsterAttackType.Normal;
       public MonsterAction MobActionType = MonsterAction.Idle;
       public Structures.MonsterInfo BaseMonster;
       public override int AttackRange
       {
           get { return BaseMonster.AttackRange; }
       }
       public Spawn Owner;      
        #region Monster Stats
       private uint _health;
       
        public DateTime NextMove, NextAttack;
        public DateTime ReviveTime;
        private byte _dir;
        public byte Direction
        {
            get { return _dir; }
            set { _dir = value; }
        }
        #endregion      
        
        #region Methods
        public override bool Alive
        {
            get { return Health > 0; }
        }
        public bool SendSpawn(Player target)
        {
            if (target != null && target.Client.Connected &&!ContainsFlag1(Effect1.Dead))
            {
                target.Send(SpawnPlayerPacket.Create(this));
                return true;
            }
            else
                return false;
        }
        private Dictionary<ushort, Structures.ProficiencySpellStructure> _skills = new Dictionary<ushort, Structures.ProficiencySpellStructure>();
        public override Dictionary<ushort, Structures.ProficiencySpellStructure> Skills
        {
            get { return _skills; }
            set { _skills = value; }
        }
        public override uint Health
        {
            get
            {
                return _health;
            }
            set
            {
                _health = value;
            }
        }
        private enum RespawnPublication { None, Remove, Spawn, Followup }

        public override void SendToScreen(byte[] data, bool self)
        {
            BroadcastToScreen(data, RespawnPublication.None);
        }

        private void BroadcastToScreen(byte[] data, RespawnPublication publication)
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
                        if (!role.FinishedLogin) continue;
                        if (role.UsesNative5987Game && publication != RespawnPublication.None)
                        {
                            if (!object.ReferenceEquals(role.Map, Map)) continue;
                            if (publication == RespawnPublication.Remove)
                            {
                                role.RemoveFromScreenMobList(UID);
                                continue;
                            }
                            if (publication == RespawnPublication.Spawn)
                            {
                                role.AddToScreenMobList(UID, true);
                                continue;
                            }
                            if (!role.HasNativeMonsterSpawn(this)) continue;
                        }
                        // A relative step assumes a prior spawn. A newly observed
                        // monster spawns at its current position instead of moving twice.
                        if (role.UsesNative5987Game && data != null && data.Length == 32 &&
                            BitConverter.ToUInt16(data, 0) == 24 && BitConverter.ToUInt16(data, 2) == 10005 &&
                            BitConverter.ToUInt32(data, 8) == UID && !role.HasNativeMonsterSpawn(this))
                        {
                            role.AddToScreenMobList(UID, true);
                            continue;
                        }
                        CombatDiagnostic.Wire(role, data, "monster_observer_eligible");
                        role.Send(data.UnsafeClone());
                    }
                }
            }
            catch (Exception P) { Console.WriteLine(P); }
        }       
       /// <summary>
       /// Pull direction to walk towards target
       /// </summary>
       /// <param name="target">target to move towards</param>
       /// <returns></returns>
        public byte DirToTarget(Core.Space.ILocatableObject target)
        {
            return (byte)Calculations.Movement.GetFacing( Calculations.Movement.GetAngle(X, Y, (ushort)target.Location.X, (ushort)target.Location.Y));
        }
       /// <summary>
       /// gives you the point a chosen direction WOULD chose. Use for dmap checks
       /// </summary>
       /// <param name="Dir"></param>
       /// <returns></returns>
        public Point WalkPoint(short Dir)
        {
            return new Core.Space.Point(X + Common.DeltaX[Dir], Y + Common.DeltaY[Dir]);
        }
        public DateTime NextSkill = DateTime.Now.AddSeconds(10);
        #endregion
   }
}
