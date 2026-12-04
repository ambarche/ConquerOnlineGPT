using System;
using System.Collections.Generic;
using System.Linq;
enum ChatType{Center,Qualifier,GuildWarFirst}
enum Effect1{TopGuild,TopDep,BlueName,IceBlock}
enum GuildRank{GuildLeader,DeputyLeader}
enum DelayedActionType{GwRoundStart,UpdateQualifierScores}
enum ArenaStatistics{NotSignedUp}
enum TournamentType{None}
class ArenaAction{public uint DialogID,OptionID;}
class Actions{public int Starts,Removes;public void AddAction(DelayedActionType t,Action a,int ms){Starts++;}public void RemoveAction(DelayedActionType t){Removes++;}}
class Map{public uint ID=1038;public SOB Pole=new SOB();public T Search<T>(uint uid) where T:class{return Pole as T;}}
class SOB{public string Name="old";public uint Health,MaxHP,Mesh;public void SendToScreen(object o,bool b){}}
class Stats{public int ArenaPoints=100,WinsTotal,LossesTotal,Rank;public object Opponent;public ArenaStatistics Status;}
class Player{
 public uint UID=9,Health=20,MaxHealth=100,PreviousMapUSEINTOURNIES=1002;public ushort PreviousX=10,PreviousY=20;
 public Map Map=new Map();public object AttackPacket=new object(),Event,EventTeam;public TournamentType Tournament;
 public bool Alive=true;public GuildRank GuildRank;public string Name="fixture";public Stats ArenaStats=new Stats();
 public int Rewards,Exits,Messages,Revives,Flags;
 public bool GainExpBall(int n,bool s){Rewards+=n;return true;}public void Send(object p){}public void ChangeMap(ushort x,ushort y,uint map){Exits++;}
 public void ReviveNOCHECKS(){Revives++;Alive=true;}public void RemoveFlag1(Effect1 f){Flags++;}public void AddFlag1(Effect1 f){Flags++;}
 public void SetDisguiseGarment(uint id){}public void SendMessage(string a,string b,string c,uint d,ChatType e){Messages++;}
}
static class Packet{public class TalkPacket{public TalkPacket(ChatType t,string s){}}public static class SpawnSob{public static object Create(SOB s){return s;}}}
static class Database{public static int Writes,Ranks;public static void ModifyCharacter(object x,string y,uint u){Writes++;}public static int ArenaRanking(uint u){Ranks++;return 1;}public static void SetGwWinner(Structures.Guild g){Writes++;}}
static class Structures{public class Guild{public string Name="fixture";public List<Player> Players=new List<Player>();public List<Player> Members(){return Players;}}}
static class Kernel{
 public static Dictionary<uint,Player> Clients=new Dictionary<uint,Player>();
 public static Dictionary<uint,Map> Maps=new Dictionary<uint,Map>();
 public static int Announcements;
 public static void SendToServer(object o){Announcements++;}
internal static bool AutomaticEventSettlementQualified { get { return false; } }}
interface ITeam{List<Player> Members{get;}}
class Team:ITeam{public List<Player> Members{get;set;}=new List<Player>();public string TeamName="red";}
class Ctf{public Team Red,Blue,White,Black;public bool Destroyed;public void Destroy(){Destroyed=true;}
public void Win(Team winner)
        {
            try
            {
                if (Kernel.AutomaticEventSettlementQualified)
                {
                    if (Red != null && Red.Members.Count > 0)
                        foreach (Player p in Red.Members)
                            if (Red == winner)
                                p.GainExpBall(600, true);
                            else
                                p.GainExpBall(300, true);
    
                    if (Blue != null && Blue.Members.Count > 0)
                        foreach (Player p in Blue.Members)
                            if (Blue == winner)
                                p.GainExpBall(600, true);
                            else
                                p.GainExpBall(300, true);
    
                    if (White != null && White.Members.Count > 0)
                        foreach (Player p in White.Members)
                            if (White == winner)
                                p.GainExpBall(600,true);
                            else
                                p.GainExpBall(300, true);
    
                    if (Black != null && Black.Members.Count > 0)
                        foreach (Player p in Black.Members)
                            if (Black == winner)
                                p.GainExpBall(600, true);
                            else
                                p.GainExpBall(300, true);
                }
                else
                {
                    Console.WriteLine("CTF_REWARD_WITHHELD_UNQUALIFIED");
                }
                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "The " + winner.TeamName + " team is victorious! CTF has ended"));
                Destroy();
            }
            catch { }
        }}
class Freeze { public bool Destroyed;public List<Player> AllUsers=new List<Player>();public void Destroy(){Destroyed=true;}
public void EndEvent(ITeam winner)
        {
            try{
            if (Kernel.AutomaticEventSettlementQualified)
            {
                //award
                if(winner != null)
                    foreach (Player p in winner.Members)
                    {
                        p.GainExpBall(300, true);//EXTRA half exp ball. Messy but works.
                    }
            }
            else
            {
                Console.WriteLine("FREEZE_WIN_REWARD_WITHHELD_UNQUALIFIED");
            }
            //Grats
            if(winner != null)
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, winner.ToString() + " team have emerged the winners in the freeze event! Congrats!"));
            else
                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center,  "The freeze event has ended with no winner!"));
        }
        catch (Exception P) { Console.WriteLine(P); }

        //Destroy handler and teams
        Destroy();
        }}
class Infection { public bool Destroyed;public List<Player> AllUsers=new List<Player>();public void Destroy(){Destroyed=true;}
public void EndEvent(ITeam winner)
        {try{
            if (Kernel.AutomaticEventSettlementQualified)
            {
                //award
                if(winner != null)
                    foreach (Player p in winner.Members)
                    {
                        p.GainExpBall(300, true);//half exp ball
                    }
            }
            else
            {
                Console.WriteLine("INFECTION_REWARD_WITHHELD_UNQUALIFIED");
            }
            //Grats
            if(winner != null)
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, winner.ToString() + " team has emerged the winners in the infection event! Congrats!"));
            else
                Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center,  "The infection event has ended with no winner!"));

            //Destroy handler and teams
            Destroy();
        }
        catch (Exception P) { Console.WriteLine(P); }
        }}
class Tdm { public bool Destroyed;public List<Player> AllUsers=new List<Player>();public void Destroy(){Destroyed=true;}
public void EndEvent(ITeam winner)
        {
            try
            {
                var clear = new Packet.TalkPacket(ChatType.GuildWarFirst, "");
                foreach (Player p in AllUsers)
                {
                    p.Send(clear);
                    if (!p.Alive)
                        p.ReviveNOCHECKS();
                }
                if (Kernel.AutomaticEventSettlementQualified)
                {
                    //award
                    if (winner != null)
                        foreach (Player p in winner.Members)
                        {
                            p.GainExpBall(300, true);//half exp ball
                        }
                }
                else
                {
                    Console.WriteLine("TDM_REWARD_WITHHELD_UNQUALIFIED");
                }
                //Grats
                if (winner != null)
                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, winner.ToString() + " team has emerged the winners in the Team Deathmatch! Congrats!"));
                else
                    Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, "The Team Deathmatch has ended with no winner!"));
                //Destroy handler and teams
                Destroy();
            }
            catch (Exception P) { Console.WriteLine(P); }
        }}
class Handler{public FreezeCleanup Red,Blue,White,Black;}
class FreezeCleanup{public List<Player> Members=new List<Player>();public object Owner;public Actions DelayedActions=new Actions();
public void Destroy()
        {
            if (!Kernel.AutomaticEventSettlementQualified) Console.WriteLine("FREEZE_PARTICIPATION_REWARD_WITHHELD_UNQUALIFIED");
            foreach (Player p in Members)
            {
                p.RemoveFlag1(Effect1.BlueName);
                p.RemoveFlag1(Effect1.IceBlock);
                p.SetDisguiseGarment(0);
                if (p.Alive)
                    p.Health = p.MaxHealth;
                p.ChangeMap(p.PreviousX, p.PreviousY, p.PreviousMapUSEINTOURNIES);
                if (Kernel.AutomaticEventSettlementQualified)
                    p.GainExpBall(300, true);//half exp ball for all.

                p.Event = null;
                p.EventTeam = null;
                p.Tournament = TournamentType.None;
            }
            var ow = Owner as Handler;
            if (ow.Red == this)
            {
                ow.Red = null;
            }
            else if (ow.Blue == this)
            {
                ow.Blue = null;
            }
            else if (ow.White == this)
            {
                ow.White = null;
            }
            else if (ow.Black == this)
            {
                ow.Black = null;
            }
            Members = null;            
            DelayedActions = null;
        }}
static class ArenaQualifier{public static List<Match> Matches=new List<Match>();}
class Match{public Player Player1,Player2;public object Watchers;public Actions DelayedActions=new Actions();
public void Destroy(Player winner)
        {
            try
            {
                if (Player1 == null || Player2 == null)
                    return;
                Player loser = Player2;
                if(Player2 == winner)
                    loser = Player1;
                ArenaAction send = new ArenaAction();              
                send.DialogID = 1;
                Player1.Send(send);
                Player2.Send(send);

                bool settle = Kernel.AutomaticEventSettlementQualified && (winner == Player1 || winner == Player2);
                if (settle)
                {
                    if (winner == Player1)
                    {
                        int pointChange = (int)(Player2.ArenaStats.ArenaPoints * .03);
                        //Update ArenaStats
                        Player1.ArenaStats.ArenaPoints += pointChange;
                        Player2.ArenaStats.ArenaPoints -= pointChange;
                        //Show Win/Lose Window
                        send.DialogID = 10;
                        Player2.Send(send);
                        send.OptionID = 1;
                        Player1.Send(send);
    
                        //Update win/loss for character/db
                        Player2.ArenaStats.LossesTotal++;
                        Player1.ArenaStats.WinsTotal++;
                        Database.ModifyCharacter(Player2.ArenaStats.LossesTotal, "LossesTotal", Player2.UID);
                        Database.ModifyCharacter(Player1.ArenaStats.LossesTotal, "WinsTotal", Player1.UID);
                    }
                    else
                    {
                        int pointChange = (int)(Player1.ArenaStats.ArenaPoints * .03);
                        //Update ArenaStats
                        Player1.ArenaStats.ArenaPoints -= pointChange;
                        Player2.ArenaStats.ArenaPoints += pointChange;
                        //Show Win/Lose Window                   
                        send.DialogID = 10;
                        Player1.Send(send);
                        send.OptionID = 1;
                        Player2.Send(send); 
                        
                        //Update win/loss for character/db
                        Player1.ArenaStats.LossesTotal++;
                        Player2.ArenaStats.WinsTotal++;
                        Database.ModifyCharacter(Player1.ArenaStats.LossesTotal, "LossesTotal", Player1.UID);
                        Database.ModifyCharacter(Player2.ArenaStats.LossesTotal, "WinsTotal", Player2.UID);
                    }
                }
                else
                {
                    Console.WriteLine("ARENA_RANKED_SETTLEMENT_WITHHELD_UNQUALIFIED");
                }
                //Match Control
                send.DialogID = 6;
                send.OptionID = uint.MaxValue;
                Player1.Send(send);
                Player2.Send(send);

                //Exit Map
                Player1.ChangeMap(441, 380, 1002);
                Player2.ChangeMap(441, 380, 1002);                

                if (settle)
                {
                    //Update Database
                    Database.ModifyCharacter(Player1.ArenaStats.ArenaPoints, "ArenaPoints", Player1.UID);
                    Database.ModifyCharacter(Player2.ArenaStats.ArenaPoints, "ArenaPoints", Player2.UID);
    
                    //Update Rank
                    Player1.ArenaStats.Rank = Database.ArenaRanking(Player1.UID);
                    Player2.ArenaStats.Rank = Database.ArenaRanking(Player2.UID);
    
                    //Send Msgs
                    foreach (Player role in Kernel.Clients.Values)                
                        role.SendMessage("SYSTEM", "", winner.Name + " has defeated " + loser.Name + " in the qualifier and currently ranks " + winner.ArenaStats.Rank, uint.MaxValue, ChatType.Qualifier);
                }
                //Set inactive
                Player1.ArenaStats.Opponent = null;
                Player2.ArenaStats.Opponent = null;
                Player1.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                Player2.ArenaStats.Status = ArenaStatistics.NotSignedUp;
                Player1.Send(Player1.ArenaStats);
                Player2.Send(Player2.ArenaStats);

                //Heal players
                Player1.Health = Player1.MaxHealth;
                Player2.Health = Player2.MaxHealth;

                //Remove flashing
                Player1.RemoveFlag1(Effect1.BlueName);
                Player2.RemoveFlag1(Effect1.BlueName);

                //Destroy Match
                if(ArenaQualifier.Matches.Contains(this))
                    ArenaQualifier.Matches.Remove(this);
                DelayedActions.RemoveAction(DelayedActionType.UpdateQualifierScores);
                Player1 = null;
                Player2 = null;
                Watchers = null;
                DelayedActions = null;
            }
            catch (Exception p) { Console.WriteLine(p.ToString()); }
        }}
static class GuildWar{
 public static Structures.Guild CurrentWinner;public static Actions DelayedActions=new Actions();
 public static Dictionary<Structures.Guild,ulong> GuildScores=new Dictionary<Structures.Guild,ulong>();public static uint LeftGateHp,RightGateHp;
public static void RoundEnd()
        {
            foreach (var role in Kernel.Clients.Values)
            {
                if (role.Map.ID == 1038)
                    role.AttackPacket = null;
            }
            if (!Kernel.AutomaticEventSettlementQualified || GuildScores.Count == 0)
            {
                Console.WriteLine("GUILD_WAR_SETTLEMENT_WITHHELD_UNQUALIFIED");
                DelayedActions.AddAction(DelayedActionType.GwRoundStart, StartRound, 10000);
                return;
            }
            var sorted = from I in GuildScores orderby I.Value descending select I;
            var winner = sorted.First();
            Kernel.SendToServer(new Packet.TalkPacket(ChatType.Center, winner.Key.Name + " has emerged victorious with a score of: " + winner.Value + " Congratulations for their valiant efforts"));
            if (CurrentWinner != null)
            {
                foreach (var member in CurrentWinner.Members())
                {
                    if (member.GuildRank == GuildRank.GuildLeader)
                        member.RemoveFlag1(Effect1.TopGuild);
                    else if (member.GuildRank == GuildRank.DeputyLeader)
                        member.RemoveFlag1(Effect1.TopDep);
                }
            }
            CurrentWinner = winner.Key;
            foreach (var member in CurrentWinner.Members())
            {
                if (member.GuildRank == GuildRank.GuildLeader)
                    member.AddFlag1(Effect1.TopGuild);
                else if (member.GuildRank == GuildRank.DeputyLeader)
                    member.AddFlag1(Effect1.TopDep);
            }
            var toUpdate = Kernel.Maps[1038].Search<SOB>(6700);//pole
            if (toUpdate != null)
            {
                toUpdate.Name = CurrentWinner.Name;
                toUpdate.SendToScreen(Packet.SpawnSob.Create(toUpdate), true);
            }
            Database.SetGwWinner(winner.Key);
            DelayedActions.AddAction(DelayedActionType.GwRoundStart, StartRound, 10000);
            //Database save?           
        }
public static void StartRound()
        {
            LeftGateHp = RightGateHp = 10000000;

            var toUpdate = Kernel.Maps[1038].Search<SOB>(6700);//pole
            if (toUpdate != null)
            {
                if (CurrentWinner != null) toUpdate.Name = CurrentWinner.Name;
                toUpdate.Health = 20000000;
                toUpdate.SendToScreen(Packet.SpawnSob.Create(toUpdate), true);
            }

            toUpdate = Kernel.Maps[1038].Search<SOB>(6701);//LeftGate
            if (toUpdate != null)
            {
                toUpdate.Mesh = 241;
                toUpdate.Health = 5000000;
                toUpdate.MaxHP = toUpdate.Health;
                toUpdate.SendToScreen(Packet.SpawnSob.Create(toUpdate), true);
            }

            toUpdate = Kernel.Maps[1038].Search<SOB>(6702); //RightGate
            if (toUpdate != null)
            {
                toUpdate.Mesh = 271;
                toUpdate.Health = 5000000;
                toUpdate.MaxHP = toUpdate.Health;
                toUpdate.SendToScreen(Packet.SpawnSob.Create(toUpdate), true);
            }

            GuildScores.Clear();
        }}
static class Fixture {
 static int n;static void Check(bool x,string label){if(!x)throw new Exception(label);Console.WriteLine("PASS "+label);n++;}
 static void Main(){
 var a=new Player();var b=new Player();var t=new Team();t.Members.Add(a);var other=new Team();other.Members.Add(b);
 var c=new Ctf{Red=t,Blue=other};c.Win(t);Check(c.Destroyed&&a.Rewards==0&&b.Rewards==0,"CTF winner and participation reward withheld; destroy preserved");
 var fr=new Freeze();fr.EndEvent(t);Check(fr.Destroyed&&a.Rewards==0,"freeze winner reward withheld");
 var inf=new Infection();inf.EndEvent(t);Check(inf.Destroyed&&a.Rewards==0,"infection cleanup preserved");
 var td=new Tdm();td.AllUsers.Add(a);a.Alive=false;td.EndEvent(t);Check(td.Destroyed&&a.Rewards==0&&a.Revives==1,"TDM revive and cleanup without XP");
 var h=new Handler();var ft=new FreezeCleanup{Owner=h};h.Red=ft;ft.Members.Add(a);a.Event=h;a.EventTeam=ft;ft.Destroy();Check(a.Rewards==0&&a.Exits==1&&a.Event==null&&a.EventTeam==null&&h.Red==null&&ft.Members==null,"freeze participant cleanup without XP");
 Database.Writes=Database.Ranks=0;var m=new Match{Player1=a,Player2=b};ArenaQualifier.Matches.Add(m);m.Destroy(a);Check(Database.Writes==0&&Database.Ranks==0&&a.ArenaStats.ArenaPoints==100&&b.ArenaStats.ArenaPoints==100&&a.ArenaStats.WinsTotal==0&&b.ArenaStats.LossesTotal==0,"arena no points wins losses or DB mutation");
 Check(a.Exits==2&&b.Exits==1&&a.Health==a.MaxHealth&&m.Player1==null&&m.Player2==null&&ArenaQualifier.Matches.Count==0,"arena exit heal and removal preserved");
 Kernel.Clients.Add(1,a);Kernel.Maps.Add(1038,new Map());var old=new Structures.Guild{Name="old"};var next=new Structures.Guild{Name="new"};GuildWar.CurrentWinner=old;GuildWar.GuildScores.Add(next,999);GuildWar.RoundEnd();Check(GuildWar.CurrentWinner==old&&Database.Writes==0&&GuildWar.DelayedActions.Starts==1&&a.AttackPacket==null,"guild round retains incumbent and schedules reset");
 GuildWar.StartRound();Check(GuildWar.GuildScores.Count==0&&Kernel.Maps[1038].Pole.Name=="old","guild reset preserves existing owner");
 GuildWar.CurrentWinner=null;GuildWar.RoundEnd();GuildWar.StartRound();Check(GuildWar.CurrentWinner==null&&GuildWar.DelayedActions.Starts==2,"empty guild scores no exception or winner");
 a.GainExpBall(12,false);Check(a.Rewards==12,"ordinary EXP remains callable");
 Console.WriteLine("EVENT_GATE_PASS "+n);
 }
}
