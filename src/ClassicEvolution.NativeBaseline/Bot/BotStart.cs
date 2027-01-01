using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using MySql.Data.MySqlClient;

// BOT2: only in the server program. It starts Login and Game on 127.0.0.1, lets the two test players in and stops everything again.
// The passwords of the test players are new for each run. They go to the database and to the standard input of the bot, never into a file or log.
partial class Program
{
    static readonly string[] BotAccounts={"testbot1","testbot2"}, BotNames={"TestBot1","TestBot2"};
    static readonly int[] BotPlaces={2,6}; // places of ini\selectCharacter.ini: Trojan and Warrior
    const string BotRealm="Champions_EU"; // as ReadSettings
    const string BotMark=BotAccountRule.Mark;
    const int BotLimit=25*60*1000;
    // D29-TIME: say which of the two limits ended the test, the whole test or one answer. Neither limit changes.
    internal static string BotTimeoutReason(long answerLeft,long testLeft,int answerLimit)
    {
        return testLeft<=0 || testLeft<=answerLeft ? "the "+BotLimit/60000+"-minute limit of the whole test ran out"
            : "the bot gave no answer within "+answerLimit/1000+" s";
    }
    internal static string BotTimeoutDetail(TimeoutException error,string lastStep)
    {
        string reason=error!=null && error.Message.StartsWith("the ",StringComparison.Ordinal) ? error.Message : "a wait ran out";
        return reason+"\nlast step with a result: "+(lastStep??"none")+"\nthe steps after it did not run";
    }
    static bool BotTest; // Login and Game only on BindAddress, and Login takes only the test players

    // The standard input and output of one ClassicEvolution.Bot.exe --play. Each answer ends with a line that holds one point.
    sealed class BotTalk : IDisposable
    {
        readonly Process process;
        readonly BlockingCollection<string> lines=new BlockingCollection<string>();
        readonly ConcurrentQueue<string> errors=new ConcurrentQueue<string>();

        readonly int limit; // milliseconds for one answer
        internal Action<string> ObserveSave;

        internal BotTalk(int who,string password,bool shared,uint peerUid=0)
            : this(Path.Combine(Runtime,"ClassicEvolution.Bot.exe"),BotTestPin.Bot,(shared?"--observe ":"--play ")+BotAccounts[who]+" "+(shared?BindAddress:BotRealm)+" "+BotNames[who]+" "+BotPlaces[who]+(shared?" "+peerUid:""),120000)
        {
            try { Write(password); if(shared) Write(Realm); }
            catch { Dispose(); throw; }
        }

        // BOT8: the real game window of testbot1. The check of all game files before the start takes minutes.
        internal BotTalk(string password,string updateKey,string pictures)
            : this(BotWindowProgram,BotTestPin.Window,"--play "+BotAccounts[0]+" \""+pictures+"\"",8*60*1000)
        {
            Write(updateKey); Write(password);
        }

        BotTalk(string exe,string hash,string arguments,int limit)
        {
            this.limit=limit;
            RequireHash(exe,hash);
            process=new Process { StartInfo=new ProcessStartInfo(exe,arguments)
                { WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true } };
            process.OutputDataReceived+=(sender,e)=>{ if(e.Data==null) lines.CompleteAdding(); else lines.Add(e.Data); };
            process.ErrorDataReceived+=(sender,e)=>{ if(e.Data!=null) errors.Enqueue(e.Data); };
            if(!process.Start()) throw new InvalidOperationException("The bot did not start.");
            process.BeginOutputReadLine(); process.BeginErrorReadLine();
        }

        // The end of the input: the window program closes its game before it ends. False: it had to be ended itself, the game may be open.
        internal bool End()
        {
            try { process.StandardInput.Close(); } catch(IOException) { /* it has ended already */ }
            return process.WaitForExit(limit);
        }

        void Write(string line)
        {
            var bytes=Encoding.ASCII.GetBytes(line+"\n");
            process.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
            process.StandardInput.BaseStream.Flush();
        }

        internal string Ask(string line,Stopwatch clock,CancellationToken stop)
        {
            stop.ThrowIfCancellationRequested();
            if(clock.ElapsedMilliseconds>=BotLimit) throw new TimeoutException(BotTimeoutReason(limit,0,limit));
            Write(line);
            return Answer(clock,stop);
        }

        internal string Answer(Stopwatch clock,CancellationToken stop)
        {
            var text=new StringBuilder();
            var wait=Stopwatch.StartNew();
            TimeoutException expired=null;
            while(true)
            {
                long answerLeft=limit-wait.ElapsedMilliseconds,testLeft=BotLimit-clock.ElapsedMilliseconds;
                // A move already sent can finish after the test deadline. Read only its
                // remaining reply for the save comparison, never credit the late step.
                if(testLeft<=0 && expired==null) expired=new TimeoutException(BotTimeoutReason(answerLeft,testLeft,limit));
                if(expired!=null && (ObserveSave==null || answerLeft<=0)) throw expired;
                long left=expired==null?Math.Min(answerLeft,testLeft):answerLeft;
                string line;
                if(left<=0) throw new TimeoutException(BotTimeoutReason(answerLeft,testLeft,limit));
                if(lines.TryTake(out line,(int)left,stop))
                {
                    if(line==".")
                    {
                        string reply=text.ToString().TrimEnd();
                        if(ObserveSave!=null) ObserveSave(reply);
                        if(expired!=null) throw expired;
                        if(clock.ElapsedMilliseconds>=BotLimit) throw new TimeoutException(BotTimeoutReason(limit,0,limit));
                        return reply;
                    }
                    text.Append(line).Append('\n');
                }
                else if(lines.IsCompleted) // the bot has ended
                {
                    if(expired!=null) throw expired;
                    if(process.WaitForExit(5000)) process.WaitForExit(); // the second one waits for its last error lines
                    foreach(string error in errors) text.Append(error).Append('\n');
                    return text.ToString().TrimEnd();
                }
            }
        }

        public void Dispose()
        {
            try { if(!process.HasExited) { process.Kill(); process.WaitForExit(5000); } }
            catch(InvalidOperationException) { }
            catch(System.ComponentModel.Win32Exception) { }
            process.Dispose();
        }
    }

    static void RequireNothingOpen()
    {
        foreach(string name in new[]{"Conquer","ClassicEvolution.Launcher","Albetros.Game","Albetros.Login","ClassicEvolution.Bot","ClassicEvolution.BotWindow"})
        {
            var open=Process.GetProcessesByName(name);
            foreach(var one in open) one.Dispose();
            if(open.Length!=0) throw new InvalidOperationException(name+" is open. Close it, then start the test again.");
        }
        if(HasIntegratedChildren) throw new InvalidOperationException("The server is running. Stop it, then start the test again.");
        FreePorts();
    }

    // Only the two accounts of the bot. A test makes them when they are missing and gives them GM; without GM they get a password that nobody knows.
    static void SetBotAccounts(string databasePassword,string[] passwords,bool gm,uint[] ids=null)
    {
        using(var c=new MySqlConnection(Conn(User,databasePassword)))
        {
            c.Open(); Tls(c);
            if(Convert.ToString(Query(c,"SELECT DATABASE()"))!=Db) throw new InvalidOperationException("Unexpected database");
            using(var tx=c.BeginTransaction(IsolationLevel.Serializable))
            {
                for(int i=0;i<BotAccounts.Length;i++)
                {
                    int found=BotCount(c,tx,"SELECT COUNT(*) FROM accounts WHERE username=@name",i);
                    int owned=BotCount(c,tx,"SELECT COUNT(*) FROM accounts WHERE username=@name AND BINARY email=BINARY @mark",i);
                    int step=BotAccountRule.Step(BotAccounts[i],found,owned,gm);
                    if(step==0) continue;
                    // The columns of tools\Cp03TestAccount.cs; 5 is the original PlayerPermission.GM, 1 a player.
                    using(var q=new MySqlCommand(step==1?"INSERT INTO accounts (username,password,email,Permission,Timestamp) VALUES (@name,@word,@mark,@level,0)":
                        "UPDATE accounts SET password=@word,Permission=@level,Hash=0,Timestamp=0 WHERE username=@name AND BINARY email=BINARY @mark",c,tx))
                    {
                        q.CommandTimeout=10;
                        q.Parameters.AddWithValue("@name",BotAccounts[i]);
                        q.Parameters.AddWithValue("@mark",BotMark);
                        q.Parameters.AddWithValue("@word",passwords[i]);
                        q.Parameters.AddWithValue("@level",gm?5:1);
                        if(q.ExecuteNonQuery()!=1) throw new InvalidOperationException("The account "+BotAccounts[i]+" was not written.");
                    }
                    // The key of the table is UID and name together, so one UID could stand there twice (AccountRepository.LockUniqueAccount).
                    if(BotCount(c,tx,"SELECT COUNT(*) FROM accounts a JOIN accounts b ON a.UID=b.UID WHERE a.username=@name AND a.UID>0",i)!=1)
                        throw new InvalidOperationException("The account "+BotAccounts[i]+" shares its number.");
                    if(ids!=null)
                        ids[i]=checked((uint)BotCount(c,tx,"SELECT UID FROM accounts WHERE username=@name AND BINARY email=BINARY @mark",i));
                }
                tx.Commit();
            }
        }
    }

    static int BotCount(MySqlConnection c,MySqlTransaction tx,string sql,int who)
    {
        using(var q=new MySqlCommand(sql,c,tx))
        {
            q.CommandTimeout=10;
            q.Parameters.AddWithValue("@name",BotAccounts[who]);
            if(sql.Contains("@mark")) q.Parameters.AddWithValue("@mark",BotMark);
            return Convert.ToInt32(q.ExecuteScalar());
        }
    }

    static string[] BotPasswords() { return BotAccounts.Select(x=>RandomHex().Substring(0,16)).ToArray(); }

    // Before a start for the owner: if the PC went off in the middle of a test, the two accounts still have GM.
    static void LockBotAccounts(string databasePassword)
    {
        bool open;
        using(var c=new MySqlConnection(Conn(User,databasePassword)))
        {
            c.Open(); Tls(c);
            open=Count(c,"SELECT COUNT(*) FROM accounts WHERE username IN ('"+String.Join("','",BotAccounts)+"') AND BINARY email=BINARY '"+BotMark+"' AND Permission<>1")!=0;
        }
        if(open) { SetBotAccounts(databasePassword,BotPasswords(),false); Log("BOT_ACCOUNTS_LOCKED"); }
    }

    // map, x, y, money and CP, as the bot saw them last.
    static string BotPossessions(string answer)
    {
        var m=Regex.Match(answer,@"^(?:ENTERED )?state \w+ map=(\d+) x=(\d+) y=(\d+) .* money=(\d+) cp=(\d+) ",RegexOptions.Multiline|RegexOptions.RightToLeft);
        return m.Success?String.Join(" ",Enumerable.Range(1,5).Select(i=>m.Groups[i].Value)):null;
    }

    static string BotSaved(string databasePassword,int who)
    {
        using(var c=new MySqlConnection(Conn(User,databasePassword)))
        {
            c.Open(); Tls(c);
            using(var q=new MySqlCommand("SELECT c.Map,c.X,c.Y,c.Money,c.Cp FROM characters c JOIN accounts a ON a.UID=c.UID WHERE a.username=@name",c))
            {
                q.CommandTimeout=10;
                q.Parameters.AddWithValue("@name",BotAccounts[who]);
                using(var r=q.ExecuteReader())
                    return r.Read()?String.Join(" ",Enumerable.Range(0,5).Select(i=>Convert.ToString(r.GetValue(i),System.Globalization.CultureInfo.InvariantCulture))):null;
            }
        }
    }

    // The things of the test player in the database, to compare with BotAnswer.Things.
    static string BotSavedThings(string databasePassword,int who,string seen)
    {
        var rows=new List<string>();
        using(var c=new MySqlConnection(Conn(User,databasePassword)))
        {
            c.Open(); Tls(c);
            using(var q=new MySqlCommand("SELECT i.UID,i.ID,i.Position,i.Amount,i.Plus FROM Items i JOIN accounts a ON a.UID=i.Owner WHERE a.username=@name AND i.Position<>250",c)) // 250: the Confiscator has it
            {
                q.CommandTimeout=10;
                q.Parameters.AddWithValue("@name",BotAccounts[who]);
                using(var r=q.ExecuteReader())
                    while(r.Read()) rows.Add(String.Join(" ",Enumerable.Range(0,5).Select(i=>Convert.ToString(r.GetValue(i),System.Globalization.CultureInfo.InvariantCulture))));
            }
        }
        return BotAnswer.Kept(seen,rows);
    }

    static bool BotGood(string answer) { return !Regex.IsMatch(answer,"^(REFUSED|FAILED|UNKNOWN|disconnected|BOT1_PLAY_FAIL)",RegexOptions.Multiline) && BotPossessions(answer)!=null; }

    // BOT1: a thing is worn and used, a stake is hit by hand and with a skill. It ends in Twin City, where testbot2 looks for testbot1.
    static void BotFight(Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note)
    {
        const uint blade=410005,gate=1060020; // the blade of the first beginner pack; the gate to Twin City
        act(0,"empty bag","^state .* bag=0 ",new[]{"/clearinventory"});
        act(0,"command /itemid","^state .* bag=1 ",new[]{"/itemid "+blade});
        string before=look(0),mine=BotAnswer.Thing(before,blade,0);
        string returned=BotAnswer.ReturnedWeapon(before);
        act(0,"EM1 six DragonBalls",null,new[]{"/items 1088000 6"});
        act(0,"EM1 bag gems",null,new[]{"/items 700011 2"});
        act(0,"EM1 repeat one socket in bag","^state .* bag=6 ",new[]{"embedbag"});
        act(0,"item: wear the blade",null,mine==null?new string[0]:new[]{"item 4 "+mine+" 4"}); // original ItemAction.Use, right hand
        string worn=look(0);
        note(mine!=null && BotAnswer.Thing(worn,blade,4)==mine,"the blade is in the right hand",worn);
        act(0,"EM1 worn Dragon Gems",null,new[]{"/items 700011 2"});
        act(0,"EM1 worn Phoenix Gems",null,new[]{"/items 700001 2"});
        act(0,"EM1 repeat two sockets worn","^state .* bag="+(returned.Length==0?0:1)+" ",new[]{"embedworn"});
        string embedded=look(0);
        note(BotGood(embedded) && mine!=null && BotAnswer.Thing(embedded,blade,4)==mine &&
            BotAnswer.EmbedBagMatches(returned,embedded),"EM1 only the replaced weapon returns to the bag",embedded);
        // The first row of stakes: 472,522 and every four steps to the north east (NewTwinCity.PlaceStake).
        act(0,"Training Ground","^state .* map=1039 ",BotTraining);
        string there=look(0),stake=BotAnswer.Near(there,"stake",1);
        note(stake!=null,"a stake beside testbot1",stake==null?there:"stake "+stake);
        if(stake!=null)
        {
            // One hit in four misses a stake; on this map the server goes on hitting by itself.
            act(0,"attack",@"^hit \d+ to "+stake+" action=2 skill=0 damage=[1-9]",new[]{"attack "+stake,"wait 4000","wait 4000"});
            // The example of /skill in Commands.cs is Fast Blade.
            act(0,"command /skill","^state .* skills=[1-9]",new[]{"/skill 1045 4"});
            act(0,"skill",@"^hit \d+ to "+stake+" action=24 skill=1045 damage=[1-9]",new[]{"skill 1045 "+stake,"wait 4000","skill 1045 "+stake});
        }
        act(0,"command /itemid for the gate",null,new[]{"/itemid "+gate});
        string way=BotAnswer.Thing(look(0),gate,0);
        act(0,"item: the gate leads to Twin City","^state .* map=1002 ",way==null?new string[0]:new[]{"item 4 "+way});
        string after=look(0);
        note(way!=null && BotAnswer.Thing(after,gate,0)==null,"the gate is used up",after);
        act(0,"back in the square","^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
    }

    // PT1: the way of the owner on 25 Dec, a portal of each city, and a refused one that ends the loading screen too.
    static void BotPortals(BotTalk[] players,Func<int,string,string,string[],bool> act,Stopwatch clock,CancellationToken stop)
    {
        const string square="^state .* map=1002 x=300 y=278 ",island="^state .* map=1015 x=1010 y=710 ";
        act(0,"PT1 silver for Conductress",null,new[]{"/set Money 5000"});
        // PT2: reproduce the 26 Dec request from one tile away, then try unnamed on the portal.
        foreach(string ask in new[]{"portal 1014 706","portal"})
        {
            bool there=false;
            if(ask!="portal")
            {
                // Only state lists the individual roles counted in the teleport reply.
                if(act(0,"PT1 arrive on Bird Island","^state .* map=1015 x=791 y=568 ",new[]{"/map 791 568 1015"}) &&
                    act(0,"PT1 beside Conductress","^npc 10056 ",new[]{"state"}) &&
                    act(0,"PT1 page of Conductress","^option 1 ",new[]{"npc 10056"}))
                {
                    players[0].Ask("answer 1",clock,stop); // no page comes after a journey, only the new place
                    there=act(0,"PT1 Conductress leads to the portal",island,new[]{"state"});
                }
            }
            else there=act(0,"PT1 back on Bird Island",island,new[]{"/map 1010 710 1015"});
            string y=ask=="portal" ? "706" : "707";
            if(there && act(0,"PT2 jump before "+ask,"^state .* map=1015 x=1014 y="+y+" ",new[]{"jump 1014 "+y}) &&
                act(0,"PT2 Bird Island by "+ask,"^state .* map=1002 x=523 y=330 ",new[]{ask}))
                act(0,"PT2 return after "+ask,island,new[]{"portal 528 328"});
        }
        // The arrival beside the portal, the portal itself (Misc\Portals.ini) and its arrival in Twin City (NewTwinCity.Arrivals).
        foreach(string[] way in new[]{new[]{"10 379 1011","5 376","805 y=523"},new[]{"381 13 1020","376 8","523 y=806"},new[]{"972 665 1000","977 668","72 y=350"}})
            if(act(0,"PT1 before the portal of map "+way[0].Substring(way[0].Length-4),"^state .* map="+way[0].Substring(way[0].Length-4)+" ",new[]{"/map "+way[0]}))
                act(0,"PT1 portal of map "+way[0].Substring(way[0].Length-4),"^state .* map=1002 x="+way[2]+" ",new[]{"portal "+way[1]});
        act(0,"PT1 start outside Twin City","^state .* map=1011 x=10 y=379 ",new[]{"/map 10 379 1011"});
        act(0,"PT1 a distant portal returns the player to Twin City",square,new[]{"portal 528 328"});
        act(0,"PT1 he can walk on","^state .* map=1002 x=300 y=279 ",new[]{"walk 0"});
        act(0,"PT1 the square again",square,new[]{"/map 300 278 1002"});
    }

    // JM1: the way of the owner on 25 Dec from BoldBoy to Daniel over the three islands where he was put back, on to 91,86 and
    // back; then two more maps with islands. The first place of each line is reached by /map, the others on foot and by jumps.
    // Two maps with a bridge, at the places the client itself names: 1002 Willow, Bridge and CityWall (Questinfo.ini 6102), 1011
    // MapleForest-Bridge 648,567 (VipTrans.ini 16) between the VIP places 785,472 and 369,568 (PacketHandler.VipPoints).
    static void BotWays(Func<int,string,string,string[],bool> act)
    {
        foreach(string[] way in new[]{
            new[]{"1012","522 528","229 195","171 145","157 134","156 166","91 86","156 166","522 528"},
            new[]{"1010","89 38","67 108","49 96","89 38"},
            new[]{"1100","177 171","151 167","150 143","116 120","177 171"},
            new[]{"1002","300 278","269 216","298 205","355 304","300 278"},
            new[]{"1011","785 472","648 567","369 568","648 567","785 472"}})
        {
            Func<string,string> at=place=>"^state .* map="+way[0]+" x="+place.Replace(" "," y=")+" ";
            if(!act(0,"JM1 begin on map "+way[0],at(way[1]),new[]{"/map "+way[1]+" "+way[0]})) continue;
            for(int i=2;i<way.Length;i++)
            {
                act(0,"JM1 full life",null,new[]{"/heal"});
                if(!act(0,"JM1 map "+way[0]+" from "+way[i-1]+" to "+way[i],at(way[i]),new[]{"way "+way[i]})) break;
            }
        }
        act(0,"JM1 back in the square","^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
    }

    // FX12: the Market and the Training Ground lead back to Phoenix Castle, and to Twin City after the Guild War map.
    static void BotWayBack(BotTalk[] players,Func<int,string,string,string[],bool> act,Stopwatch clock,CancellationToken stop)
    {
        foreach(uint npc in new uint[]{45,600075})
            foreach(bool war in new[]{true,false})
            {
                string step="way back by NPC "+npc+(war?" after Guild War":" after Phoenix Castle");
                if(!act(0,step+": the place before",war?"^state .* map=1038 ":"^state .* map=1011 ",
                    war?new[]{"/map 350 339 1038","/map 162 199 1038","/map 209 177 1038"}:new[]{"/map 11 376 1011","/map 193 266 1011"})) continue;
                // NPC 45 stands at 215,220 and 600075 at 222,220; both answer up to 18 steps away.
                if(!act(0,step+": beside the NPC",npc==45?"^state .* map=1036 ":"^state .* map=1039 ",
                    npc==45?new[]{"/map 213 216 1036","/map 211 212 1036","/map 215 214 1036","/map 211 204 1036"}:new[]{"/map 217 215 1039"})) continue;
                if(!act(0,step+": page","^option 1 ",new[]{"npc "+npc})) continue;
                players[0].Ask("answer 1",clock,stop); // no page comes after a journey, only the new place
                act(0,step,war?"^state .* map=1002 x=300 y=278 ":"^state .* map=1011 ",new[]{"state"});
            }
        act(0,"way back: the square","^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
    }

    // MZ1: every button of MonkZhen there and back, without a signup and during one.
    static void BotMonkZhen(BotTalk[] players,Func<int,string,string,string[],bool> act,Stopwatch clock,CancellationToken stop)
    {
        string[] names={"Capture the Flag","Team Deathmatch","Freeze War","Infection"};
        const string noJoin=@"(?![\s\S]*^option 2 )";
        // Twin City 293,262.
        if(!act(0,"MZ1 beside MonkZhen","^npc 8588 ",new[]{"/map 293 266 1002","/map 297 264 1002","/map 300 278 1002","state"})) return;
        if(!act(0,"MZ1 first page","^option 1 How to play",new[]{"npc 8588"})) return;
        for(int i=0;i<names.Length;i++)
        {
            if(!act(0,"MZ1 list before "+names[i],"^page How to play: ",new[]{"answer 1"})) return;
            if(!act(0,"MZ1 page of "+names[i],"^page "+names[i]+": "+noJoin,new[]{"answer "+(3+i)})) return;
        }
        act(0,"MZ1 back to the list","^option 7 Back",new[]{"answer 1"});
        act(0,"MZ1 back to the first page","^page Next: ",new[]{"answer 7"});
        if(!act(0,"MZ1 signup",null,new[]{"/tdm"})) return;
        if(act(0,"MZ1 first page in the signup","^option 2 Join Team Deathmatch",new[]{"npc 8588"}) &&
            act(0,"MZ1 list in the signup","^page How to play: ",new[]{"answer 1"}) &&
            act(0,"MZ1 another event has no Join","^page Freeze War: "+noJoin,new[]{"answer 5"}) &&
            act(0,"MZ1 list again","^page How to play: ",new[]{"answer 1"}) &&
            act(0,"MZ1 the open event has Join","^option 2 Join Team Deathmatch",new[]{"answer 4"}))
        {
            players[0].Ask("answer 2",clock,stop);
            act(0,"MZ1 Join leads to the waiting room","^state .* map=1616 x=54 y=65 ",new[]{"state"});
        }
        act(0,"MZ1 the signup is stopped",null,new[]{"/event tdm stop"});
        act(0,"MZ1 back from the waiting room","^state .* map=1002 ",new[]{"state"});
        act(0,"MZ1 the square","^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
    }

    // JL1: every city is found again, and a prisoner comes back into the jail and has no other way out.
    static void BotJail(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Func<int,bool> relogin,Stopwatch clock,CancellationToken stop)
    {
        const uint gate=1060020;
        const string jail="^state .* map=6000 ",ground="^state .* map=1039 ";
        // One tile in every city of PacketHandler.VipPoints.
        foreach(string city in new[]{"300 278 1002","184 275 1011","567 567 1020","502 655 1000","725 574 1015"})
        {
            string home="^state .* map="+city.Split(' ')[2]+" ";
            if(!act(0,"JL1 free in "+city,home,new[]{"/map "+city}) || !act(0,"JL1 free from "+city,ground,new[]{"/map 217 215 1039"}) ||
                !act(0,"JL1 BoxerHuang page for "+city,"^option 1 ",new[]{"npc 600075"})) continue;
            players[0].Ask("answer 1",clock,stop);
            act(0,"JL1 free back in "+city,home,new[]{"state"});
        }
        // The last return leaves us beside the Bird Island guards. A black name can die
        // before its first command there. Log in at the safe square used by CF1 instead.
        if(!act(0,"JL1 safe square before changing PK","^state .* map=1002 x=300 y=278 .* life=[1-9]",new[]{"/map 300 278 1002"})) return;
        act(0,"JL1 bag",null,new[]{"/clearinventory"});
        act(0,"JL1 silver",null,new[]{"/set Money 5000"});
        act(0,"JL1 VIP",null,new[]{"/vip 6"});
        act(0,"JL1 a gate scroll",null,new[]{"/itemid "+gate});
        string scroll=BotAnswer.Thing(look(0),gate,0);
        Action<string,string> closed=(where,here)=>
        {
            act(0,"JL1 gate scroll refused "+where,here,scroll==null?new string[0]:new[]{"item 4 "+scroll});
            string after=look(0);
            note(scroll!=null && BotAnswer.Thing(after,gate,0)==scroll,"JL1 gate scroll kept "+where,after);
            act(0,"JL1 VIP city refused "+where,here,new[]{"vip 1"});
            act(0,"JL1 VIP portal refused "+where,here,new[]{"vip 7"});
        };
        int beforeJail=BotAnswer.Points(players[0].Ask("pk",clock,stop));
        if(beforeJail<0 || !relogin(100)) return;
        if(act(0,"JL1 into the jail",jail,new[]{"/map 29 72 6000"}))
        {
            closed("in the jail",jail);
            // Npc.cs CpAdmin and Player.TryNativePaidNpcService: level 20 and 1,000 silver. Refusal first, then a scoped level 20
            // that goes back to the level of the run; the offline Restore puts back the saved level and experience as well.
            var jl1Level=Regex.Match(players[0].Ask("state",clock,stop),@"^state .* level=(\d+) ",RegexOptions.Multiline);
            int jl1Rank=jl1Level.Success?Int32.Parse(jl1Level.Groups[1].Value):0;
            note(jl1Rank>0,"JL1 level read before CPAdmin",null);
            if(jl1Rank>0 && jl1Rank<20)
            {
                if(act(0,"JL1 CPAdmin page under level 20","^option 1 ",new[]{"npc 1000"}))
                    act(0,"JL1 CPAdmin refuses under level 20","^page .*level 20",new[]{"answer 1"});
                act(0,"JL1 refused: still in the jail with all silver","^state .* map=6000 .* money=5000 ",new[]{"state"});
                act(0,"JL1 level 20 for the Training Ground","^state .* level=20 ",new[]{"/level 20"});
            }
            if(jl1Rank>0 && act(0,"JL1 CPAdmin page","^option 1 ",new[]{"npc 1000"}))
            {
                players[0].Ask("answer 1",clock,stop);
                if(act(0,"JL1 CPAdmin sends to the Training Ground",ground,new[]{"state"}))
                {
                    act(0,"JL1 CPAdmin took 1000 silver once","^state .* money=4000 ",new[]{"state"});
                    closed("as a prisoner",ground);
                    if(act(0,"JL1 BoxerHuang page","^option 1 ",new[]{"npc 600075"}))
                    {
                        players[0].Ask("answer 1",clock,stop);
                        act(0,"JL1 BoxerHuang leads back to the jail",jail,new[]{"state"});
                    }
                }
            }
            if(jl1Rank>0 && jl1Rank<20) act(0,"JL1 original level","^state .* level="+jl1Rank+" ",new[]{"/level "+jl1Rank});
            // From the jail a GM is a prisoner in the Training Ground as well; the login must lead back.
            if(act(0,"JL1 prisoner before logout",jail,new[]{"/map 29 72 6000"}) && act(0,"JL1 prisoner in the Training Ground",ground,new[]{"/map 217 215 1039"}))
            {
                if(!relogin(30)) return;
                act(0,"JL1 login leads back to the jail",jail,new[]{"state"});
                closed("still red",jail);
                act(0,"JL4 Warden holds until white","^page .*30 PK points.*white",new[]{"npc 42"});
                if(!relogin(29)) return;
                act(0,"JL4 white visitor can leave","^state .* map=1002 ",new[]{"item 4 "+scroll});
            }
        }
        act(0,"JL1 the command of a GM is free","^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
        if(!relogin(beforeJail)) return;
        act(0,"JL1 empty bag","^state .* bag=0 ",new[]{"/clearinventory"});
    }

    // The newest VIP line of testbot1: level and end. With seconds, only while testbot1 is out, the end is put so far from now.
    static string BotVip(string password,int seconds)
    {
        using(var c=new MySqlConnection(Conn(User,password)))
        {
            c.Open(); Tls(c);
            const string mine=" FROM bugs WHERE LENGTH(user_name)=0 AND bug LIKE 'vip: %' AND user_id=(SELECT UID FROM accounts WHERE username=@name AND BINARY email=BINARY @mark)";
            using(var q=new MySqlCommand("SELECT id,bug"+mine+" ORDER BY id DESC LIMIT 1",c))
            {
                q.CommandTimeout=10;
                q.Parameters.AddWithValue("@name",BotAccounts[0]);
                q.Parameters.AddWithValue("@mark",BotMark);
                long id; string line;
                using(var r=q.ExecuteReader())
                {
                    if(!r.Read()) return "";
                    id=Convert.ToInt64(r[0]); line=Convert.ToString(r[1]).Substring(5);
                }
                if(seconds==0) return line;
                long end=(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds+seconds;
                line=line.Split(' ')[0]+" "+end;
                q.CommandText="UPDATE bugs SET bug=@line WHERE id=@id";
                q.Parameters.AddWithValue("@line","vip: "+line);
                q.Parameters.AddWithValue("@id",id);
                if(q.ExecuteNonQuery()!=1) throw new InvalidOperationException("VIP clock of testbot1");
                return line;
            }
        }
    }

    internal const string VipPackGiven=@"^text \d+ SYSTEM: Created new item: \S";
    // VP3: packs 1, 3, 2 (refused) and 3 again, then a new login and the end. A character has the UID of its account, so there is no second one to ask.
    static void BotVipPacks(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Func<int,string> kept,Func<string,int,bool> relogin,Stopwatch clock,CancellationToken stop)
    {
        Func<int,string> level=n=>"^vip level="+n+" flags="+(n==0?0:n==1?0x680:0xC6E1)+@"\r?$"; // Player.VipMasks
        act(0,"VP3 empty bag","^state .* bag=0 ",new[]{"/clearinventory"});
        act(0,"VP3 the GM takes the level away",null,new[]{"/vip 0"});
        if(!act(0,"VP3 level 0",level(0),new[]{"viplevel"})) return;
        int[] packs={1,3,2,3},levels={1,3,3,3},days={30,30,30,60};
        for(int i=0;i<packs.Length;i++)
        {
            string label="VP3 pack "+packs[i]+" at step "+(i+1);
            uint type=(uint)(723744+packs[i]);
            // D29-VIPP: "given" counts only when the server says it made the pack; "not possible now" fails here, not later.
            if(!act(0,label+": given",VipPackGiven,new[]{"/itemid "+type})) return;
            string bag0=look(0),pack=BotAnswer.Thing(bag0,type,0);
            if(!note(pack!=null,label+": in the bag",bag0)) return;
            act(0,label+": used",null,new[]{"item 4 "+pack});
            act(0,label+": level "+levels[i],level(levels[i]),new[]{"viplevel"});
            string bag=look(0);
            note((BotAnswer.Thing(bag,type,0)==pack)==(packs[i]==2),label+(packs[i]==2?": stays in the bag":": is used up"),bag);
            string line=kept(0); var part=line.Split(' '); long end;
            double left=part.Length==2 && Int64.TryParse(part[1],out end)?(end-(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds)/86400:-1;
            note(part[0]==levels[i].ToString() && Math.Abs(left-days[i])<0.1,label+": "+days[i]+" days are kept",line);
        }
        act(0,"VP3 empty bag at the end","^state .* bag=0 ",new[]{"/clearinventory"});
        if(!relogin("VP3 new login",0)) return;
        act(0,"VP3 level 3 after a new login",level(3),new[]{"viplevel"});
        if(!relogin("VP3 login before the end",50)) return;
        act(0,"VP3 level 3 before the end",level(3),new[]{"viplevel"});
        string said="";
        for(int i=0;i<3;i++) said+=players[0].Ask("wait 20000",clock,stop)+"\n";
        note(Regex.Matches(said,"VIP level 3 has ended").Count==1,"VP3 the player reads the end once",said);
        act(0,"VP3 level 0 after the end",level(0),new[]{"viplevel"});
        if(!relogin("VP3 login after the end",0)) return;
        act(0,"VP3 level 0 after the end and a new login",level(0),new[]{"viplevel"});
        act(0,"VP3 a level by name",null,new[]{"/vip 1 "+BotAccounts[0]});
        act(0,"VP3 level 1 by name",level(1),new[]{"viplevel"});
        act(0,"VP3 no VIP for the other checks",null,new[]{"/vip 0"});
    }

    // VP1: each button of the VIP window that asks the server, with the levels 0 to 6 and the sentence of every refusal.
    // Reuse the death in BN1 and the open trade in LG1. The guest has no solo cooldown.
    static void BotVipButtons(Func<int,string,string,string[],bool> act,string state,string refusal)
    {
        act(1,"VP1 "+state,@"^text \d+ SYSTEM: "+Regex.Escape(refusal),new[]{"vip 1"});
    }

    static void BotVipButtons(Func<int,string,string,string[],bool> act,uint[] ids)
    {
        Func<string,string> said=words=>@"^text \d+ SYSTEM: "+Regex.Escape(words);
        if(!act(0,"VP1 the square","^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"})) return;
        int[] flags={0,0x680,0xC6A0,0xC6E1,0xEEE3,0xEEEB,0xFFFF}; // Player.VipMasks
        for(int level=6;level>=0;level--)
        {
            act(0,"VP1 /vip "+level,null,new[]{"/vip "+level});
            act(0,"VP1 window of level "+level,"^vip level="+level+" flags="+flags[level]+@"\r?$",new[]{"viplevel"});
        }
        act(0,"VP1 level 0 City Teleport",said("City Teleport needs VIP level 2. Your VIP level is 0."),new[]{"vip 1"});
        act(0,"VP1 level 0 Portal Teleport",said("Portal Teleport needs VIP level 3. Your VIP level is 0."),new[]{"vip 7"});
        act(0,"VP1 level 0 Remote Repair",said("Remote Repair needs VIP level 2. Your VIP level is 0."),new[]{"remoterepair"});
        act(0,"VP1 level 0 Remote Warehouse",said("The Remote Warehouse of this city needs VIP level 1. Your VIP level is 0."),new[]{"remotewarehouse 8"});
        act(0,"VP1 a team teleport without a team",said("You are not in a team."),new[]{"vip 1 1"});
        act(0,"VP1 a place that does not exist",said("This place is not in the list of the teleport."),new[]{"vip 32"});
        act(0,"VP1 level 1",null,new[]{"/vip 1"});
        act(0,"VP1 level 1 Remote Warehouse","^window warehouse open",new[]{"remotewarehouse 8"});
        act(0,"VP1 level 1 City Teleport",said("City Teleport needs VIP level 2. Your VIP level is 1."),new[]{"vip 1"});
        act(0,"VP1 level 2",null,new[]{"/vip 2"});
        // Import-Albetros.sql eventspawns and Market flags 50 and 51 (PlayerShop.FlagDistance).
        if(act(0,"VP1 event arena","^state .* map=1505 ",new[]{"/map 154 85 1505","/map 162 237 1505","/map 101 176 1505","/map 215 196 1505"}))
            act(0,"VP1 event",said("You are in an event. Leave it first."),new[]{"vip 1"});
        if(act(0,"VP1 beside a Market flag","^state .* map=1036 ",new[]{"/map 120 217 1036","/map 120 213 1036"}))
        {
            try
            {
                act(0,"VP1 open booth",null,new[]{"boothopen"});
                act(0,"VP1 booth",said("Close your booth first."),new[]{"vip 1"});
            }
            finally { act(0,"VP1 close booth",null,new[]{"boothclose"}); }
        }
        act(0,"VP1 return for repairs","^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
        act(0,"VP1 level 2 Remote Repair",@"^text \d+ SYSTEM: (All eligible worn equipment has been repaired|No eligible worn items need repair)\.",new[]{"remoterepair"});
        act(0,"VP1 level 2 nothing to repair",said("No eligible worn items need repair."),new[]{"remoterepair"});
        act(0,"VP1 level 2 City Teleport","^state .* map=1011 x=184 y=275 ",new[]{"vip 2"});
        act(0,"VP1 level 2 the time left",@"^text \d+ SYSTEM: City Teleport is not ready yet: (3 minutes|2 minutes( ([1-9]|[1-5]\d) seconds?)?) left\.",new[]{"vip 1"});
        act(0,"VP1 level 2 Portal Teleport",said("Portal Teleport needs VIP level 3. Your VIP level is 2."),new[]{"vip 7"});
        act(0,"VP1 level 3",null,new[]{"/vip 3"});
        act(0,"VP1 level 3 Portal Teleport","^state .* map=1011 x=785 y=472 ",new[]{"vip 13"});
        act(0,"VP1 level 3 the time left",@"^text \d+ SYSTEM: Portal Teleport is not ready yet: (3 minutes|2 minutes( ([1-9]|[1-5]\d) seconds?)?) left\.",new[]{"vip 7"});
        const string square="^state .* map=1002 x=300 y=278 ", phoenix="^state .* map=1011 x=184 y=275 ";
        try
        {
            if(act(0,"VP1 leader in the square",square,new[]{"/map 300 278 1002"}) &&
               act(1,"VP1 guest in the square",square,new[]{"/map 300 278 1002"}) &&
               act(0,"VP1 create team",null,new[]{"teamcreate"}) &&
               act(1,"VP1 request to join",null,new[]{"teamjoin "+ids[0]}) &&
               act(0,"VP1 accept guest",null,new[]{"teamaccept "+ids[1]}))
            {
                act(0,"VP1 team portal requires six",said("Portal Teleport (Team) needs VIP level 6. Your VIP level is 3."),new[]{"vip 7 1"});
                if(act(0,"VP1 team leader reaches Phoenix",phoenix,new[]{"vip 2 1"}) &&
                   act(1,"VP1 invitation names leader and waits for consent",square,new[]{"vipquestion 2"}))
                {
                    act(1,"VP1 guest accepts",phoenix,new[]{"vip 2 3"});
                    act(1,"VP1 acceptance only once",said("This invitation of your team is over."),new[]{"vip 2 3"});
                }
            }
        }
        finally
        {
            act(0,"VP1 dismiss team",null,new[]{"teamdismiss"});
            act(1,"VP1 guest returns",square,new[]{"/map 300 278 1002"});
        }
        act(0,"VP1 no VIP for the other checks",null,new[]{"/vip 0"});
        act(0,"VP1 back in the square","^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
    }

    // FX2: points in vitality and spirit raise life and mana, potions fill up to the new maximum, a forged sum changes nothing.
    static void BotAttributes(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop)
    {
        const uint potion=1000030,pill=1001000; // 500 life and 70 mana (UseItem.cs), more than the test takes away
        Func<string,long[]> ask=line=>BotAnswer.Stats(players[0].Ask(line,clock,stop));
        Func<long[],string> show=x=>x==null?"nothing":String.Join(" ",x);
        var first=ask("stats");
        if(!note(first!=null && first[0]+first[1]+first[2]+first[3]>0 && first.Take(5).All(x=>x<=275),"attributes before the test",show(first))) return;
        int job=Int32.Parse(Regex.Match(look(0),@" class=(\d+) ").Groups[1].Value);
        act(0,"attributes: 50 vitality",null,new[]{"/vit 50"});
        act(0,"attributes: 20 free points",null,new[]{"/stat 20"});
        act(0,"attributes: full life and mana",null,new[]{"/heal"});
        var before=ask("stats");
        var after=ask("points 0 0 10 10");
        string both=show(before)+"\n"+show(after);
        if(before!=null && after!=null)
        {
            note(after[2]==before[2]+10 && after[3]==before[3]+10 && after[4]==before[4]-20,"attributes: 20 points are spent",both);
            // 3 life for each spirit besides; the bonus of a Trojan is rounded on the whole sum.
            long spirit=30*BotAnswer.LifeOf(job,100)/2400,rise=BotAnswer.LifeOf(job,10)+spirit;
            note(Math.Abs(after[6]-before[6]-rise)<=2 && after[8]>=before[8]+50,"attributes: the most life and mana rise",both);
            note(after[5]==before[5] && after[7]==before[7],"attributes: life and mana below the maximum stay",both);
        }
        else note(false,"attributes: an answer",both);
        foreach(uint type in new[]{potion,pill})
        {
            act(0,"command /itemid "+type,null,new[]{"/itemid "+type});
            string mine=BotAnswer.Thing(look(0),type,0);
            act(0,"item: "+type,null,mine==null?new string[0]:new[]{"item 4 "+mine});
        }
        var full=ask("stats");
        note(full!=null && after!=null && full[6]==after[6] && full[5]==full[6] && full[7]==full[8],"attributes: potions fill up to the new maximum",show(full));
        act(0,"attributes: 10 free points",null,new[]{"/stat 10"});
        var honest=ask("stats");
        // The sum of these runs over to 0 and to 5.
        foreach(string forged in new[]{"points 4294967295 1 0 0","points 4294967295 6 0 0","points 11 0 0 0"})
        {
            var kept=ask(forged);
            note(honest!=null && kept!=null && kept.SequenceEqual(honest),"attributes: forged "+forged+" is refused",show(honest)+"\n"+show(kept));
        }
        act(0,"attributes: less vitality",null,new[]{"/vit 20"});
        var cut=ask("stats");
        note(cut!=null && honest!=null && cut[6]<honest[6] && cut[5]==cut[6],"attributes: life above the new maximum is cut",show(cut));
        string[] names={"/str ","/agi ","/vit ","/spi ","/stat "};
        for(int i=0;i<names.Length;i++) act(0,"attributes back: "+names[i].Trim(),null,new[]{names[i]+first[i]});
        var last=ask("stats");
        note(last!=null && last.Take(5).SequenceEqual(first.Take(5)),"attributes as before the test",show(last));
    }

    // Game prints these before WORLD_READY on the same stream.
    static string loginRows, loginFixture;
    static volatile string unknownPortal;
    static void CaptureLoginCheck(object sender,DataReceivedEventArgs e)
    {
        string line=e.Data;
        if(line==null) return;
        if(line.StartsWith("PORTAL_UNKNOWN ",StringComparison.Ordinal)) unknownPortal=line;
        if(line.StartsWith("LOGIN_PLACES_CHECKED ",StringComparison.Ordinal) ||
           line.StartsWith("LOGIN_PLACES_CHECK_FAILED ",StringComparison.Ordinal)) loginRows=line;
        if(line.StartsWith("LOGIN_PLACE_CHECK uid=10000044 ",StringComparison.Ordinal)) loginFixture=line;
    }

    // Before the isolated headless start only. A new account has no character until its first login.
    static int PrepareLoginCheck(string password,bool[] placed)
    {
        using(var c=new MySqlConnection(Conn(User,password)))
        {
            c.Open(); Tls(c);
            if(Convert.ToString(Query(c,"SELECT DATABASE()"))!=Db) throw new InvalidOperationException("Unexpected database");
            using(var tx=c.BeginTransaction(IsolationLevel.Serializable))
            {
                for(int i=0;i<placed.Length;i++)
                {
                    const string target=" characters c JOIN accounts a ON a.UID=c.UID ";
                    const string filter=" WHERE a.username=@name AND BINARY a.email=BINARY @mark AND BINARY c.Name=BINARY @player AND c.UID<>10000044 AND c.Health>0";
                    using(var q=new MySqlCommand("UPDATE"+target+"SET c.Map=1616,c.X=62,c.Y=100,c.PreviousMap=@previous"+filter,c,tx))
                    {
                        q.CommandTimeout=10;
                        q.Parameters.AddWithValue("@name",BotAccounts[i]);
                        q.Parameters.AddWithValue("@mark",BotMark);
                        q.Parameters.AddWithValue("@player",BotNames[i]);
                        q.Parameters.AddWithValue("@previous",i==0?1011:1616);
                        q.ExecuteNonQuery();
                        q.CommandText="SELECT COUNT(*) FROM"+target+filter+" AND c.Map=1616 AND c.X=62 AND c.Y=100 AND c.PreviousMap=@previous";
                        placed[i]=Convert.ToInt32(q.ExecuteScalar())==1;
                    }
                }
                tx.Commit();
            }
            return Count(c,"SELECT COUNT(*) FROM characters");
        }
    }

    // The two test players begin without PK points; those of the last run would hide the first kill.
    static void ClearBotPk(string databasePassword)
    {
        using(var c=new MySqlConnection(Conn(User,databasePassword)))
        {
            c.Open(); Tls(c);
            using(var q=new MySqlCommand("UPDATE characters c JOIN accounts a ON a.UID=c.UID SET c.Pk=0 WHERE a.username IN (@one,@two) AND BINARY a.email=BINARY @mark",c))
            {
                q.CommandTimeout=10;
                q.Parameters.AddWithValue("@one",BotAccounts[0]);
                q.Parameters.AddWithValue("@two",BotAccounts[1]);
                q.Parameters.AddWithValue("@mark",BotMark);
                q.ExecuteNonQuery();
            }
        }
    }

    // BN1: testbot1 hits and kills testbot2 on the Guild War map. Nobody gets a blue name on either screen and the PK points stay; BotPk sees the blue name on another map.
    static void BotWarNames(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop)
    {
        string own="",other="",hit="",blue="";
        for(int i=0;i<8;i++) // a blue name of the steps before runs out by itself
        {
            own=players[0].Ask("pk",clock,stop); other=players[1].Ask("pk",clock,stop);
            if(!Regex.IsMatch(own+"\n"+other,"^blue ",RegexOptions.Multiline)) break;
            players[0].Ask("wait 5000",clock,stop);
        }
        string victim=Regex.Match(other,@"^pk (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        int points=BotAnswer.Points(own);
        if(!note(points>=0 && victim.Length!=0 && !Regex.IsMatch(own+"\n"+other,"^blue ",RegexOptions.Multiline),"BN1 begins without a blue name",own+"\n"+other)) return;
        if(act(0,"BN1 Guild War map","^state .* map=1038 ",new[]{"/map 350 339 1038","/map 162 199 1038","/map 209 177 1038"}))
        {
            var at=Regex.Match(players[0].Ask("state",clock,stop),@" map=1038 x=(\d+) y=(\d+) ");
            if(act(1,"BN1 testbot2 on the Guild War map","^state .* map=1038 ",new[]{"/map "+at.Groups[1].Value+" "+at.Groups[2].Value+" 1038"}))
            {
                act(0,"BN1 PK mode",null,new[]{"pkmode 0"});
                other="";
                for(int i=0;i<60 && BotAnswer.Life(other)!=0;i++) // a hit can miss
                {
                    hit=players[0].Ask("attack "+victim,clock,stop);
                    own=players[0].Ask("pk",clock,stop); other=players[1].Ask("pk",clock,stop);
                    if(Regex.IsMatch(own+"\n"+other,"^blue ",RegexOptions.Multiline)) blue+=own+"\n"+other+"\n";
                }
                bool dead=BotAnswer.Life(other)==0;
                note(dead,"BN1 testbot2 is dead",hit+"\n"+other);
                note(dead && blue.Length==0 && BotAnswer.Points(own)==points,"BN1 no blue name and no PK points on the Guild War map",blue.Length==0?own+"\n"+other:blue);
                if(dead)
                {
                    act(0,"VP1 give fallen guest City Teleport",null,new[]{"/vip 2 "+BotNames[1]});
                    BotVipButtons(act,"dead","Ghosts cannot go to the cities.");
                    act(0,"VP1 clear guest VIP after death",null,new[]{"/vip 0 "+BotNames[1]});
                    act(1,"BN1 revive","^state .* life=[1-9]",new[]{"/revive"});
                }
            }
        }
        for(int i=0;i<2;i++) act(i,"BN1 return "+i,"^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
    }

    // JL7 applies to manual starts too. The server may answer across a minute boundary.
    static bool BotWarPardon(string reply,DateTime at)
    {
        if(at.Minute%30<6) return reply.Contains("option 2 Thanks.") && !reply.Contains("option 255 I see.");
        return reply.Contains("00-05") && reply.Contains("30-35") &&
            reply.Contains("option 255 I see.") && !reply.Contains("option 2 ");
    }

    static void BotWarJail(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop)
    {
        const string jail="^state .* map=6001 x=30 y=76 .* life=[1-9]",city="^state .* map=1002 .* life=[1-9]";
        string job=Regex.Match(look(0),@" class=(\d+) ").Groups[1].Value;
        string victim=Regex.Match(players[1].Ask("pk",clock,stop),@"^pk (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        if(!note(job.Length>0 && victim.Length>0,"JL3 class and target",job+" "+victim)) return;
        string body=players[0].Ask("stats",clock,stop);
        var first=BotAnswer.Stats(body);
        if(!note(first!=null && first.Take(5).All(x=>x<=275),"JL3 attributes before the test",body)) return;
        Func<string,bool> kill=step=>
        {
            players[1].Ask("wait 5500",clock,stop);
            string view=players[1].Ask("pk",clock,stop);
            if(!note(BotAnswer.Life(view)>0 && view.Contains(" map=1038 "),step+" alive at the pole",view)) return false;
            for(int i=0;i<60 && BotAnswer.Life(view)!=0;i++)
            {
                players[0].Ask("attack "+victim,clock,stop);
                view=players[1].Ask("pk",clock,stop);
            }
            return note(BotAnswer.Life(view)==0 && view.Contains(" map=1038 "),step+" killed at the pole",view);
        };
        Func<string,bool> warden=step=>act(1,step+" Warden hours",@"^page .*00-05.*30-35",new[]{"npc 140"});
        Action waitForButton=()=>players[1].Ask("wait 20000",clock,stop); // Player.ReviveSecondsLeft
        bool stopped=false;
        try
        {
            if(!act(0,"JL3 start","The Guild War is on",new[]{"/event guildwar start"}) ||
                !act(0,"JL3 beside the pole","^state .* map=1038 ",new[]{"/map 88 98 1038","/map 87 99 1038","/map 86 98 1038","/map 87 97 1038"})) return;
            var tile=Regex.Match(look(0),@" map=1038 x=(\d+) y=(\d+) ");
            if(!note(tile.Success,"JL3 pole coordinates",tile.Value)) return;
            string here="^state .*"+tile.Value+".* life=[1-9]";
            string[] join={"/map "+tile.Groups[1].Value+" "+tile.Groups[2].Value+" 1038"};
            if(!act(1,"JL3 join at the pole",here,join) || !act(0,"JL3 PK mode",null,new[]{"pkmode 0"}) || !kill("JL3 first")) return;
            try
            {
                if(!act(0,"JL3 Water Taoist","^state .* class=135 ",new[]{"/job 135"}) ||
                    !act(0,"JL3 learn Revive",null,new[]{"/skill 1100 0"}) ||
                    !act(0,"JL3 spirit for Revive",null,new[]{"/spi 40"}) || // 40 * 5 * 6 = 1200 mana, skill 1100 takes 1000
                    !act(0,"JL3 full mana",null,new[]{"/heal"})) return;
                string body135=players[0].Ask("stats",clock,stop);
                var water=BotAnswer.Stats(body135);
                if(!note(water!=null && water[7]>=1000,"JL3 mana for Revive",body135) ||
                    !act(0,"JL3 Water casts on the fallen player","^hit .* to "+victim+" action=24 skill=1100 ",new[]{"skill 1100 "+victim}) ||
                    !act(1,"JL3 alive on the same tile",here,new[]{"state"})) return;
            }
            finally
            {
                act(0,"JL3 restore class","^state .* class="+job+" ",new[]{"/job "+job});
                string[] names={"/str ","/agi ","/vit ","/spi ","/stat "};
                for(int i=0;i<names.Length;i++) act(0,"JL3 restore "+names[i].Trim(),null,new[]{names[i]+first[i]});
                act(0,"JL3 restore life",null,new[]{"/heal"});
                string back=players[0].Ask("stats",clock,stop);
                var last=BotAnswer.Stats(back);
                note(last!=null && last.Take(5).SequenceEqual(first.Take(5)),"JL3 attributes as before the test",back);
            }
            if(!kill("JL3 second")) return;
            waitForButton();
            if(!act(1,"JL3 button to war jail",jail,new[]{"cityrevive"})) return;
            string bag=BotAnswer.Things(look(1));
            act(1,"JL3 Twin City scroll",null,new[]{"/itemid 1060020"});
            string scroll=BotAnswer.NewBagItem(bag,look(1),1060020);
            if(!act(1,"JL3 scroll refused",jail,scroll==null?new string[0]:new[]{"item 4 "+scroll})) return;
            string after=look(1);
            note(BotAnswer.NewBagItem(bag,after,1060020)==scroll,"JL3 same scroll kept",after);
            if(!warden("JL3 running")) return;
            DateTime before=DateTime.Now;
            string reply=players[1].Ask("answer 1",clock,stop);
            DateTime afterReply=DateTime.Now;
            note(BotGood(reply) && (BotWarPardon(reply,before) || BotWarPardon(reply,afterReply)),
                "JL3 Warden follows pardon hours",reply);
            stopped=act(0,"JL3 stop","The Guild War is over",new[]{"/event guildwar stop"});
            if(!stopped || !warden("JL3 stopped") ||
                !act(1,"JL3 immediate pardon","^option 2 Thanks",new[]{"answer 1"})) return;
            players[1].Ask("answer 2",clock,stop); // Travel ends the dialogue without another page.
            if(!act(1,"JL3 Warden releases to Twin City",city,new[]{"state"})) return;
            act(1,"JL3 use the same scroll outside jail",city,new[]{"item 4 "+scroll});
            string released=look(1);
            note(BotGood(released) && !released.Contains("item "+scroll+" "),"JL3 scroll consumed outside jail",released);
            if(!act(1,"JL3 return to idle pole",here,join) || !kill("JL3 outside war")) return;
            waitForButton();
            act(1,"JL3 button outside war","^state .* map=1002 x=300 y=278 .* life=[1-9]",new[]{"cityrevive"});
        }
        finally
        {
            if(!stopped) act(0,"JL3 stop on cleanup","The Guild War is over",new[]{"/event guildwar stop"});
            if(BotAnswer.Life(players[1].Ask("pk",clock,stop))==0) act(1,"JL3 cleanup revive","^state .* life=[1-9]",new[]{"/revive"});
            for(int i=0;i<2;i++) act(i,"JL3 return "+i,city,new[]{"/map 300 278 1002"});
        }
    }

    // FX1: testbot1 kills testbot2 until its name is black. The answer is the points at the end, -1 when it could not begin.
    static int BotPk(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop)
    {
        // The Job Center: neither in Kernel.NoPkMap nor in Kernel.FreePk. 51,70 is the arrival of its portal (Portal.cs).
        if(!act(0,"PK place","^state .* map=1004 ",new[]{"/map 51 70 1004","/map 50 68 1004","/map 48 66 1004"})) return -1;
        var at=Regex.Match(players[0].Ask("state",clock,stop),@" map=1004 x=(\d+) y=(\d+) ");
        if(!act(1,"testbot2 at the PK place","^state .* map=1004 ",new[]{"/map "+at.Groups[1].Value+" "+at.Groups[2].Value+" 1004"})) return -1;
        string own=players[0].Ask("pk",clock,stop);
        string killer=Regex.Match(own,@"^pk (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        string victim=Regex.Match(players[1].Ask("pk",clock,stop),@"^pk (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        int points=BotAnswer.Points(own),kills=0;
        if(!note(points==0 && victim.Length!=0,"PK begins with no points",own)) return -1;
        act(0,"PK mode",null,new[]{"pkmode 0"});
        bool red=false,black=false;
        while(!black && kills<12)
        {
            string hit="",fallen="";
            players[1].Ask("wait 5500",clock,stop); // 5 seconds of protection after each revival
            for(int i=0;i<60 && BotAnswer.Life(fallen)!=0;i++) // a hit can miss
            {
                hit=players[0].Ask("attack "+victim,clock,stop);
                fallen=players[1].Ask("pk",clock,stop);
            }
            bool dead=BotAnswer.Life(fallen)==0;
            if(kills==0 || !dead) note(dead,"PK: testbot2 is dead",hit+"\n"+fallen);
            if(!dead) break;
            kills++;
            own=players[0].Ask("pk",clock,stop);
            string other=players[1].Ask("pk",clock,stop);
            int now=BotAnswer.Points(own);
            if(kills==1) note(BotAnswer.Blue(own,killer) && BotAnswer.Blue(other,killer),"BN1 blue name for both on another map",own+"\n"+other);
            // Every five minutes one point goes; that can fall between two looks.
            bool good=(now==points+10 || now==points+9) && BotAnswer.Coloured(own,killer,now) && BotAnswer.Coloured(other,killer,now);
            bool turnsRed=now>29 && !red;
            black=now>99;
            if(kills==1 || turnsRed || black || !good)
                note(good,"PK kill "+kills+": points and "+(black?"black":now>29?"red":"white")+" name for both",own+"\n"+other);
            red|=turnsRed; points=now;
            if(!act(1,"PK revive "+kills,"^state .* life=[1-9]",new[]{"/revive"}) || !good) break;
        }
        note(red && black,"PK: red name from 30 and black name from 100 points","kills "+kills+" points "+points);
        for(int i=0;i<2;i++) act(i,"PK return "+i,"^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
        return points;
    }

    // What else testbot1 wears in DR1, slot and type. Import-Albetros itemtype: BadgerHat and DeerskinCoat are for Archers (40),
    // LightNecklace, IronRing and OxhideBoots for every class; none of them asks for a sex or a weapon skill.
    static readonly uint[][] DeathDress={new uint[]{1,113003},new uint[]{2,120003},new uint[]{3,133003},new uint[]{6,150003},new uint[]{8,160013}};

    // DR1: testbot1 with the black name of BotPk, hat, necklace, armor, ring, boots and two knives dies by testbot2 until worn things fall. Its client hears "taken off, slot"
    // and then "removed" for each of them, a left knife without a right one goes to the bag, the killer has each thing once.
    // What testbot1 owned before the test goes back to it over the ground. The answer is the PK points at the end.
    // CF1: once the table DetainedItem is there, the Confiscator takes one worn thing at such a death. The first is redeemed, the second claimed.
    internal static int BotDropMap(bool jailReturn) { return jailReturn ? 6000 : 1004; }
    static int BotDeathDrop(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop,KnifeState state,Func<string,string> saved,int points,string password,Func<int,string,Action,bool> relogin)
    {
        bool confiscator=BotKeeper(password,null)!=0;
        int rounds=0;
        const uint knife=613019;
        if(state.Items==null || points<30) return points; // BotKnives or BotPk has already said why
        string start=look(0),blade=state.Blade.ToString(),made="|"+knife+"|"+String.Join("|",DeathDress.Select(x=>x[1].ToString()).ToArray())+"|";
        var peer=BotAnswer.Stats(players[1].Ask("stats",clock,stop));
        string own=Regex.Match(players[0].Ask("pk",clock,stop),@"^pk (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        if(!note(BotGood(start) && peer!=null && own.Length!=0 && BotAnswer.Thing(start,410005,4)==blade,"DR1 before the death",start)) return points;
        var mine=new HashSet<string>(state.Items.Split('\n').Select(row=>row.Split(' ')[0]));
        Func<string,Dictionary<string,string[]>> rows=answer=>BotAnswer.Things(answer).Split('\n').Where(row=>row.Length!=0)
            .Select(row=>row.Split(' ')).ToDictionary(row=>row[0]); // number: number, type, place, amount, plus
        Func<int,string,string,string,int,bool> goTo=(who,step,x,y,map)=>
        {
            int px=Int32.Parse(x),py=Int32.Parse(y);
            return act(who,step,"^state .* map="+map+" ",new[]{"/map "+px+" "+py+" "+map,"/map "+(px+1)+" "+py+" "+map,"/map "+px+" "+(py+1)+" "+map,"/map "+(px-1)+" "+py+" "+map});
        };
        const string lies=@"^ground (\d+) type=(\d+) (\d+),(\d+)";
        // The numbers that lie around this player already.
        Func<int,HashSet<string>> ground=who=>new HashSet<string>(Regex.Matches(look(who),lies,RegexOptions.Multiline).Cast<Match>().Select(g=>g.Groups[1].Value));
        // Ground UIDs are map counters. ItemCheck reserves one tile per drop, so match the
        // visible tile to the marked sender's live receipt before sending pickup.
        Func<int,Match,int,string> receipt=(sender,g,map)=>
        {
            using(var c=new MySqlConnection(Conn(User,password)))
            using(var q=new MySqlCommand("SELECT e.ItemUID FROM GroundItemEscrow e JOIN accounts a ON a.UID=e.SourceUID "+
                "JOIN Items i ON i.UID=e.ItemUID WHERE a.username=@name AND BINARY a.email=BINARY @mark "+
                "AND e.MapID=@map AND e.X=@x AND e.Y=@y AND e.ExpiresTicks>@now AND i.Owner=0 AND i.Position=0 AND i.ID=@type",c))
            {
                c.Open(); Tls(c);
                q.CommandTimeout=10;
                q.Parameters.AddWithValue("@map",map);
                    q.Parameters.AddWithValue("@name",BotAccounts[sender]);
                q.Parameters.AddWithValue("@mark",BotMark);
                q.Parameters.AddWithValue("@type",UInt32.Parse(g.Groups[2].Value));
                q.Parameters.AddWithValue("@x",UInt16.Parse(g.Groups[3].Value));
                q.Parameters.AddWithValue("@y",UInt16.Parse(g.Groups[4].Value));
                q.Parameters.AddWithValue("@now",DateTime.UtcNow.Ticks);
                using(var r=q.ExecuteReader())
                {
                    if(!r.Read()) return null;
                    string uid=Convert.ToUInt32(r.GetValue(0)).ToString();
                    return r.Read()?null:uid;
                }
            }
        };
        Action<int,string,HashSet<string>,string[][],int> take=(who,step,old,things,map)=>
        {
            string view=look(who);
            foreach(Match g in Regex.Matches(view,lies,RegexOptions.Multiline))
            {
                var owned=rows(view);
                var open=things.Where(row=>!owned.ContainsKey(row[0])).ToArray();
                if(open.Length==0) break;
                if(old.Contains(g.Groups[1].Value) || !open.Any(row=>row[1]==g.Groups[2].Value) ||
                    !goTo(who,step+": to the thing",g.Groups[3].Value,g.Groups[4].Value,map)) continue;
                view=look(who);
                var tile=Regex.Matches(view,lies,RegexOptions.Multiline).Cast<Match>()
                    .Where(m=>m.Groups[3].Value==g.Groups[3].Value && m.Groups[4].Value==g.Groups[4].Value).ToArray();
                if(!BotGood(view) || !Regex.IsMatch(view,"^state .* map="+map+" ",RegexOptions.Multiline) || tile.Length!=1 || tile[0].Value!=g.Value) continue;
                string uid=receipt(1-who,g,map);
                if(!open.Any(row=>row[0]==uid && row[1]==g.Groups[2].Value)) continue;
                if(!act(who,step+": pick up",null,new[]{"pickup "+g.Groups[1].Value})) break;
                view=look(who);
                string[] picked;
                if(!note(BotGood(view) && rows(view).TryGetValue(uid,out picked) && picked[2]=="0" && picked[1]==g.Groups[2].Value,
                    step+": received the exact drop "+uid,view)) break;
            }
        };
        bool worn=false;
        // Keep both names away from the five-minute PK decay boundary. Only edit the marked bot while offline.
        // free: JL4 holds a jailed name of 30 points or more, so the red round starts again on the DR1 tile, written while offline.
        Func<int,string,bool,bool> setName=(target,step,free)=>
        {
            if(!relogin(0,step,()=>
            {
                using(var c=new MySqlConnection(Conn(User,password)))
                using(var q=new MySqlCommand("UPDATE characters c JOIN accounts a ON a.UID=c.UID SET c.Pk=@pk"+(free?",c.Map=1004,c.X=51,c.Y=70,c.PreviousMap=1004":"")+" WHERE a.username=@name AND BINARY a.email=BINARY @mark",c))
                {
                    c.Open(); Tls(c);
                    q.Parameters.AddWithValue("@pk",target);
                    q.Parameters.AddWithValue("@name",BotAccounts[0]);
                    q.Parameters.AddWithValue("@mark",BotMark);
                    note(q.ExecuteNonQuery()==1,"CF1 set "+target+" PK points on testbot1",null);
                }
            })) return false;
            string answer=players[0].Ask("pk",clock,stop);
            return note(BotAnswer.Points(answer)==target && BotAnswer.Coloured(answer,null,target),step+": points and colour",answer);
        };
        // Before changing clothes the blade is still worn and nothing in the bag can fall.
        if(confiscator && note(points>=100 && rows(start).Values.All(r=>r[2]!="0"),"CF1 guard: black name and empty bag",start))
        {
            if(!setName(150,"CF1 black name",false)) return points;
            Func<bool> clear=()=>{ string result=players[0].Ask("detained",clock,stop); return BotGood(result) && !Regex.IsMatch(result,"^detained ",RegexOptions.Multiline); };
            note(clear(),"CF1 guard: no earlier detention",null);
            // NewTwinCity.PlaceSpawn: the two guards at the Bird Island portal.
            if(act(0,"CF1 beside a guard",@"^state .* map=1002 x=(522 y=333|533 y=322) ",new[]{"/map 522 333 1002","/map 533 322 1002"}))
            {
                string dead="";
                for(int i=0;i<10 && BotAnswer.Life(dead)!=0;i++)
                {
                    players[0].Ask("wait 1000",clock,stop);
                    dead=players[0].Ask("pk",clock,stop);
                }
                string seen=BotAnswer.Things(look(0));
                note(BotAnswer.Life(dead)==0 && Regex.IsMatch(dead,@"^guardkills=1\r?$",RegexOptions.Multiline) && seen==BotAnswer.Things(start) &&
                    saved(seen)==seen && clear(),"CF1 guard kills without detaining equipment",dead);
                // RecoverNativeDeathOnLogin moves the dead player to the square, outside the portal guards' view.
                if(BotAnswer.Life(dead)!=0 || !relogin(0,"CF1 city recovery",null)) return points;
                string city=players[0].Ask("state",clock,stop);
                string alive=players[0].Ask("pk",clock,stop);
                if(!note(Regex.IsMatch(city,@"^state .* map=1002 x=300 y=278 ",RegexOptions.Multiline) &&
                    BotAnswer.Life(alive)>0 && BotAnswer.Points(alive)>=100 && BotAnswer.Coloured(alive,null,150),
                    "CF1 alive in the square with black name",city+"\n"+alive)) return points;
            }
        }
        if(act(0,"DR1 place","^state .* map=1004 ",new[]{"/map 51 70 1004","/map 50 68 1004","/map 48 66 1004"}) &&
            act(0,"DR1 Archer","^state .* class=45 ",new[]{"/job 45"}))
        {
            for(int i=1;i<=2;i++) act(0,"DR1 knife "+i,null,new[]{"/itemid "+knife});
            act(0,"DR1 strength for the knives",null,new[]{"/str 275"});
            BotWear(act,look,note,state,"DR1 right knife",knife,4);
            BotWear(act,look,note,state,"DR1 left knife",knife,5);
            foreach(var part in DeathDress)
            {
                act(0,"DR1 make "+part[1],null,new[]{"/itemid "+part[1]});
                BotWear(act,look,note,state,"DR1 slot "+part[0],part[1],(int)part[0]);
            }
            act(0,"DR1 weak body",null,new[]{"/str 0"});
            act(0,"DR1 little life",null,new[]{"/vit 1"});
            act(1,"DR1 strong killer",null,new[]{"/str 275"});
            act(1,"DR1 PK mode",null,new[]{"pkmode 0"});
            for(int death=1;death<=(confiscator?16:10) && (confiscator?rounds<2:!worn);death++)
            {
                string label="DR1 death "+death,before=look(0);
                if(confiscator)
                {
                    string colour=players[0].Ask("pk",clock,stop);
                    int pk=BotAnswer.Points(colour);
                    label=rounds==0?"CF1 black death":"CF1 red death "+(death-1);
                    if(!note((rounds==0?pk>=100 && pk<300:pk>=30 && pk<100) && BotAnswer.Coloured(colour,null,pk),label+": name before death",colour)) break;
                }
                var at=Regex.Match(before,@" map=1004 x=(\d+) y=(\d+) ");
                if(!at.Success || !goTo(1,label+": testbot2 comes",at.Groups[1].Value,at.Groups[2].Value,1004)) break;
                players[0].Ask("wait 5500",clock,stop); // 5 seconds of protection after each revival
                players[0].Ask("gone",clock,stop); // empties the list
                var lying=ground(1);
                string hit="",fallen="";
                // JL4 (owner 27 Dec, Player.Kill then SendToJail): a black name killed by a player loses its things first,
                // then lands alive in the jail. Only the red round stays dead on the tile.
                bool toJail=confiscator && rounds==0,inJail=false;
                Func<bool> jailed=()=>Regex.IsMatch(players[0].Ask("state",clock,stop),@"^state .* map=6000 .* life=[1-9]",RegexOptions.Multiline);
                for(int i=0;i<60 && BotAnswer.Life(fallen)!=0 && !inJail;i++) // a hit can miss
                {
                    hit=players[1].Ask("attack "+own,clock,stop);
                    fallen=players[0].Ask("pk",clock,stop);
                    if(toJail && BotAnswer.Life(fallen)!=0) inJail=jailed();
                }
                for(int i=0;i<5 && toJail && !inJail;i++) { players[0].Ask("wait 1000",clock,stop); inJail=jailed(); }
                if(!note(toJail?inJail:BotAnswer.Life(fallen)==0,label+(toJail?": testbot1 is killed and lands alive in the jail":": testbot1 is dead"),hit+"\n"+fallen)) break;
                string frames=players[0].Ask("gone",clock,stop),after=look(0),stored=saved(BotAnswer.Things(after));
                Dictionary<string,string[]> had=rows(before),has=rows(after);
                var lost=had.Values.Where(row=>!has.ContainsKey(row[0])).ToArray();
                bool fell=lost.Any(row=>row[2]!="0"),told=true;
                worn|=fell;
                foreach(var row in had.Values.Where(row=>row[2]!="0"))
                {
                    bool gone=!has.ContainsKey(row[0]),off=gone || has[row[0]][2]!=row[2];
                    int took=Regex.Matches(frames,"^off "+row[0]+" slot="+row[2]+@"\r?$",RegexOptions.Multiline).Count;
                    int removed=Regex.Matches(frames,"^gone "+row[0]+@"\r?$",RegexOptions.Multiline).Count;
                    told&=took==(off?1:0) && removed==(gone?1:0) &&
                        (!gone || Regex.IsMatch(frames,"^off "+row[0]+" slot="+row[2]+@"\r?\n(?:.*\n)*?gone "+row[0]+@"\r?$",RegexOptions.Multiline));
                }
                Func<int,string> hand=place=>has.Values.Where(row=>row[2]==place.ToString()).Select(row=>row[1]).FirstOrDefault()??"0";
                if(fell || !told || stored!=BotAnswer.Things(after))
                {
                    note(told,label+": the window loses each fallen thing, taken off and then removed","before\n"+before+"\nmessages\n"+frames+"\nafter\n"+after);
                    note(stored==BotAnswer.Things(after),label+": the saved things are those of the window","seen\n"+after+"\nsaved\n"+stored);
                    note(hand(4)!="0" || hand(5)=="0",label+": no left weapon without a right one",after);
                    // After a black death the victim has left the PvP map. Observe both hands in the jail.
                    if(inJail) act(1,label+": observer follows to jail","^state .* map=6000 ",new[]{"/map 29 72 6000"});
                    act(1,label+": testbot2 sees the hands of the dead one","^sees "+own+" right="+hand(4)+" left="+hand(5)+@"\r?$",new[]{"hands"});
                    if(inJail) goTo(1,label+": observer back for drops",at.Groups[1].Value,at.Groups[2].Value,1004);
                }
                var held=confiscator?lost.Where(row=>row[2]!="0").ToArray():new string[0][];
                if(confiscator && rounds==0) note(held.Length==1,label+": guaranteed detention",after);
                if(held.Length!=0)
                {
                    lost=lost.Where(row=>row[2]=="0").ToArray();
                    string around=look(1);
                    note(held.Length==1 && !Regex.IsMatch(around,"^ground "+held[0][0]+" ",RegexOptions.Multiline) && !rows(around).ContainsKey(held[0][0]),
                        "CF1 "+label+": one worn thing is kept, it lies nowhere and the killer does not have it",around);
                }
                if(lost.Length!=0)
                {
                    take(1,label+": killer",lying,lost,BotDropMap(false));
                    string loot=look(1);
                    var got=rows(loot);
                    note(lost.All(row=>got.ContainsKey(row[0]) && got[row[0]][2]=="0"),label+": the killer has each fallen thing once",
                        "fallen "+String.Join(" ",lost.Select(row=>row[0]).ToArray())+"\n"+loot);
                }
                if(!inJail && !act(0,label+": revive","^state .* life=[1-9]",new[]{"/revive"})) break;
                foreach(var row in lost.Where(row=>mine.Contains(row[0])))
                {
                    if(!(inJail?act(1,label+": back to testbot1 in the jail","^state .* map=6000 ",new[]{"/map 29 72 6000"}):
                        goTo(1,label+": back to testbot1",at.Groups[1].Value,at.Groups[2].Value,1004))) break;
                    lying=ground(0);
                    if(!act(1,label+": give back "+row[1],null,new[]{"item 37 "+row[0]})) break; // original ItemAction.Drop
                    take(0,label+": testbot1",lying,new[]{row},BotDropMap(inJail));
                    string back=look(0),senderView=look(1),returnedBag=BotAnswer.Things(back);
                    string[] returned;
                    if(!note(BotGood(back) && BotGood(senderView) && rows(back).TryGetValue(row[0],out returned) &&
                        returned[1]==row[1] && returned[2]=="0" && !rows(senderView).ContainsKey(row[0]) && saved(returnedBag)==returnedBag,
                        label+": testbot1 has its own thing again",back+"\n"+senderView)) break;
                }
                // What the test made does not stay with testbot2.
                foreach(var row in lost.Where(row=>!mine.Contains(row[0]) && made.Contains("|"+row[1]+"|")))
                    act(1,label+": testbot2 puts down "+row[1],null,new[]{"item 37 "+row[0]});
                if(held.Length!=0)
                {
                    // A thing of its own always comes back to testbot1.
                    BotConfiscator(players,act,look,note,clock,stop,held[0],rounds==0 || mine.Contains(held[0][0]),saved,password,(who,step)=>relogin(who,step,null),inJail);
                    rounds++;
                    if(rounds==1 && !setName(60,"CF1 red name",inJail)) break;
                    if(!act(0,label+": back from the market","^state .* map=1004 ",new[]{"/map 51 70 1004","/map 50 68 1004","/map 48 66 1004"}) ||
                        !act(1,label+": testbot2 back from the market","^state .* map=1004 ",new[]{"/map 50 68 1004","/map 51 70 1004"})) break;
                    if(rows(look(1)).ContainsKey(held[0][0])) act(1,label+": testbot2 puts down the claimed thing",null,new[]{"item 37 "+held[0][0]});
                    act(1,label+": PK mode",null,new[]{"pkmode 0"}); // a new login forgets it
                }
            }
            note(confiscator?rounds==2:worn,confiscator?"CF1 black and red equipment detained":"DR1 a worn thing fell within ten deaths",null);
        }
        // Whatever failed above: everything back.
        string now=look(0);
        for(int place=5;place>=4;place--)
        {
            string held=BotAnswer.Thing(now,knife,place);
            if(held!=null) act(0,"DR1 back: hand "+place+" empty",null,new[]{"item 6 "+held+" "+place});
        }
        foreach(var part in DeathDress)
        {
            string held=BotAnswer.Thing(now,part[1],(int)part[0]);
            if(held!=null && !mine.Contains(held)) act(0,"DR1 back: slot "+part[0]+" empty",null,new[]{"item 6 "+held+" "+part[0]});
        }
        act(0,"DR1 back: class","^state .* class="+state.Job+" ",new[]{"/job "+state.Job});
        string[] names={"/str ","/agi ","/vit ","/spi ","/stat "};
        for(int i=0;i<names.Length;i++)
        {
            act(0,"DR1 back: "+names[i].Trim(),null,new[]{names[i]+state.Stats[i]});
            act(1,"DR1 back: testbot2 "+names[i].Trim(),null,new[]{names[i]+peer[i]});
        }
        if(BotAnswer.Thing(look(0),410005,4)!=blade) act(0,"DR1 back: blade",null,new[]{"item 4 "+blade+" 4"});
        // Clothes of its own that the test replaced.
        var clothes=rows(start).Values.Where(row=>row[2]!="0" && row[2]!="4").ToArray();
        var bag=rows(look(0));
        foreach(var row in clothes.Where(row=>bag.ContainsKey(row[0]) && bag[row[0]][2]=="0"))
            act(0,"DR1 back: own thing in slot "+row[2],null,new[]{"item 4 "+row[0]+" "+row[2]});
        string end=look(0);
        var last=rows(end);
        if(note(BotAnswer.Thing(end,410005,4)==blade && clothes.All(row=>last.ContainsKey(row[0]) && last[row[0]][2]==row[2]) &&
            last.Values.Count(row=>row[2]!="0")==clothes.Length+1,"DR1 back: it wears what it wore before",end) &&
            Regex.IsMatch(start,@"^state .* bag=0 ",RegexOptions.Multiline))
            act(0,"DR1 back: empty bag","^state .* bag=0 ",new[]{"/clearinventory"});
        for(int i=0;i<2;i++) act(i,"DR1 return "+i,"^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
        int left=BotAnswer.Points(players[0].Ask("pk",clock,stop));
        return left<0?points:left;
    }

    // Without a number: is the table of the Confiscator there? With one: this entry of testbot1 becomes eight days older. Only the test turns the clock.
    static int BotKeeper(string password,string entry)
    {
        using(var c=new MySqlConnection(Conn(User,password)))
        {
            c.Open(); Tls(c);
            if(entry==null) return Count(c,"SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='detaineditem'");
            using(var q=new MySqlCommand("UPDATE DetainedItem d JOIN accounts a ON a.UID=d.LoserUID SET d.DetainedAt=d.DetainedAt-691200 WHERE d.ID=@id AND a.username=@name AND BINARY a.email=BINARY @mark",c))
            {
                q.CommandTimeout=10;
                q.Parameters.AddWithValue("@id",UInt32.Parse(entry));
                q.Parameters.AddWithValue("@name",BotAccounts[0]);
                q.Parameters.AddWithValue("@mark",BotMark);
                return q.ExecuteNonQuery();
            }
        }
    }

    // CF1: testbot1 has lost this thing (number, type, place) to testbot2. Either testbot1 redeems it and testbot2 takes the CPs,
    // or both log in again, the seven days pass and testbot2 takes the thing.
    static void BotConfiscator(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop,string[] thing,bool redeem,Func<string,string> saved,string password,Func<int,string,bool> relogin,bool jailed)
    {
        // jailed: JL4 keeps testbot1 in the jail after a black death, so it uses the jail Confiscator 4542 (same Confiscator.Talk).
        string label=redeem?"CF1 redeem":"CF1 claim";
        Func<int,string> list=who=>players[who].Ask("detained",clock,stop);
        Func<int,long> cps=who=>{ string all=BotPossessions(look(who)); return all==null?-1:Int64.Parse(all.Split(' ')[4]); };
        Func<int,bool> has=who=>BotAnswer.Things(look(who)).Split('\n').Any(row=>row.StartsWith(thing[0]+" "+thing[1]+" 0 ",StringComparison.Ordinal));
        long price=UInt32.Parse(thing[1])%10==9?300:50; // GetDetainPrice of a thing without plus and sockets
        Func<int,int,string,string> entry=(who,mode,days)=>Regex.Match(list(who),@"^detained (\d+) mode="+mode+(mode==2?" item=0 type=0":" item="+thing[0]+" type="+thing[1])+
            @" loser=\d+ hunter=\d+ pay="+(mode==2?price:0)+" price="+price+" days="+days+@"\r?$",RegexOptions.Multiline).Groups[1].Value;
        string id=entry(0,0,"[01]"),same=entry(1,1,"[01]");
        if(!note(id.Length!=0 && id==same,label+": both see the entry and its price",list(0)+"\n"+list(1))) return;
        // Import-Albetros.sql npcs 4542 at 28,68. Use the JL1 landing tile and require a fresh 1034.
        if(redeem)
        {
            for(int i=0;i<2;i++)
            {
                if(!act(i,label+": visit jail "+i,"^state .* map=6000 ",new[]{"/map 29 72 6000"}) ||
                    !act(i,label+": jail page "+i,"^option "+(i+1)+" ",new[]{"npc 4542"})) continue;
                act(i,label+": jail resends the entry "+i,"^detained "+id+" mode="+i+" ",new[]{"detained "+(i+1)});
            }
        }
        string[] near={"/map 213 216 1036","/map 211 212 1036","/map 215 214 1036"};
        for(int i=0;i<2;i++)
        {
            bool cell=i==0 && jailed;
            if(!act(i,label+": to the Confiscator "+i,cell?"^state .* map=6000 ":"^state .* map=1036 ",cell?new[]{"state"}:near)) return;
        }
        for(int i=0;i<2;i++) act(i,label+": page of the Confiscator "+i,"^option "+(i+1)+" ",new[]{i==0 && jailed?"npc 4542":"npc 4450"});
        long first=cps(0),second=cps(1);
        if(!note(first>=0 && second>=0,label+": CPs before",first+" "+second)) return;
        if(redeem)
        {
            act(0,label+": one CP too few",null,new[]{"/set cp "+(price-1)});
            string answer=players[0].Ask("item 32 "+id,clock,stop);
            note(!has(0) && cps(0)==price-1 && entry(0,0,"[01]")==id,label+": refused with too few CPs",answer);
            act(0,label+": enough CPs",null,new[]{"/set cp "+(price+7)});
            answer=players[0].Ask("item 32 "+id,clock,stop);
            string now=look(0),things=BotAnswer.Things(now);
            note(has(0) && cps(0)==7 && list(0).IndexOf("detained "+id+" ",StringComparison.Ordinal)<0,label+": the thing is in the bag for its price",answer+"\n"+now);
            note(saved(things)==things,label+": the database has the same things",now);
            players[0].Ask("item 32 "+id,clock,stop);
            note(cps(0)==7,label+": a second click costs nothing",null);
            note(entry(1,2,"[0-7]")==id || Regex.IsMatch(list(1),"^detained "+id+" mode=2 .* pay="+price+" ",RegexOptions.Multiline),label+": the CPs wait for the killer",list(1));
            // The hunter must have room even for a CP reward. Only clear the DragonBalls made here.
            if(note(Regex.IsMatch(look(1),"^state .* bag=0 ",RegexOptions.Multiline),label+": hunter starts empty",null) &&
                act(1,label+": fill the hunter's bag","^state .* bag=40 ",new[]{"/items 1088000 40"}))
            {
                players[1].Ask("wait 600",clock,stop);
                act(1,label+": full bag refuses CPs",@"^text 2005 SYSTEM: Your bag is full\.\r?$",new[]{"item 33 "+id});
                string full=look(1);
                note(cps(1)==second && list(1).Contains("detained "+id+" mode=2 "),label+": reward still waiting",full);
                if(note(Regex.Matches(full,@"^item \d+ type=1088000 place=0 ",RegexOptions.Multiline).Count==40,label+": only test DragonBalls",full))
                    act(1,label+": make room for the reward","^state .* bag=0 ",new[]{"/clearinventory"});
            }
            for(int i=1;i<=2;i++)
            {
                answer=players[1].Ask("item 33 "+id,clock,stop);
                note(cps(1)==second+price && !has(1) && list(1).IndexOf("detained "+id+" ",StringComparison.Ordinal)<0,label+": the killer has the CPs once, click "+i,answer);
            }
        }
        else
        {
            string answer=players[1].Ask("item 33 "+id,clock,stop);
            note(!has(1) && entry(1,1,"[01]")==id,label+": refused before the seven days are over",answer);
            for(int i=0;i<2;i++)
            {
                if(!relogin(i,label+": new login "+i)) return;
                note(entry(i,i,"1")==id,label+": the entry is there after the login "+i,list(i));
                if(!act(i,label+": at the Confiscator again "+i,"^state .* map=1036 ",near)) return;
            }
            if(!note(BotKeeper(password,id)==1,label+": eight days later",null)) return;
            act(0,label+": enough CPs",null,new[]{"/set cp "+(price+7)});
            answer=players[0].Ask("item 32 "+id,clock,stop);
            note(!has(0) && cps(0)==price+7,label+": too late to redeem",answer);
            for(int i=1;i<=2;i++)
            {
                answer=players[1].Ask("item 33 "+id,clock,stop);
                note(has(1) && !has(0) && cps(1)==second && list(1).IndexOf("detained "+id+" ",StringComparison.Ordinal)<0,label+": the killer has the thing once, click "+i,answer+"\n"+look(1));
            }
        }
        act(0,label+": CPs back",null,new[]{"/set cp "+first});
        act(1,label+": CPs back for testbot2",null,new[]{"/set cp "+second});
    }

    // Snapshot before the lessons. Restore after logout and server shutdown, including on a failed step.
    sealed class KnifeState
    {
        internal uint Blade;
        int bladeFree;

        // The knives put the saved blade in the bag. Player.DropItems can drop it
        // on death unless it is bound. Change only this UID while testbot1 is offline.
        internal void BindBlade(MySqlCommand q,uint owner,bool restore)
        {
            q.Parameters.Clear();
            q.Parameters.AddWithValue("@owner",owner);
            q.Parameters.AddWithValue("@blade",Blade);
            string where=" WHERE Owner=@owner AND UID=@blade AND ID=410005";
            if(!restore)
            {
                q.CommandText="SELECT Free FROM Items"+where+" AND Position=4 FOR UPDATE";
                object value=q.ExecuteScalar();
                if(value==null || value==DBNull.Value) throw new InvalidOperationException("AS1 saved blade missing");
                bladeFree=Convert.ToInt32(value);
            }
            q.Parameters.AddWithValue("@free",restore?bladeFree:1);
            q.CommandText="UPDATE Items SET Free=@free"+where;
            q.ExecuteNonQuery();
            q.CommandText="SELECT COUNT(*) FROM Items"+where+" AND Free=@free";
            if(Convert.ToInt32(q.ExecuteScalar())!=1) throw new InvalidOperationException("AS1 blade binding mismatch");
        }
        internal int Job;
        internal long[] Stats;
        internal string Items;
        internal int Reborns=-1; // before BeReborn; -1: not changed
        internal uint Peer; // testbot2, once its vitality is changed
        internal long PeerVitality;
        internal int WindowLevel;
        internal ulong WindowExperience;
        long[] windowStats;
        internal int RememberLevel(string stats)
        {
            int rank;
            ulong xp;
            if(!Int32.TryParse(Regex.Match(stats,@"^state .* level=(\d+) ",RegexOptions.Multiline).Groups[1].Value,out rank) ||
               rank<1 || !UInt64.TryParse(Regex.Match(stats,@"^experience (\d+)",RegexOptions.Multiline).Groups[1].Value,out xp)) return 0;
            // AS3 and TW1 share one offline restore. Keep the first snapshot.
            if(WindowLevel==0)
            {
                windowStats=BotAnswer.Stats(stats);
                if(windowStats==null) return 0;
                WindowLevel=rank;
                WindowExperience=xp;
            }
            return rank;
        }
        // What AS1, HW1 and DR1 make: knives, bow, blade, katana, spear, shield, arrows, the DragonBalls of the full bag and DeathDress.
        const string Fixtures="613019,500003,410003,601003,560003,900003,1050000,1088000,1088001,113003,120003,133003,150003,160013,201009,202009,120269";

        // Only break newly created test gear while logged out. After Remote Repair just read the committed rows.
        internal bool Talismans(string password,uint owner,bool damage)
        {
            using(var c=new MySqlConnection(Conn(User,password)))
            {
                c.Open(); Tls(c);
                if(owner==0 || Convert.ToString(Query(c,"SELECT DATABASE()"))!=Db) throw new InvalidOperationException("Unexpected bot database or owner");
                using(var tx=c.BeginTransaction(IsolationLevel.Serializable))
                using(var q=new MySqlCommand("",c,tx))
                {
                    if(BotCount(c,tx,"SELECT UID FROM accounts WHERE username=@name AND BINARY email=BINARY @mark",0)!=owner)
                        throw new InvalidOperationException("Unexpected testbot1 account");
                    q.Parameters.AddWithValue("@owner",owner);
                    string filter=" WHERE Owner=@owner AND UID NOT IN ("+Keep(q)+") AND MaxDura>0 AND "+
                        "((ID=201009 AND Position=10) OR (ID=202009 AND Position=11))";
                    q.CommandText=damage ? "UPDATE Items SET Dura=0"+filter+" AND Dura>0" :
                        "SELECT COUNT(DISTINCT Position) FROM Items"+filter+" AND Dura=MaxDura";
                    if((damage?q.ExecuteNonQuery():Convert.ToInt32(q.ExecuteScalar()))!=2) return false;
                    tx.Commit();
                    return true;
                }
            }
        }

        // The starting bag can contain the weapon returned by EM1. Keep every original UID.
        string Keep(MySqlCommand q)
        {
            var keep=new List<string>();
            foreach(string row in Items.Split('\n'))
            {
                string parameter="@keep"+keep.Count;
                q.Parameters.AddWithValue(parameter,UInt32.Parse(row.Split(' ')[0]));
                keep.Add(parameter);
            }
            return String.Join(",",keep);
        }

        // HW1: the saved hands as they were before the repair, a spear in the right one and the blade in the left one. testbot1 is away.
        internal void Forbid(string password,uint owner,uint spear)
        {
            using(var c=new MySqlConnection(Conn(User,password)))
            {
                c.Open(); Tls(c);
                if(owner==0 || Convert.ToString(Query(c,"SELECT DATABASE()"))!=Db) throw new InvalidOperationException("Unexpected bot database or owner");
                using(var tx=c.BeginTransaction(IsolationLevel.Serializable))
                using(var q=new MySqlCommand("",c,tx))
                {
                    q.CommandTimeout=10;
                    if(BotCount(c,tx,"SELECT UID FROM accounts WHERE username=@name AND BINARY email=BINARY @mark",0)!=owner)
                        throw new InvalidOperationException("Unexpected testbot1 account");
                    q.Parameters.AddWithValue("@owner",owner);
                    q.Parameters.AddWithValue("@blade",Blade);
                    q.Parameters.AddWithValue("@spear",spear);
                    q.CommandText="DELETE FROM Items WHERE Owner=@owner AND ID=1088000 AND Position=0 AND UID NOT IN ("+Keep(q)+")"; // room in the bag
                    q.ExecuteNonQuery();
                    q.CommandText="UPDATE Items SET Position=5 WHERE Owner=@owner AND UID=@blade AND Position=4";
                    int moved=q.ExecuteNonQuery();
                    q.CommandText="UPDATE Items SET Position=4 WHERE Owner=@owner AND UID=@spear AND ID=560003 AND Position=0";
                    if(moved+q.ExecuteNonQuery()!=2) throw new InvalidOperationException("The forbidden pair was not made");
                    tx.Commit();
                }
            }
        }

        // AS3: two rebirths for testbot1 while it is away. Class, skills and things stay; Restore takes the rebirths back.
        internal void BeReborn(string password,uint owner)
        {
            using(var c=new MySqlConnection(Conn(User,password)))
            {
                c.Open(); Tls(c);
                if(owner==0 || Convert.ToString(Query(c,"SELECT DATABASE()"))!=Db) throw new InvalidOperationException("Unexpected bot database or owner");
                using(var tx=c.BeginTransaction(IsolationLevel.Serializable))
                using(var q=new MySqlCommand("",c,tx))
                {
                    q.CommandTimeout=10;
                    if(BotCount(c,tx,"SELECT UID FROM accounts WHERE username=@name AND BINARY email=BINARY @mark",0)!=owner)
                        throw new InvalidOperationException("Unexpected testbot1 account");
                    q.Parameters.AddWithValue("@owner",owner);
                    q.CommandText="SELECT Reborns FROM Characters WHERE UID=@owner";
                    Reborns=Convert.ToInt32(q.ExecuteScalar());
                    q.CommandText="UPDATE Characters SET Reborns=2 WHERE UID=@owner";
                    q.ExecuteNonQuery();
                    tx.Commit();
                }
            }
        }

        // Only after server shutdown, with the marked account locked in the transaction.
        // JL1 can end before AS1 has a skill or equipment snapshot. Never restore unrecorded fields.
        internal bool NeedsLevelOnly(bool skillsSaved)
        {
            return WindowLevel!=0 && (!skillsSaved || Items==null);
        }

        // LevelUp can replace base attributes or grant free points before AS1 runs.
        internal string BindAttributes(MySqlCommand q)
        {
            var saved=WindowLevel==0 ? Stats : windowStats;
            for(int i=0;i<5;i++) q.Parameters.AddWithValue("@s"+i,saved[i]);
            string fields="Strength=@s0,Agility=@s1,Vitality=@s2,Spirit=@s3,StatPoints=@s4";
            if(WindowLevel==0) return fields;
            q.Parameters.AddWithValue("@rank",WindowLevel);
            q.Parameters.AddWithValue("@xp",WindowExperience);
            return fields+",Level=@rank,Experience=@xp";
        }

        internal void RestoreLevelOnly(MySqlCommand q,uint owner)
        {
            if(WindowLevel==0) return;
            q.Parameters.Clear();
            q.Parameters.AddWithValue("@owner",owner);
            string fields=BindAttributes(q);
            q.CommandText="UPDATE Characters SET "+fields+" WHERE UID=@owner";
            q.ExecuteNonQuery();
            q.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND "+fields.Replace(","," AND ");
            if(Convert.ToInt32(q.ExecuteScalar())!=1) throw new InvalidOperationException("JL1 level and attributes restore failed");
        }

        internal void Restore(MySqlCommand q,uint owner)
        {
            if(Items==null) return; // no fixture changes yet
            q.Parameters.Clear();
            q.Parameters.AddWithValue("@owner",owner);
            q.Parameters.AddWithValue("@blade",Blade);
            q.Parameters.AddWithValue("@job",Job);
            string attributes="Profession1=@job,"+BindAttributes(q);
            q.CommandText="UPDATE Characters SET "+attributes+" WHERE UID=@owner";
            q.ExecuteNonQuery();
            q.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND "+attributes.Replace(","," AND ");
            if(Convert.ToInt32(q.ExecuteScalar())!=1) throw new InvalidOperationException("Archer attributes restore failed");
            if(Reborns>=0)
            {
                q.Parameters.AddWithValue("@reborns",Reborns);
                q.CommandText="UPDATE Characters SET Reborns=@reborns WHERE UID=@owner";
                q.ExecuteNonQuery();
                q.CommandText="SELECT COUNT(*) FROM Characters WHERE UID=@owner AND Reborns=@reborns";
                if(Convert.ToInt32(q.ExecuteScalar())!=1) throw new InvalidOperationException("Rebirth restore failed");
            }
            if(Peer!=0)
            {
                q.Parameters.AddWithValue("@peer",Peer);
                q.Parameters.AddWithValue("@peerName",BotAccounts[1]);
                q.Parameters.AddWithValue("@peerMark",BotMark);
                q.Parameters.AddWithValue("@vitality",PeerVitality);
                q.CommandText="UPDATE Characters c JOIN accounts a ON a.UID=c.UID SET c.Vitality=@vitality WHERE c.UID=@peer AND a.username=@peerName AND BINARY a.email=BINARY @peerMark";
                q.ExecuteNonQuery();
                q.CommandText="SELECT COUNT(*) FROM Characters c JOIN accounts a ON a.UID=c.UID WHERE c.UID=@peer AND a.username=@peerName AND BINARY a.email=BINARY @peerMark AND c.Vitality=@vitality";
                if(Convert.ToInt32(q.ExecuteScalar())!=1) throw new InvalidOperationException("Peer vitality restore failed");
            }

            string keep=Keep(q);
            q.CommandText="DELETE FROM Items WHERE Owner=@owner AND ID IN ("+Fixtures+") AND Position IN (0,1,2,3,4,5,6,8,10,11,250) AND UID NOT IN ("+keep+")";
            q.ExecuteNonQuery();
            // CF1 stopped half way: its own things come back from the Confiscator, and his entries of testbot1 go.
            q.CommandText="UPDATE Items SET Position=0 WHERE Owner=@owner AND Position=250 AND UID IN ("+keep+")";
            q.ExecuteNonQuery();
            q.CommandText="SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='detaineditem'";
            if(Convert.ToInt32(q.ExecuteScalar())!=0)
            {
                q.CommandText="DELETE FROM DetainedItem WHERE LoserUID=@owner";
                q.ExecuteNonQuery();
            }
            // Both hands were checked before the fixture (blade and empty). The login of HW1 can have left the blade in the left one.
            q.CommandText="UPDATE Items SET Position=0 WHERE Owner=@owner AND (ID IN ("+Fixtures+") AND Position IN (4,5) OR UID=@blade AND Position=5) AND UID IN ("+keep+")";
            q.ExecuteNonQuery();
            q.CommandText="UPDATE Items SET Position=4 WHERE Owner=@owner AND UID=@blade AND ID=410005 AND Position=0";
            q.ExecuteNonQuery();
            // Clothes of its own that DR1 replaced go from the bag to their slot.
            foreach(var row in Items.Split('\n').Select(line=>line.Split(' ')).Where(row=>DeathDress.Any(part=>part[0].ToString()==row[2])))
            {
                q.CommandText="UPDATE Items SET Position="+UInt32.Parse(row[2])+" WHERE Owner=@owner AND UID="+UInt32.Parse(row[0])+" AND Position=0";
                q.ExecuteNonQuery();
            }
            q.CommandText="SELECT UID,ID,Position,Amount,Plus FROM Items WHERE Owner=@owner";
            var rows=new List<string>();
            using(var reader=q.ExecuteReader())
                while(reader.Read()) rows.Add(String.Join(" ",Enumerable.Range(0,5).Select(i=>Convert.ToString(reader.GetValue(i),System.Globalization.CultureInfo.InvariantCulture))));
            if(BotAnswer.Kept(Items,rows)!=Items) throw new InvalidOperationException("Archer equipment or inventory restore failed");
        }
    }

    static Dictionary<int,Tuple<int,uint>> BotKnifeSkills(string password,uint owner,Dictionary<int,Tuple<int,uint>> before,KnifeState state=null,bool levelOnly=false)
    {
        var rows=new Dictionary<int,Tuple<int,uint>>();
        using(var c=new MySqlConnection(Conn(User,password)))
        {
            c.Open(); Tls(c);
            if(owner==0 || Convert.ToString(Query(c,"SELECT DATABASE()"))!=Db) throw new InvalidOperationException("Unexpected bot database or owner");
            using(var tx=c.BeginTransaction(IsolationLevel.Serializable))
            using(var q=new MySqlCommand("",c,tx))
            {
                q.CommandTimeout=10;
                if(BotCount(c,tx,"SELECT UID FROM accounts WHERE username=@name AND BINARY email=BINARY @mark",0)!=owner ||
                    BotCount(c,tx,"SELECT COUNT(*) FROM accounts a JOIN accounts b ON a.UID=b.UID WHERE a.username=@name",0)!=1)
                    throw new InvalidOperationException("Unexpected testbot1 account");
                if(levelOnly)
            {
                state.RestoreLevelOnly(q,owner);
                tx.Commit();
                return rows;
            }
            foreach(int id in new[]{11620,8001,11650,11660,11670,8000,10311,11590,11600,11610,1100})
                {
                    const string where=" WHERE Owner=@owner AND ID=@id";
                    q.Parameters.Clear();
                    q.Parameters.AddWithValue("@owner",owner);
                    q.Parameters.AddWithValue("@id",id);
                    Tuple<int,uint> prior=null;
                    if(before!=null)
                    {
                        if(before.TryGetValue(id,out prior))
                        {
                            // An unchanged UPDATE can report zero even when the row exists.
                            q.CommandText="SELECT COUNT(*) FROM Skills"+where;
                            q.CommandText=Convert.ToInt32(q.ExecuteScalar())==0
                                ? "INSERT INTO Skills (Owner,ID,Level,Exp) VALUES (@owner,@id,@level,@exp)"
                                : "UPDATE Skills SET Level=@level,Exp=@exp"+where;
                            q.Parameters.AddWithValue("@level",prior.Item1);
                            q.Parameters.AddWithValue("@exp",prior.Item2);
                        }
                        else q.CommandText="DELETE FROM Skills"+where;
                        q.ExecuteNonQuery();
                    }
                    q.CommandText="SELECT Level,Exp FROM Skills"+where;
                    using(var r=q.ExecuteReader())
                        while(r.Read()) rows.Add(id,Tuple.Create(Convert.ToInt32(r[0]),Convert.ToUInt32(r[1])));
                    Tuple<int,uint> current;
                    rows.TryGetValue(id,out current);
                    if(before!=null && !Object.Equals(prior,current)) throw new InvalidOperationException("Skill restore failed for "+id);
                }
                if(state!=null)
                {
                    // Undo the binding even if login failed before the equipment snapshot.
                    if(before!=null) state.Restore(q,owner);
                    state.BindBlade(q,owner,before!=null);
                }
                tx.Commit();
            }
        }
        return rows;
    }

    // HW1: one-handers, a two-hander and one-handers again. After each step the bag and the hands that testbot1 was told equal the database,
    // and testbot2 sees the same weapons. Runs after BotKnives, whose snapshot also covers what is made here.
    static void BotHands(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop,KnifeState state,Func<string,string> saved,bool perseverance,Func<bool> relogin)
    {
        const uint blade=410003,katana=601003,spear=560003,shield=900003,bow=500003,arrows=1050000,filler=1088000;
        if(state.Items==null) return; // BotKnives has already said why
        string start=look(0);
        string own=Regex.Match(players[0].Ask("form",clock,stop),@"^form (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        if(!note(BotGood(start) && own.Length!=0 && BotAnswer.Thing(start,410005,4)==state.Blade.ToString(),"HW1 testbot1 before the weapons",start)) return;
        Func<string,int,uint> held=(now,place)=>
        {
            var m=Regex.Match(now,@"^item \d+ type=(\d+) place="+place+" ",RegexOptions.Multiline);
            return m.Success?UInt32.Parse(m.Groups[1].Value):0;
        };
        Func<string,uint,uint,bool> same=(step,right,left)=>
        {
            string now=look(0),all=BotAnswer.Things(now),stored=saved(all);
            bool good=note(BotGood(now) && held(now,4)==right && held(now,5)==left && stored==all,"HW1 "+step+": hands and bag","seen\n"+now+"\nsaved\n"+stored);
            return act(1,"HW1 "+step+": testbot2 sees it","^sees "+own+" right="+right+" left="+left+@"\r?$",new[]{"hands"}) && good;
        };
        Func<string,string,int,string,bool> useUid=(step,mine,place,sentence)=>
        {
            if(sentence!=null) players[0].Ask("wait 600",clock,stop); // SendMessage discards a line within 500 ms of another one
            return act(0,"HW1 "+step,sentence==null?null:"^text 2005 SYSTEM: "+Regex.Escape(sentence)+@"\r?$",mine==null?new string[0]:new[]{"item 4 "+mine+" "+place});
        };
        Func<string,uint,int,string,bool> use=(step,type,place,sentence)=>
            useUid(step,BotAnswer.NewBagItem(state.Items,look(0),type),place,sentence);
        Action<uint> make=type=>act(0,"HW1 make "+type,null,new[]{"/itemid "+type});

        // HW2: send both choices explicitly. Matching types alone cannot prove a right-hand replacement.
        const uint knife=613019;
        make(blade); make(blade); make(knife); make(knife); make(spear);
        foreach(int job in new[]{25,15,55,45})
        {
            string label="HW2 job "+job;
            uint type=job==45?knife:blade;
            act(0,label,"^state .* class="+job+" ",new[]{"/job "+job});
            use(label+" first",type,4,null); same(label+" empty left",type,0);
            string next=BotAnswer.NewBagItem(state.Items,look(0),type);
            act(0,label+" replace",null,next==null?new string[0]:new[]{"item 4 "+next+" 4"});
            same(label+" right",type,0);
            string replaced=look(0);
            note(next!=null && BotAnswer.Thing(replaced,type,4)==next,label+" replacement UID",replaced);
            // OH1 redirects a second ordinary blade for a Warrior to the right hand.
            // Identical types must actually exchange UIDs. The illegal knife test below still has to refuse.
            string second=BotAnswer.NewBagItem(state.Items,replaced,type);
            useUid(label+" second",second,5,null);
            same(label+" left",type,job==25?0u:type);
            if(job==25)
            {
                string swapped=look(0);
                note(BotGood(swapped) && !String.IsNullOrEmpty(next) && !String.IsNullOrEmpty(second) &&
                    next!=second && BotAnswer.Thing(swapped,type,4)==second &&
                    Regex.IsMatch(swapped,"^item "+next+" type="+type+" place=0 ",RegexOptions.Multiline) &&
                    held(swapped,5)==0,label+" OH1 right swap and displaced UID",swapped);
                // Albetros PassJobReq applies even after rebirth below level 70.
                act(0,label+" equip as Archer","^state .* class=45 ",new[]{"/job 45"});
                string firstKnife=BotAnswer.NewBagItem(state.Items,look(0),knife);
                useUid(label+" knife",firstKnife,4,null);
                same(label+" Archer knife",knife,0);
                string archer=look(0);
                string spareKnife=BotAnswer.NewBagItem(state.Items,archer,knife);
                act(0,label+" back to Warrior","^state .* class=25 ",new[]{"/job 25"});
                same(label+" single knife",knife,0);
                string beforeRefusal=look(0);
                bool ready=note(BotKnifeJobChange(archer,beforeRefusal,firstKnife,spareKnife),label+" single knife UIDs",
                    "Archer\n"+archer+"\nWarrior\n"+beforeRefusal);
                useUid(label+" second knife",ready?spareKnife:null,5,"Only Archers can hold a throwing knife in the left hand.");
                same(label+" refused knife",knife,0);
                string afterRefusal=look(0);
                note(BotKnifeRefusal(beforeRefusal,afterRefusal,firstKnife,spareKnife),label+" refused knife UIDs",
                    "before\n"+beforeRefusal+"\nafter\n"+afterRefusal);
            }
            use(label+" reset",spear,4,null); same(label+" reset",spear,0);
        }
        act(0,"HW1 Ninja","^state .* class=55 ",new[]{"/job 55"});
        make(katana);
        for(int round=1;round<=2;round++)
        {
            use("katana "+round,katana,4,null); same("katana "+round,katana,0);
            use("blade beside the katana "+round,blade,5,null); same("katana and blade "+round,katana,blade);
            use("spear "+round,spear,4,null); same("the spear takes both off "+round,spear,0);
        }
        use("blade beside the spear",blade,5,"Take off the two-handed weapon first."); same("refused blade",spear,0);

        act(0,"HW1 Trojan","^state .* class=15 ",new[]{"/job 15"});
        for(int round=1;round<=2;round++)
        {
            use("first blade "+round,blade,4,null); use("second blade "+round,blade,5,null); same("two blades "+round,blade,blade);
            if(round==1) { use("spear for the Trojan",spear,4,null); same("the spear takes two blades off",spear,0); }
        }

        act(0,"HW1 Warrior","^state .* class=25 ",new[]{"/job 25"});
        make(shield);
        use("shield",shield,5,null); same("blade and shield",blade,shield);
        if(!perseverance)
        {
            use("spear for the Warrior",spear,4,null); same("the spear takes the shield off",spear,0);
            use("shield beside the spear",shield,5,"You can`t equip a shield while you`ve equipped a two-handed weapon."); same("refused shield",spear,0);
            act(0,"HW1 learn Perseverance",null,new[]{"/skill 10311 0"});
            use("shield with Perseverance",shield,5,null); same("spear and shield",spear,shield);
            use("blade for the spear",blade,4,null); same("the shield stays beside the blade",blade,shield);
        }
        use("spear with Perseverance",spear,4,null); same("the shield stays beside the spear",spear,shield);
        string wornShield=BotAnswer.Thing(look(0),shield,5);
        if(!relogin()) return;
        same("saved Perseverance after login actions 75 and 76",spear,shield);
        note(!String.IsNullOrEmpty(wornShield) && BotAnswer.Thing(look(0),shield,5)==wornShield,
            "HW1 same shield after login",look(0));

        act(0,"HW1 Archer","^state .* class=45 ",new[]{"/job 45"});
        make(bow); make(arrows);
        use("bow",bow,4,null); same("the bow takes the shield off",bow,0);
        use("arrows",arrows,5,null); same("bow and arrows",bow,arrows);
        use("spear for the bow",spear,4,null); same("the spear takes the arrows off",spear,0);
        use("arrows beside the spear",arrows,5,"Arrows go only with a bow."); same("refused arrows",spear,0);

        act(0,"HW1 Trojan again","^state .* class=15 ",new[]{"/job 15"});
        use("first blade again",blade,4,null); use("second blade again",blade,5,null);
        string count=Regex.Match(look(0),@"^state .* bag=(\d+) ",RegexOptions.Multiline).Groups[1].Value;
        if(note(count.Length!=0 && Int32.Parse(count)<40,"HW1 room for the DragonBalls",count) &&
            act(0,"HW1 full bag","^state .* bag=40 ",new[]{"/items "+filler+" "+(40-Int32.Parse(count))}))
        {
            use("spear with a full bag",spear,4,"Your bag is full. Make room for the weapon in your left hand first."); same("nothing changed with a full bag",blade,blade);
            string ball=BotAnswer.NewBagItem(state.Items,look(0),filler);
            act(0,"HW1 one DragonBall less","^state .* bag=39 ",ball==null?new string[0]:new[]{"item 37 "+ball}); // original ItemAction.Drop
        }

        // Whatever failed above: the blade of testbot1, an empty left hand and its class again.
        act(0,"HW1 back: blade",null,new[]{"item 4 "+state.Blade+" 4"});
        string remains=Regex.Match(look(0),@"^item (\d+) type=\d+ place=5 ",RegexOptions.Multiline).Groups[1].Value;
        if(remains.Length!=0) act(0,"HW1 back: left hand empty",null,new[]{"item 6 "+remains+" 5"});
        act(0,"HW1 back: class","^state .* class="+state.Job+" ",new[]{"/job "+state.Job});
        same("back",410005,0);
        if(Regex.IsMatch(start,@"^state .* bag=0 ",RegexOptions.Multiline)) act(0,"HW1 back: empty bag","^state .* bag=0 ",new[]{"/clearinventory"});
    }

    // AS1: an Archer with two knives turns PathOfShadow on and off. testbot2 arrives while it is on (10014) and stays for the changes (10017).
    // The Training Ground asks for no arrows. Afterwards testbot1 has its class, its attributes and its blade again.
    static void BotKnives(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop,KnifeState state)
    {
        const uint blade=410005,knife=613019,bow=500003; // the knives of the owner; BambooBow
        const string on="131072",off="0"; // Effect3.PathOfShadow
        string start=look(0),worn=BotAnswer.Thing(start,blade,4);
        string job=Regex.Match(start,@" class=(\d+) ").Groups[1].Value;
        string own=Regex.Match(players[0].Ask("form",clock,stop),@"^form (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        var first=BotAnswer.Stats(players[0].Ask("stats",clock,stop));
        if(!note(BotGood(start) && worn==state.Blade.ToString() && job.Length!=0 && own.Length!=0 && first!=null &&
            !Regex.IsMatch(start,@"^item \d+ type=\d+ place=5 ",RegexOptions.Multiline),"AS1 testbot1 before the knives",start)) return;
        state.Job=Int32.Parse(job);
        state.Stats=first;
        state.Items=BotAnswer.Things(start);
        Func<string,string[]> cast=line=>{ players[0].Ask("wait 1000",clock,stop); return new[]{line}; }; // 750 ms between two casts
        Action<string,string> shown=(step,value)=>
        {
            act(0,step+", testbot1","^form "+own+" third="+value+@"\r?$",new[]{"form"});
            act(1,step+", testbot2","^sees "+own+" third="+value+@"\r?$",new[]{"form"});
        };
        Func<string,uint,int,bool> wear=(step,type,place)=>BotWear(act,look,note,state,step,type,place);
        if(act(0,"AS1 Training Ground","^state .* map=1039 ",BotTraining) &&
            act(0,"AS1 Archer","^state .* class=45 ",new[]{"/job 45"}) &&
            act(0,"AS2 fixed strength",null,new[]{"/str 275"}) &&
            act(0,"AS1 learn PathOfShadow",null,new[]{"/skill 11620 0"}) &&
            act(0,"AS1 learn Scatter",null,new[]{"/skill 8001 0"}))
        {
            string there=look(0),stake=BotAnswer.Near(there,"stake",1);
            var at=Regex.Match(there,@"^state .* map=1039 x=(\d+) y=(\d+) ",RegexOptions.Multiline);
            string spot=at.Groups[1].Value+" "+at.Groups[2].Value;
            note(stake!=null,"AS1 a stake beside testbot1",there);
            const string sentence=@"^text 2005 SYSTEM: Put a Throwing Knife in your right hand first\.\r?$";
            act(0,"AS1 the sentence without a knife",sentence,cast("skill 11620"));
            act(0,"AS1 no form without a knife","^form "+own+" third="+off+@"\r?$",new[]{"form"});
            for(int i=1;i<=2;i++) act(0,"AS1 knife "+i,null,new[]{"/itemid "+knife});
            if(wear("AS1 knife in the right hand",knife,4) && wear("AS1 knife in the left hand",knife,5))
            {
                string begins="^hit "+own+" to "+own+@" action=24 skill=11620 damage=1\r?$",ends="^hit "+own+@" to 0 action=24 skill=11620 damage=0\r?$";
                act(0,"AS1 PathOfShadow on",begins,cast("skill 11620"));
                act(1,"AS1 testbot2 arrives later","^state .* map=1039 x="+spot.Replace(" "," y=")+" ",new[]{"/map "+spot+" 1039"});
                shown("AS1 the form is seen on arrival",on);
                act(0,"AS1 no bow skill in the form",@"^text 2005 SYSTEM: You cannot use bow skills in this form\.",cast("skill 8001 "+(stake??own)));
                act(0,"AS1 PathOfShadow off",ends,cast("skill 11620"));
                shown("AS1 the form is over",off);
                act(0,"AS1 PathOfShadow on again",begins,cast("skill 11620"));
                shown("AS1 the form is seen by who stands there",on);
                foreach(string skill in new[]{"11650","11660","11670","8000"}) act(0,"AS2 learn "+skill,null,new[]{"/skill "+skill+" 0"});
                if(stake!=null)
                {
                    // Compare the same rank and stake, removing MortalWound's independent 1.5x critical roll.
                    Func<string,double> wound=step=>
                    {
                        string answer=players[0].Ask(cast("skill 11660 "+stake)[0],clock,stop);
                        var hit=Regex.Match(answer,"^hit "+own+" to "+stake+@" action=24 skill=11660 damage=([1-9]\d*) activation=(\d+)\r?$",RegexOptions.Multiline);
                        if(!note(BotGood(answer) && hit.Success,step,answer)) return 0;
                        return UInt32.Parse(hit.Groups[1].Value)/(hit.Groups[2].Value=="4"?1.5:1.0);
                    };
                    double plain=wound("AS2 MortalWound");
                    // D29-WAVE: one cast and one hit cursor from before it to a 2 s deadline (QA-20261229: the hit came 192 ms late).
                    act(0,"AS2 BlisteringWave","^hit "+own+" to "+stake+" action=24 skill=11650 damage=[1-9]",cast("skillwait 11650 "+stake+" 2000"));
                    act(0,"AS2 SpiritFocus begins",null,cast("skill 11670"));
                    for(int viewer=0;viewer<2;viewer++)
                        act(viewer,"SF1 charge before completion for testbot"+(viewer+1),
                            "^charge "+own+@" pictures=1 sounds=1 finishes=0\r?$",new[]{"charge"});
                    act(0,"AS2 SpiritFocus after five seconds","^hit "+own+" to "+own+@" action=24 skill=11670 damage=1\r?$",new[]{"wait 6000"});
                    for(int viewer=0;viewer<2;viewer++)
                        act(viewer,"SF1 one picture, sound and finish for testbot"+(viewer+1),
                            "^charge "+own+@" pictures=1 sounds=1 finishes=1\r?$",new[]{"charge"});
                    act(0,"SF1 caster ready",@"^focus on\r?$",new[]{"form"});
                    act(1,"SF1 leave the charged caster","^state .* map=1002 ",new[]{"/map 300 278 1002"});
                    act(1,"SF1 return during status 28","^state .* map=1039 ",new[]{"/map "+spot+" 1039"});
                    act(1,"SF1 ready on arrival","^focus "+own+@" on\r?$",new[]{"charge"});
                    // SpiritFocus has stopped Wave repeats on 1039. LevelUp can reset Strength on any repeat.
                    act(0,"AS2 restore strength before focused hit","^text 2011 SYSTEM: Attack: 414-447 ",new[]{"/str 275"});
                    double focused=wound("AS2 MortalWound with SpiritFocus");
                    act(0,"SF1 caster spent the charge",@"^focus off\r?$",new[]{"form"});
                    act(1,"SF1 observer sees it spent","^focus "+own+@" off\r?$",new[]{"charge"});
                    // A finished charge ends its picture itself. A broken one is taken away from both, once.
                    for(int viewer=0;viewer<2;viewer++)
                        act(viewer,"SF1 no early end of a full charge for testbot"+(viewer+1),"^broken "+own+@" pictures=1 ends=0\r?$",new[]{"charge"});
                    act(0,"SF1 a charge to break",null,cast("skill 11670"));
                    act(0,"SF1 leaving the form breaks the charge",ends,cast("skill 11620"));
                    for(int viewer=0;viewer<2;viewer++)
                        act(viewer,"SF1 the picture of a broken charge ends for testbot"+(viewer+1),"^broken "+own+@" pictures=2 ends=1\r?$",new[]{"charge"});
                    act(0,"SF1 the form again",begins,cast("skill 11620"));
                    // Client5987Itemtypes 613019: 93-115. CalculateAttack halves the left knife.
                    // Check each roll independently against PlayerToSob at rank zero (4x, then 4x * 2.5).
                    const int low=275+93+93/2, high=275+115+115/2;
                    note(plain%4==0 && plain>=low*4 && plain<=high*4 &&
                        focused%10==0 && focused>=low*10 && focused<=high*10,
                        "AS2 SpiritFocus increases damage","plain="+plain+" focused="+focused);
                    // AS3: the three others. 655360 is the form with KineticSpark, 393216 the form with BladeFlurry.
                    foreach(string skill in new[]{"11590","11600","11610"}) act(0,"AS3 learn "+skill,null,new[]{"/skill "+skill+" 0"});
                    string strikes="^hit "+own+" to "+stake+" action=24 skill=";
                    act(0,"AS3 KineticSpark on","^hit "+own+" to "+own+@" action=24 skill=11590 damage=1\r?$",cast("skill 11590"));
                    shown("AS3 KineticSpark is seen","655360");
                    // The throw goes on by itself, one a second. At 22 percent 40 throws without a spark come once in 20000 runs.
                    string thrown=players[0].Ask(cast("attack "+stake)[0],clock,stop);
                    for(int i=0;i<5 && !Regex.IsMatch(thrown,strikes+"11590 damage=[1-9]",RegexOptions.Multiline);i++) thrown+="\n"+players[0].Ask("wait 8000",clock,stop);
                    note(BotGood(thrown) && Regex.IsMatch(thrown,strikes+"11590 damage=[1-9]",RegexOptions.Multiline),"AS3 a throw fragments",thrown);
                    BotSparkOff(line=>players[0].Ask(line,clock,stop),note,own,"AS3 KineticSpark off");
                    shown("AS3 KineticSpark is over",on);
                    string stormCast=players[0].Ask(cast("skill 11600 "+stake)[0],clock,stop);
                    note(BotGood(stormCast) && Regex.IsMatch(stormCast,"^hit "+own+@" to 0 action=24 skill=11600 damage=0\r?$",RegexOptions.Multiline),
                        "AS3 DaggerStorm",stormCast);
                    act(1,"AS3 testbot2 sees the storm",@"^trap 9\d{5} look=50 ",new[]{"traps"});
                    string stormWait=players[0].Ask("wait 5000",clock,stop);
                    note(BotGood(stormWait) && BotStormMissed(stormCast,stormWait,stake),
                        "AS3 DaggerStorm leaves the stake alone",stormCast+"\n"+stormWait);
                    act(1,"AS3 the storm is over",@"^traps 0\r?$",new[]{"traps"});
                    act(0,"AS3 DaggerStorm waits 20 seconds",@"^text 2005 SYSTEM: DaggerStorm is ready again in \d+ seconds\.",cast("skill 11600 "+stake));
                    act(0,"AS3 full XP circle",null,new[]{"/xp"});
                    act(0,"AS3 BladeFlurry begins",null,cast("skill 11610"));
                    shown("AS3 BladeFlurry is seen","393216");
                    act(0,"AS3 BladeFlurry hits",strikes+"11610 damage=[1-9]",cast("skill 11610"));
                    BotKnifeTargets(players,act,look,note,clock,stop,state,own,"AS3 Archer");
                    bool returned=true,revivedArcher=false;
                    for(int i=0;i<2;i++)
                    {
                        string health=players[i].Ask("pk",clock,stop);
                        int life=BotAnswer.Life(health);
                        // Keep an unexpected death as a failure even when recovery succeeds.
                        note(BotGood(health) && life>0,"AS3 alive before stake return "+i,health);
                        if(!BotGood(health) || life<0) { returned=false; continue; }
                        if(life==0)
                        {
                            players[i].Ask("wait 20000",clock,stop);
                            if(!act(i,"AS3 revive before stake return "+i,"^state .* life=[1-9]",new[]{"cityrevive"}))
                            { returned=false; continue; }
                            if(i==0) revivedArcher=true;
                        }
                        string move=players[i].Ask("/map "+spot+" 1039",clock,stop);
                        returned &= note(BotMapArrival(move,"1039 x="+spot.Replace(" "," y=")),"AS3 back at the stake "+i,move);
                    }
                    if(!returned) goto RestoreKnives;
                    if(revivedArcher && !act(0,"AS3 PathOfShadow after stake return",begins,cast("skill 11620"))) goto RestoreKnives;
                    string stakeForm=players[0].Ask("form",clock,stop);
                    if(!note(BotSparkForm(stakeForm,own,false),"AS3 knife form at the stake",stakeForm)) goto RestoreKnives;
                    if(!act(0,"AS3 strength again","^text 2011 SYSTEM: Attack: 414-447 ",new[]{"/str 275"})) goto RestoreKnives;
                    if(!act(0,"AS2 charge before changing weapons","^state .* life=[1-9]",cast("skill 11670"))) goto RestoreKnives;
                    if(!act(0,"AS2 ready before form exit","^hit "+own+" to "+own+@" action=24 skill=11670 damage=1\r?$",new[]{"wait 6000"})) goto RestoreKnives;
                    string chargedForm=players[0].Ask("form",clock,stop);
                    if(!note(BotFocusReady(chargedForm,own,spot),"AS2 Focus active before removing knife",chargedForm)) goto RestoreKnives;
                }
                // HW1 returns the pair together when the right weapon comes off.
                string hands=look(0),rightKnife=BotAnswer.Thing(hands,knife,4),leftKnife=BotAnswer.Thing(hands,knife,5);
                if(!note(BotGood(hands) && rightKnife!=null && leftKnife!=null && rightKnife!=leftKnife,
                    "AS1 both knives before removal",hands)) goto RestoreKnives;
                if(!act(0,"AS1 right knife off",null,new[]{"item 6 "+rightKnife+" 4"})) goto RestoreKnives;
                string bag=look(0);
                if(!note(BotKnivesReturned(bag,rightKnife,leftKnife),"AS1 left knife off",bag)) goto RestoreKnives;
                shown("AS1 the form ends with the right knife",off);
                act(0,"AS1 the sentence after both knives come off",sentence,cast("skill 11620"));
                if(act(0,"AS1 bow",null,new[]{"/itemid "+bow}) && wear("AS1 bow in the right hand",bow,4) && stake!=null)
                {
                    // FullBackup itemtype 500003 (9-12), spellinfo 8000 (30150).
                    // PlayerToSob halves attack. Only the first shot adds 150 percent.
                    foreach(bool boosted in new[]{true,false})
                    {
                        // Training Ground repeats the packet through Threads.Attack after 750 ms.
                        string answer=players[0].Ask(boosted?cast("skill 8000 "+stake)[0]:"wait 1800",clock,stop);
                        var hit=Regex.Match(answer,"^hit "+own+" to "+stake+@" action=24 skill=8000 damage=([1-9]\d*) activation=(\d+)\r?$",RegexOptions.Multiline);
                        double factor=boosted?3.0:1.5;
                        bool valid=hit.Success && Enumerable.Range(275+9,4).Any(attack=>
                        {
                            int damage=(int)(attack*.5*factor);
                            if(hit.Groups[2].Value=="4") damage=(int)(damage*1.5);
                            return damage==Int32.Parse(hit.Groups[1].Value);
                        });
                        note(BotGood(answer) && valid,boosted?"AS2 focused RapidFire after form exit":"AS2 RapidFire spends Focus once",answer);
                    }
                    act(0,"AS1 a bow skill after the form","^hit "+own+" to "+stake+" action=24 skill=8001 damage=[1-9]",cast("skill 8001 "+stake).Concat(new[]{"wait 1800"}).ToArray());
                }
            }
        }
        RestoreKnives:
        // Whatever failed above: everything back.
        string left=BotAnswer.Thing(look(0),knife,5);
        if(left!=null) act(0,"AS1 back: left hand empty",null,new[]{"item 6 "+left+" 5"});
        act(0,"AS1 back: class","^state .* class="+job+" ",new[]{"/job "+job});
        string[] names={"/str ","/agi ","/vit ","/spi ","/stat "};
        for(int i=0;i<names.Length;i++) act(0,"AS1 back: "+names[i].Trim(),null,new[]{names[i]+first[i]});
        if(BotAnswer.Thing(look(0),blade,4)!=worn) act(0,"AS1 back: blade",null,new[]{"item 4 "+worn+" 4"});
        string end=look(0);
        if(note(BotAnswer.Thing(end,blade,4)==worn,"AS1 back: the blade is in the right hand",end) &&
            Regex.IsMatch(start,@"^state .* bag=0 ",RegexOptions.Multiline))
            act(0,"AS1 back: empty bag","^state .* bag=0 ",new[]{"/clearinventory"});
        for(int i=0;i<2;i++) act(i,"AS1 return "+i,"^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
    }

    // A thing that the test made goes from the bag to the hand.
    static bool BotWear(Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,KnifeState state,string step,uint type,int place)
    {
        string mine=BotAnswer.NewBagItem(state.Items,look(0),type);
        act(0,step,null,mine==null?new string[0]:new[]{"item 4 "+mine+" "+place});
        string now=look(0);
        return note(mine!=null && BotAnswer.Thing(now,type,place)==mine,step+": it is there",now);
    }

    // Use the same Macaque groups and adjacent tiles as BotKnifeTargets. Capture both
    // directions before leaving the map, including hits that arrive during the move.
    static void BotWindowFight(Func<string,string> ask,Func<bool,string,string,bool> note,string uid,string step,long fan)
    {
        string incoming="",outgoing="",last="";
        foreach(string spot in new[]{"800 593","775 617","757 594"})
        {
            string now=ask("/map "+spot+" 1020");
            if(!BotGood(now) || !now.Contains(" map=1020 ")) continue;
            now=ask("state");
            string mob=BotAnswer.Near(now,"monster",9);
            if(mob==null) continue;
            var at=Regex.Match(now,"^monster "+mob+@" .*?(\d+),(\d+) level=",RegexOptions.Multiline);
            if(!at.Success) continue;
            int x=Int32.Parse(at.Groups[1].Value),y=Int32.Parse(at.Groups[2].Value);
            foreach(var side in BotSides)
            {
                int tx=x+side[0],ty=y+side[1];
                last=ask("/map "+tx+" "+ty+" 1020");
                if(!BotGood(last) || !last.Contains(" x="+tx+" y="+ty+" ")) continue;
                last+="\n"+ask("wait 3500");
                if(Regex.IsMatch(last,@"^hit 4\d{5} to "+uid+@" action=2 skill=0 damage=1\r?$",RegexOptions.Multiline)) incoming=last;
                last+="\n"+ask("attack "+mob)+"\n"+ask("wait 1500");
                var hit=Regex.Match(last,"^hit "+uid+" to "+mob+@" action=2 skill=0 damage=([1-9]\d*)",RegexOptions.Multiline);
                if(hit.Success && Int64.Parse(hit.Groups[1].Value)>=fan) outgoing=last;
                break;
            }
            if(incoming!="" && outgoing!="") break;
        }
        note(incoming!="","TW1 "+step+" Tower monster hit at minimum damage",last);
        note(outgoing!="","TW1 "+step+" melee hit includes at least the Fan points",last);
        ask("/map 300 278 1002");
        ask("/heal");
    }

    static bool BotWindowSlots(string view,string coat)
    {
        return !Regex.IsMatch(view,@"^item \d+ type=\d+ place=(2|3|10|11) ",RegexOptions.Multiline) &&
            (coat==null ? view.Contains(" bag=0 ") :
                view.Contains(" bag=1 ") && BotAnswer.Thing(view,132006,0)==coat);
    }

    static void BotWindowGear(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,
        Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop,KnifeState state,Func<bool,bool> reconnect,Func<bool> savedRepair)
    {
        if(state.Items==null) return;
        Func<string,string> ask=line=>players[0].Ask(line,clock,stop);
        string start=look(0),stats=ask("stats");
        string uid=Regex.Match(ask("form"),@"^form (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        int rank=state.RememberLevel(stats);
        string coat=BotAnswer.Thing(start,132006,3);
        if(!note(uid!="" && BotGood(start) && start.Contains(" bag=0 ") && rank>0 &&
            Regex.IsMatch(start,@"^state .* life=[1-9]\d*/",RegexOptions.Multiline) &&
            BotAnswer.Things(start)==state.Items && BotAnswer.Thing(start,410005,4)==state.Blade.ToString() &&
            !Regex.IsMatch(start,@"^item \d+ type=\d+ place=(2|10|11) ",RegexOptions.Multiline) &&
            (coat!=null || BotWindowSlots(start,null)),
            "TW1 alive with empty bag and original gear",start)) return;
        Func<int,string> read=who=>{
            string answer=players[who].Ask("window "+uid,clock,stop);
            return Regex.Match(answer,@"^window (\d+(?: \d+){7})\r?$",RegexOptions.Multiline).Groups[1].Value;
        };
        Func<string,long[]> values=s=>s.Split(' ').Select(x=>Int64.Parse(x)).ToArray();
        Func<uint,int,string,bool> wear=(type,slot,args)=>
            act(0,"TW1 create "+type,null,new[]{"/itemid "+type+" 12"+args}) &&
            BotWear(act,look,note,state,"TW1 wear "+type,type,slot);
        Action<string,long> full=(step,max)=>{
            var hp=BotAnswer.Stats(ask("stats"));
            note(hp!=null && hp[5]==max && hp[6]==max,"TW1 "+step+" life matches 1040",hp==null?"missing":String.Join(" ",hp)+" expected "+max);
        };
        try
        {
            if(coat!=null && !act(0,"TW1 starter coat off",null,new[]{"item 6 "+coat+" 3"})) return;
            string free=look(0);
            if(!note(BotGood(free) && BotWindowSlots(free,coat),"TW1 free slots and only starter coat in bag if worn",free)) return;
            if(!act(0,"TW1 Archer","^state .* class=45 ",new[]{"/job 45"}) ||
               !act(0,"TW1 level","^state .* level=130 ",new[]{"/level 130"}) ||
               !act(0,"TW1 strength",null,new[]{"/str 275"})) return;
            string bare=read(0);
            if(!note(bare!="" && bare.EndsWith(" 0 0 0 0"),"TW1 before talismans",bare)) return;
            if(!wear(120269,2,"")) return;
            string neck=read(0);
            if(!note(neck!="" && values(neck)[0]>=values(bare)[0]+2553,"TW1 necklace adds its +12 life",bare+" -> "+neck)) return;
            ask("/heal"); full("fresh necklace",values(neck)[0]);
            if(!wear(613019,4,"") || !wear(133003,3,"") || !wear(201009,10," 7 0 103 103") || !wear(202009,11," 7 0 123 123")) return;
            string fresh=read(0);
            if(!note(fresh!="","TW1 fresh status",look(0))) return;
            var v=values(fresh);
            note(v[4]==4000 && v[5]>1000 && v[6]>1000 && v[7]>1000,"TW1 Fan and Tower with both gems",fresh);
            ask("/heal");
            string worn=BotAnswer.Things(look(0));
            foreach(string step in new[]{"fresh","reloaded"})
            {
                if(step=="reloaded")
                {
                    if(!reconnect(false)) return;
                    string again=read(0);
                    note(again==fresh && BotAnswer.Things(look(0))==worn,"TW1 saved items and status",fresh+" -> "+again);
                }
                full(step,v[0]);
                string seen=read(1);
                note(seen==fresh,"TW1 "+step+" observer",fresh+" -> "+seen);
                // The necklace alone already lowers a Macaque hit to 1. Without it only the Tower can.
                string neckItem=BotAnswer.Thing(look(0),120269,2);
                if(!act(0,"TW1 "+step+" necklace off",null,neckItem==null?new string[0]:new[]{"item 6 "+neckItem+" 2"})) return;
                string open=read(0);
                if(!note(BotAnswer.Thing(look(0),120269,2)==null && BotAnswer.TowerAlone(fresh,open),
                    "TW1 "+step+" only the Tower can stop the monster hit",fresh+" -> "+open)) return;
                BotWindowFight(ask,note,uid,step,v[4]);
                if(!BotWear(act,look,note,state,"TW1 "+step+" necklace on again",120269,2)) return;
                string back=read(0);
                if(!note(back==fresh,"TW1 "+step+" status with the necklace again",fresh+" -> "+back)) return;
                ask("/heal");
            }
            if(!reconnect(true)) return;
            string broken=read(0);
            if(!note(broken.EndsWith(" 0 0 0 0") && read(1)==broken && BotAnswer.Things(look(0))==worn,
                "TW1 broken Fan and Tower still worn without final bonuses",broken)) return;
            try
            {
                if(!act(0,"TW1 Remote Repair VIP",null,new[]{"/vip 2"}) ||
                   !act(0,"TW1 five Meteors per talisman",null,new[]{"/items 1088001 10"}) ||
                   !note(Regex.Matches(look(0),@"^item \d+ type=1088001 place=0 ",RegexOptions.Multiline).Count==10,"TW1 ten Meteors ready",look(0)) ||
                   !act(0,"TW1 Remote Repair",@"^text \d+ SYSTEM: All eligible worn equipment has been repaired\.",new[]{"remoterepair"})) return;
                string repaired=read(0),observer=read(1),after=look(0);
                note(BotAnswer.TalismansRepaired(fresh,broken,repaired,observer) &&
                    BotAnswer.Things(after)==worn && savedRepair(),"TW1 repair immediately restores both windows and saves full durability",
                    fresh+" -> "+broken+" -> "+repaired+" observer "+observer+"\n"+after);
            }
            finally { act(0,"TW1 remove repair VIP",null,new[]{"/vip 0"}); }
            foreach(int slot in new[]{10,11})
            {
                string item=BotAnswer.Thing(look(0),slot==10?201009u:202009u,slot);
                if(item!=null) ask("item 6 "+item+" "+slot);
            }
            string off=read(0);
            note(off.EndsWith(" 0 0 0 0") && read(1)==off,"TW1 both players see bonuses removed",off);
        }
        finally
        {
            if(players[0]!=null)
            {
                foreach(int slot in new[]{10,11,2,3,4})
                {
                    string item=Regex.Match(look(0),@"^item (\d+) type=\d+ place="+slot+" ",RegexOptions.Multiline).Groups[1].Value;
                    if(item!="" && item!=coat && item!=state.Blade.ToString()) ask("item 6 "+item+" "+slot);
                }
                ask("/job "+state.Job);
                ask("/level "+rank);
                string[] names={"/str ","/agi ","/vit ","/spi ","/stat "};
                for(int i=0;i<names.Length;i++) ask(names[i]+state.Stats[i]);
                if(BotAnswer.Thing(look(0),410005,4)!=state.Blade.ToString()) ask("item 4 "+state.Blade+" 4");
                if(coat!=null && BotAnswer.Thing(look(0),132006,0)==coat) ask("item 4 "+coat+" 3");
                string restored=look(0);
                if(note(BotGood(restored) && BotAnswer.Thing(restored,410005,4)==state.Blade.ToString() &&
                    BotAnswer.Thing(restored,132006,3)==coat,"TW1 blade and starter coat restored",restored) &&
                    act(0,"TW1 empty bag","^state .* bag=0 ",new[]{"/clearinventory"}))
                {
                    string end=look(0);
                    note(BotGood(end) && BotAnswer.Things(end)==state.Items,"TW1 original items after cleanup",end);
                }
                ask("/heal");
            }
        }
    }

    static bool BotArenaArrival(string answer,int x,int y)
    {
        return BotMapArrival(answer,"1005 x="+x+" y="+y);
    }

    static bool BotMapArrival(string answer,string destination)
    {
        if(!BotGood(answer) || !answer.Contains("Teleport successful.") || answer.Contains("Teleport rejected:")) return false;
        var state=Regex.Match(answer,@"^state .*",RegexOptions.Multiline|RegexOptions.RightToLeft);
        return state.Value.Contains(" map="+destination+" ") && Regex.IsMatch(state.Value,@" life=[1-9]\d*/");
    }

    static bool BotArcherRestored(string initial,string change,string same,int rank)
    {
        var body=BotAnswer.Stats(initial);
        var back=BotAnswer.Stats(same);
        return BotGood(change) && !change.Contains("/vit: not possible now.") && BotGood(same) &&
            body!=null && back!=null && back.Take(5).SequenceEqual(body.Take(5)) &&
            back[5]>0 && back[5]==back[6] &&
            Regex.IsMatch(same,"^state .* level="+rank+" life="+back[5]+"/"+back[6]+" ",RegexOptions.Multiline);
    }

    static bool BotStormSurvival(string answer)
    {
        // A level-up can erase /vit even when the last Macaque hit leaves some life.
        var state=Regex.Match(answer,@"^state .* level=140 life=[1-9]\d*/(\d+) ",RegexOptions.Multiline);
        return BotAnswer.Life(answer)>0 && state.Success && Int64.Parse(state.Groups[1].Value)>=BotAnswer.LifeOf(45,275);
    }

    static bool BotStormPair(string answer,string target)
    {
        var hits=Regex.Matches(answer,@"^hit (9\d{5}) to "+target+@" action=2 skill=0 damage=[1-9]\d* receivedMs=(\d+)\r?$",RegexOptions.Multiline);
        if(hits.Count!=2 || hits[0].Groups[1].Value!=hits[1].Groups[1].Value) return false;
        long gap=Int64.Parse(hits[1].Groups[2].Value)-Int64.Parse(hits[0].Groups[2].Value);
        return Math.Abs(gap-2000)<=250; // Allow local scheduling jitter in packet arrival.
    }

    static void BotSparkOff(Func<string,string> ask,Func<bool,string,string,bool> note,string own,string step)
    {
        ask("wait 1000");
        // Death clears the form. Clicking an already cleared toggle could turn it back on.
        string before=ask("form");
        if(!BotSparkForm(before,own,true)) { note(false,step,before); return; }
        if(!BotSparkToggle(ask,note,own,step,ask("skill 11590"),false)) return;
        string after=ask("form");
        note(BotSparkForm(after,own,false),step+" confirmed in knife form",after);
    }

    static bool BotKnifeJobChange(string archer,string warrior,string right,string spare)
    {
        return Regex.IsMatch(archer,@"^state .* class=45 ",RegexOptions.Multiline) &&
            Regex.IsMatch(warrior,@"^state .* class=25 ",RegexOptions.Multiline) &&
            BotKnifeRefusal(archer,warrior,right,spare);
    }

    static bool BotKnifeRefusal(string before,string after,string right,string spare)
    {
        return BotSingleKnife(before,right,spare) && BotSingleKnife(after,right,spare) &&
            BotAnswer.Things(before)==BotAnswer.Things(after);
    }

    static bool BotSingleKnife(string answer,string right,string spare)
    {
        return BotGood(answer) && !String.IsNullOrEmpty(right) && !String.IsNullOrEmpty(spare) && right!=spare &&
            BotAnswer.Thing(answer,613019,4)==right &&
            !Regex.IsMatch(answer,@"^item \d+ type=\d+ place=5 ",RegexOptions.Multiline) &&
            Regex.IsMatch(answer,"^item "+spare+" type=613019 place=0 ",RegexOptions.Multiline);
    }

    static bool BotKnivesReturned(string answer,string right,string left)
    {
        return BotGood(answer) && right!=left &&
            !Regex.IsMatch(answer,@"^item \d+ type=\d+ place=[45] ",RegexOptions.Multiline) &&
            Regex.IsMatch(answer,"^item "+right+" type=613019 place=0 ",RegexOptions.Multiline) &&
            Regex.IsMatch(answer,"^item "+left+" type=613019 place=0 ",RegexOptions.Multiline);
    }

    static bool BotFocusReady(string answer,string own,string spot)
    {
        var state=Regex.Match(answer,@"^state .*",RegexOptions.Multiline|RegexOptions.RightToLeft);
        return BotSparkForm(answer,own,false) && Regex.IsMatch(answer,@"^focus on\r?$",RegexOptions.Multiline) &&
            state.Value.Contains(" map=1039 x="+spot.Replace(" "," y=")+" ") && Regex.IsMatch(state.Value,@" life=[1-9]\d*/");
    }

    static bool BotSparkForm(string answer,string own,bool active)
    {
        const ulong shadow=1UL<<17,spark=1UL<<19; // Effect3, client flags 145 and 147
        var form=Regex.Match(answer,"^form "+own+@" third=(\d+)\r?$",RegexOptions.Multiline);
        ulong flags;
        return BotGood(answer) && Regex.IsMatch(answer,@"^state .* life=[1-9]\d*/",RegexOptions.Multiline) &&
            form.Success && UInt64.TryParse(form.Groups[1].Value,out flags) &&
            (flags&shadow)!=0 && ((flags&spark)!=0)==active;
    }

    static bool BotSparkToggle(Func<string,string> ask,Func<bool,string,string,bool> note,string own,string step,string answer,bool on)
    {
        // NextAttack can queue either click. Read again without reversing the toggle.
        string pattern="^hit "+own+" to "+own+@" action=24 skill=11590 damage="+(on?"1":"0")+@"\r?$";
        if(BotGood(answer) && !Regex.IsMatch(answer,pattern,RegexOptions.Multiline))
            answer+="\n"+ask("wait 1500");
        return note(BotGood(answer) && Regex.IsMatch(answer,pattern,RegexOptions.Multiline),step,answer);
    }

    static bool BotStormMissed(string cast,string wait,string stake)
    {
        return !Regex.IsMatch(cast+"\n"+wait,@"^hit 9\d{5} to "+stake+" action=2 ",RegexOptions.Multiline);
    }

    static void BotKnifeTargets(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop,KnifeState state,string own,string label)
    {
        const ulong flurry=262144; // Effect3.BladeFlurry
        Func<string,string> ask=line=>players[0].Ask(line,clock,stop);
        Func<string,string> cast=line=>{ ask("wait 1000"); return ask(line); }; // 750 ms between two casts
        Func<string,string,bool> has=(text,pattern)=>Regex.IsMatch(text,pattern,RegexOptions.Multiline);
        act(0,label+": weak hits",null,new[]{"/str 0"}); // testbot2 must live through each of them

        bool exitFailed=false;
        // leave: away from the place of the storm, also before the 21 seconds of the next try. Null: stay.
        Action<string,Func<bool,string>,Action> all=(who,aim,leave)=>
        {
            // A monster can walk away or fall before the hit, so each skill has three tries. ready comes after the aim and must show needed.
            Action<string,int,Action,Func<string>,string,string> strike=(step,skill,before,ready,needed,hit)=>
            {
                string seen="";
                for(int i=0;i<3 && !exitFailed;i++)
                {
                    if(before!=null) before();
                    string target=aim(skill==11600);
                    if(target==null)
                    {
                        seen+="no target\n";
                        if(skill==11600 && leave!=null) leave();
                        continue;
                    }
                    string charged=ready==null?"":ready()+"\n";
                    // Targets and defenses can change. Test the multiplier with fixed rolls in Test-NativeItems.
                    if(skill==11660 && ready!=null) charged+=ask("form")+"\n";
                    string answer=charged+cast("skill "+skill+" "+target);
                    if(skill==11600)
                    {
                        answer+="\n"+ask("wait 5000"); // two hits, the first after two seconds
                        if(leave!=null) leave();
                    }
                    seen+=answer+"\n";
                    if(!BotGood(answer) || (needed!=null && !has(charged,needed))) continue;
                    if(skill==11600 ? !BotStormPair(answer,target) : !has(answer,hit.Replace("TARGET",target))) continue;
                    if(skill==11660 && ready!=null)
                    {
                        string after=ask("form");
                        if(!has(charged,@"^focus on\r?$") || !BotGood(after) || !has(after,@"^focus off\r?$"))
                        {
                            note(false,step+who,answer+"\n"+after);
                            return;
                        }
                    }
                    note(true,step+who,answer);
                    return;
                }
                note(false,step+who,seen);
            };
            string mine="^hit "+own+" to TARGET action=24 skill=";
            strike(label+": MortalWound",11660,null,null,null,mine+@"11660 damage=([1-9]\d*) activation=(\d+)\r?$");
            strike(label+": BlisteringWave",11650,null,null,null,mine+"11650 damage=[1-9]");
            strike(label+": SpiritFocus and MortalWound",11660,null,()=>cast("skill 11670")+"\n"+ask("wait 6000"),
                "^hit "+own+" to "+own+@" action=24 skill=11670 damage=1\r?$",mine+@"11660 damage=([1-9]\d*) activation=(\d+)\r?$");
            strike(label+": BladeFlurry",11610,()=>
            {
                var form=Regex.Match(ask("form"),"^form "+own+@" third=(\d+)\r?$",RegexOptions.Multiline);
                if(form.Success && (UInt64.Parse(form.Groups[1].Value)&flurry)!=0) return; // 45 seconds
                ask("/xp"); cast("skill 11610");
            },null,null,mine+"11610 damage=[1-9]");
            strike(label+": DaggerStorm",11600,()=>ask("wait 21000"),null,null,null);
            if(exitFailed) return;

            // At 22 percent 40 throws without a spark come once in 20000 runs. A throw kills a pheasant; testbot2 is healed before each.
            string begun=cast("skill 11590"),thrown="",spark=null;
            if(!BotSparkToggle(ask,note,own,label+": activate KineticSpark"+who,begun,true)) return;
            for(int i=0;i<40 && spark==null;i++)
            {
                string target=aim(false);
                if(target==null) continue;
                string answer=ask("attack "+target)+"\n"+ask("wait 1500");
                thrown+=answer+"\n";
                if(BotGood(answer) && has(answer,"^hit "+own+" to "+target+" action=24 skill=11590 damage=[1-9]")) spark=answer;
            }
            note(spark!=null,label+": KineticSpark"+who,spark??thrown);
            BotSparkOff(ask,note,own,label+": KineticSpark off"+who);
        };

        // A Macaque hits for up to 173 and ten of them live together. Death would also end PathOfShadow.
        string initial=ask("stats");
        var body=BotAnswer.Stats(initial);
        int rank=state.RememberLevel(initial);
        if(!note(body!=null && rank>0,label+": testbot1 is known",initial)) return;
        // At low levels the first storm pulse can level the Archer and replace /vit with class stats.
        if(!act(0,label+": monster level cap","^state .* level=140 ",new[]{"/level 140"})) return;
        act(0,label+": testbot1 has much life",null,new[]{"/vit 275"});
        ask("/heal");
        string strong=ask("stats");
        var ready1=BotAnswer.Stats(strong);
        bool readyForMobs=note(ready1!=null && ready1[2]==275 && ready1[5]>=BotAnswer.LifeOf(45,275),label+": testbot1 is ready for the Macaques",strong);

        // The pheasants of the Chain Bolt steps. testbot1 goes beside a living one.
        if(readyForMobs) all(" on a monster",storm=>
        {
            // A pheasant dies in one hit. FullBackup mobspawns 207-209, Macaque (2199 HP).
            string map=storm?" 1020":" 1002";
            foreach(string spot in storm ? new[]{"800 593","775 617","757 594"} : new[]{"302 404","328 414","352 408"})
            {
                if(!BotGood(ask("/map "+spot+map))) continue;
                string now=look(0),mob=BotAnswer.Near(now,"monster",9);
                if(mob==null) continue;
                var at=Regex.Match(now,"^monster "+mob+@" .*?(\d+),(\d+) level=",RegexOptions.Multiline);
                int x=Int32.Parse(at.Groups[1].Value),y=Int32.Parse(at.Groups[2].Value);
                foreach(var side in BotSides)
                {
                    string there=ask("/map "+(x+side[0])+" "+(y+side[1])+map);
                    if(BotGood(there) && there.Contains(" x="+(x+side[0])+" y="+(y+side[1])+" ")) { ask("/heal"); return mob; }
                }
            }
            return null;
        },()=>
        {
            bool revived=false;
            string alive=ask("pk");
            note(BotStormSurvival(alive),label+": testbot1 lives after the storm",alive);
            // /revive stays among the attackers. City revive moves before restoring life.
            exitFailed=true;
            if(BotAnswer.Life(alive)==0)
            {
                ask("wait 20000"); // Player.ReviveSecondsLeft
                if(!act(0,label+": city revive after storm","^state .* life=[1-9]",new[]{"cityrevive"})) return;
                revived=true;
            }
            if(!act(0,label+": away from the Macaques","^state .* map=1002 x=300 y=278 .* life=[1-9]",new[]{"/map 300 278 1002"})) return;
            exitFailed=false;
            ask("/heal");
            // Death clears PathOfShadow. Another cast would turn it off for a survivor.
            if(revived)
            {
                if(!act(0,label+": restore PathOfShadow after revive","^hit "+own+" to "+own+@" action=24 skill=11620 damage=1\r?$",new[]{"skill 11620"}) ||
                   !act(0,label+": knife form restored","^form "+own+@" third=131072\r?$",new[]{"form"}))
                    exitFailed=true;
            }
        });
        // KineticSpark takes us back to the pheasants after the storm exit.
        string shelter=ask("/map 300 278 1002");
        if(!note(BotMapArrival(shelter,"1002 x=300 y=278"),label+": away from the pheasants before restoring stats",shelter)) return;
        act(0,label+": original level","^state .* level="+rank+" ",new[]{"/level "+rank});
        ask("/str "+body[0]); ask("/agi "+body[1]); ask("/spi "+body[3]); ask("/stat "+body[4]);
        string change=ask("/vit "+body[2]);
        ask("/heal");
        string same=ask("stats");
        if(!note(BotArcherRestored(initial,change,same,rank),label+": testbot1 has its own vitality",change+"\n"+same)) return;
        if(!readyForMobs || exitFailed) return;

        // The arena: cq_map 1005 has only PkField, and Kernel.FreePk gives no PK points. The Job Center has PkDisable, which MortalWound obeys.
        Func<int,string,int[][],int[]> arena=(who,step,tiles)=>
        {
            string log="";
            foreach(var tile in tiles)
            {
                string command="/map "+tile[0]+" "+tile[1]+" 1005";
                string reply=players[who].Ask(command,clock,stop);
                log+="> "+command+"\n"+reply+"\n";
                if(BotArenaArrival(reply,tile[0],tile[1]))
                {
                    note(true,label+step,log);
                    return tile;
                }
                if(!BotGood(reply) || reply.Contains(" life=0/")) break;
            }
            note(false,label+step,log);
            return null;
        };
        var place=arena(0,": arena",new[]{new[]{51,71},new[]{51,50},new[]{50,50},new[]{52,68},new[]{48,60}});
        if(place==null) return;
        // Beside, not on the same tile: BlisteringWave needs a direction.
        if(arena(1,": testbot2 beside testbot1",
            BotSides.Select(side=>new[]{place[0]+side[0],place[1]+side[1]}).ToArray())==null) return;
        string peer=Regex.Match(players[1].Ask("pk",clock,stop),@"^pk (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        var stats=BotAnswer.Stats(players[1].Ask("stats",clock,stop));
        if(!note(peer.Length!=0 && stats!=null,label+": testbot2 is known",null)) return;
        if(state.Peer==0) { state.PeerVitality=stats[2]; state.Peer=UInt32.Parse(peer); }
        act(1,label+": testbot2 has much life",null,new[]{"/vit 275"});
        act(0,label+": attack everybody",null,new[]{"pkmode 0"});
        all(" on a player",storm=>
        {
            if(BotAnswer.Life(players[1].Ask("pk",clock,stop))==0) { players[1].Ask("/revive",clock,stop); players[1].Ask("wait 5500",clock,stop); } // 5 seconds of protection
            players[1].Ask("/heal",clock,stop);
            return peer;
        },null);
        if(BotAnswer.Life(players[1].Ask("pk",clock,stop))==0) act(1,label+": testbot2 lives again","^state .* life=[1-9]",new[]{"/revive"});
        act(1,label+": testbot2 vitality as before",null,new[]{"/vit "+state.PeerVitality});
    }

    // AS3: the way of the owner after two rebirths. testbot1 has learned the skills in BotKnives; Restore takes everything back.
    static void BotReborn(BotTalk[] players,Func<int,string,string,string[],bool> act,Func<int,string> look,Func<bool,string,string,bool> note,Stopwatch clock,CancellationToken stop,KnifeState state)
    {
        const uint knife=613019,bow=500003;
        const string label="AS3 reborn Archer";
        string first=players[0].Ask("pk",clock,stop);
        string own=Regex.Match(first,@"^pk (\d+) ",RegexOptions.Multiline).Groups[1].Value;
        if(!note(own.Length!=0 && Regex.IsMatch(first,@"^pk .* reborn=2\r?$",RegexOptions.Multiline),label+": two rebirths",first)) return;
        Func<string,string[]> cast=line=>{ players[0].Ask("wait 1000",clock,stop); return new[]{line}; };
        if(!act(0,label+": class","^state .* class=45 ",new[]{"/job 45"})) return;
        for(int i=1;i<=2;i++) act(0,label+": knife "+i,null,new[]{"/itemid "+knife});
        if(!BotWear(act,look,note,state,label+": knife in the right hand",knife,4) || !BotWear(act,look,note,state,label+": knife in the left hand",knife,5)) return;
        if(act(0,label+": PathOfShadow on","^hit "+own+" to "+own+@" action=24 skill=11620 damage=1\r?$",cast("skill 11620")))
        {
            BotKnifeTargets(players,act,look,note,clock,stop,state,own,label);
            act(0,label+": PathOfShadow off","^hit "+own+@" to 0 action=24 skill=11620 damage=0\r?$",cast("skill 11620"));
        }
        string left=BotAnswer.Thing(look(0),knife,5);
        act(0,label+": left knife off",null,left==null?new string[0]:new[]{"item 6 "+left+" 5"});
        act(0,label+": bow",null,new[]{"/itemid "+bow});
        if(BotWear(act,look,note,state,label+": bow in the right hand",bow,4) && act(0,label+": Training Ground","^state .* map=1039 ",BotTraining))
        {
            string there=look(0),stake=BotAnswer.Near(there,"stake",1);
            if(note(stake!=null,label+": a stake beside testbot1",there))
                act(0,label+": a bow skill after the form","^hit "+own+" to "+stake+" action=24 skill=8001 damage=[1-9]",cast("skill 8001 "+stake).Concat(new[]{"wait 1800"}).ToArray());
        }
        for(int i=0;i<2;i++) act(i,label+": return "+i,"^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
    }

    static readonly int[][] BotSides={new[]{1,0},new[]{-1,0},new[]{0,1},new[]{0,-1}};
    static readonly string[] BotTraining={"/map 473 522 1039","/map 472 523 1039","/map 477 518 1039","/map 476 519 1039","/map 481 514 1039"};
    static string BotWindowProgram { get { return Path.GetFullPath(Path.Combine(Runtime,@"..\ClassicEvolution.BotWindow\ClassicEvolution.BotWindow.exe")); } }
    static BotTalk BotGame; // the real game window of this run

    // A new folder for the pictures of this run; the last three runs stay.
    static string BotPictures(string folder)
    {
        string all=Path.Combine(folder,"bot-pictures");
        Directory.CreateDirectory(all);
        foreach(string old in BotPictureRule.Old(Directory.GetDirectories(all).Select(Path.GetFileName)))
        {
            foreach(string picture in Directory.GetFiles(Path.Combine(all,old),"*.png")) File.Delete(picture);
            Directory.Delete(Path.Combine(all,old),false); // something else in it stays, and the test says so
        }
        return Directory.CreateDirectory(Path.Combine(all,DateTime.Now.ToString(BotPictureRule.Name))).FullName;
    }

    // BOT8: testbot1 stands on the Training Ground. In the real client it logs in, types the way to Twin City and clicks on the
    // ground there. The place in the database afterwards proves that the client took the name, the password, the words and the clicks,
    // not only that messages were sent. The first thing that is refused, a picture too, ends it: nothing more is typed or clicked.
    static void BotWindowTest(string databasePassword,string password,string folder,Stopwatch clock,CancellationToken stop,Func<bool,string,string,bool> note)
    {
        string place=BotSaved(databasePassword,0);
        if(!note(place!=null && BotPlaceRule.Steps(place,1002,300,278)<0,"testbot1 waits at another place","saved "+place)) return;
        string pictures=BotPictures(folder),key;
        byte[] own=UpdateKey.Open(UpdateServer.Folder);
        try { key=UpdateKey.Public(own); } finally { Array.Clear(own,0,own.Length); }
        StartServerPair(databasePassword,BotRealm,"520",true,true);
        Log("BOT_TEST_ON "+BindAddress);
        BotGame=new BotTalk(password,key,pictures);
        Func<string,string,string,bool> ask=(line,step,expected)=>
        {
            string answer=line==null?BotGame.Answer(clock,stop):BotGame.Ask(line,clock,stop);
            return note(!Regex.IsMatch(answer,"^(FAILED|UNKNOWN)",RegexOptions.Multiline) && Regex.IsMatch(answer,expected,RegexOptions.Multiline),step,answer);
        };
        if(!ask(null,"the game opens its window","^STARTED")) return;
        bool pictured=true;
        Func<string,string,bool> picture=(name,step)=>pictured=ask("picture "+name,step,"^PICTURE ");
        bool done=ask("windows","the windows of the game","^window ")
            && ask("name","the login page takes the name","^TYPED ")
            && picture("login","picture of the login page") // before the password is typed
            && ask("password","the login page takes the password","^The login page is left")
            && ask("wait 20000","the game goes on","^WAITED")
            && ask("windows","the windows after the login","^window ")
            && picture("entered","picture after the login")
            && ask("say /map 300 278 1002","words typed in the game","^TYPED ")
            && ask("wait 8000","the game still runs","^WAITED")
            && picture("twin-city","picture of Twin City")
            // Right of the player and then below: two ways that do not lead back to the same place, if something stands in one of them.
            && ask("click 60% 50%","click on the ground to the right","^CLICKED ")
            && ask("wait 4000","the game runs after the click","^WAITED")
            && ask("click 50% 65%","click on the ground below","^CLICKED ")
            && ask("wait 4000","the game runs after the second click","^WAITED")
            && picture("clicked","picture after the clicks");
        if(!done && pictured) picture("failed","picture of what the game shows instead"); // not when a picture was what failed
        ask("close","the game closes","^CLOSED");
        Thread.Sleep(5000); // the server first saves the player who left
        if(!note(StopServerPair(),"Game confirmed that testbot1 is saved",StopFailure) || !done) return;
        place=BotSaved(databasePassword,0);
        int steps=BotPlaceRule.Steps(place,1002,300,278);
        note(steps>=0,"the typed command brought testbot1 to Twin City","saved "+place);
        note(steps>0,"the clicks made testbot1 walk","saved "+place);
    }

    // Albetros sends Talk to the screen excluding the speaker. Only the other marked
    // account can confirm it. Keep listener login and rendezvous outside the chat timeout.
    static string SharedChat(BotTalk speaker,int who,string[] passwords,uint[] ids,Stopwatch clock,
        CancellationToken stop,Stopwatch timer,Func<bool,string,string,bool> note)
    {
        int peer=1-who;
        using(var listener=new BotTalk(peer,passwords[peer],true,ids[who]))
        {
            string reply=listener.Answer(clock,stop);
            if(!BotGood(reply) || !reply.StartsWith("ENTERED state "+BotNames[peer]+" ",StringComparison.Ordinal)) return reply;
            foreach(var bot in new[]{listener,speaker})
            {
                if(!IntegratedReady()) throw new InvalidOperationException("Private servers unavailable.");
                var other=bot==speaker?listener:speaker;
                reply=other.Ask("state",clock,stop);
                if(!BotGood(reply)) return reply;
                reply=bot.Ask("/map 1036",clock,stop);
                if(!BotGood(reply)) return reply;
            }
            reply=listener.Ask("listen",clock,stop);
            if(reply!="LISTENING") return reply=="RETREAT" || speaker.Ask("state",clock,stop)=="RETREAT"?"RETREAT":reply;
            note(true,BotNames[peer]+" listening in Market",null);
            timer.Restart();
            reply=speaker.Ask("say bot-check",clock,stop);
            if(reply!="SENT") return reply=="RETREAT" || listener.Ask("state",clock,stop)=="RETREAT"?"RETREAT":reply;
            reply=listener.Ask("heard",clock,stop);
            timer.Stop();
            string exit=listener.Ask("logout",clock,stop);
            if(exit!="LOGOUT") return exit;
            string state=speaker.Ask("state",clock,stop);
            return BotGood(state)?reply:state;
        }
    }

    // Shared tests never forward arbitrary plan text to the game.
    static void SharedReplay(int who,string[] passwords,uint[] ids,List<BotPlan> plan,Stopwatch clock,CancellationToken stop,
        Func<bool,string,string,bool> note,Action<string,bool> write)
    {
        string saved=null,items=null;
        uint purchase=0;
        int boughtAt=-1;
        BotTalk bot=null;
        int session=0;
        try
        {
            for(int index=0;index<plan.Count;index++)
            {
                var step=plan[index];
                string label=step.Id+" "+BotAccounts[who]+" "+step.Action;
                string answer="",observed=null;
                stop.ThrowIfCancellationRequested();
                if(!IntegratedReady()) throw new InvalidOperationException("Private servers unavailable.");
                var timer=Stopwatch.StartNew();
                if(step.Action=="login" && bot==null)
                {
                    session=index;
                    bot=new BotTalk(who,passwords[who],true,ids[1-who]);
                    answer=bot.Answer(clock,stop);
                    if(BotGood(answer) && answer.StartsWith("ENTERED state "+BotNames[who]+" ",StringComparison.Ordinal))
                    {
                        answer=bot.Ask("state",clock,stop);
                        if(BotGood(answer) && answer.StartsWith("state "+BotNames[who]+" ",StringComparison.Ordinal))
                        {
                            if(saved==null) observed="world-entered";
                            else if(saved==BotPossessions(answer) && items==BotAnswer.Things(answer))
                                observed="same-place-money-and-items";
                        }
                    }
                }
                else if(bot!=null && (step.Action=="walk" || step.Action=="jump"))
                {
                    answer=bot.Ask(step.Action,clock,stop);
                    if(BotGood(answer)) observed=step.Action+"-position-confirmed";
                }
                else if(bot!=null && step.Action=="say bot-check")
                {
                    answer=SharedChat(bot,who,passwords,ids,clock,stop,timer,note);
                    if(answer=="chat bot-check") observed=answer;
                }
                else if(bot!=null && (step.Action=="buy one shop item" || step.Action=="deposit purchased item" ||
                    step.Action=="withdraw purchased item" || step.Action=="drop purchased item" ||
                    step.Action=="pick up dropped item"))
                {
                    if(step.Action=="buy one shop item" && purchase!=0 && boughtAt==index)
                    {
                        // Only a retry of this already verified step can reuse its purchase.
                        answer=bot.Ask("resume purchase "+purchase,clock,stop);
                        if(answer=="purchase-resumed")
                        {
                            if(!note(timer.ElapsedMilliseconds<=step.Timeout,label+" resume "+purchase,answer)) return;
                            continue;
                        }
                    }
                    else if(step.Action=="buy one shop item" && purchase!=0)
                        answer="REFUSED previous purchase still pending "+purchase;
                    else answer=bot.Ask(step.Action,clock,stop);
                    var bought=Regex.Match(answer,@"^item-added-and-price-paid ([1-9][0-9]*)$");
                    if(step.Action=="buy one shop item" && bought.Success &&
                        uint.TryParse(bought.Groups[1].Value,out purchase))
                    {
                        boughtAt=index;
                        observed="item-added-and-price-paid";
                    }
                    else if(answer=="item-moved-to-warehouse" ||
                        answer=="item-moved-to-ground" || answer=="item-returned-to-bag") observed=answer;
                }
                else if(bot!=null && step.Action=="/map 1036")
                {
                    answer=bot.Ask("/map 1036",clock,stop);
                    if(BotGood(answer) && answer.StartsWith("state "+BotNames[who]+" map=1036 x=211 y=196 ",StringComparison.Ordinal))
                        observed="map 1036";
                }
                else if(bot!=null && (step.Action=="snapshot and logout" || step.Action=="logout"))
                {
                    // Preserve the purchase across the snapshot and the full reconnect comparison.
                    if(step.Action=="logout" && purchase!=0)
                    {
                        answer=bot.Ask("sell purchase "+purchase,clock,stop);
                        if(answer!="RETREAT")
                        {
                            if(!note(answer=="purchase-sold",label+" sell "+purchase,answer) ||
                                answer!="purchase-sold") return;
                            purchase=0;
                        }
                    }
                    string state=answer=="RETREAT"?answer:bot.Ask("state",clock,stop);
                    answer=state=="RETREAT"?state:bot.Ask("logout",clock,stop);
                    bot.Dispose(); bot=null;
                    if(answer=="LOGOUT" && BotGood(state))
                    {
                        observed="disconnected";
                        if(step.Action=="snapshot and logout")
                        {
                            saved=BotPossessions(state);
                            items=BotAnswer.Things(state);
                        }
                    }
                }
                else
                {
                    write("SKIP shared "+label+Environment.NewLine,false);
                    continue;
                }
                if(answer=="RETREAT")
                {
                    if(bot!=null) { bot.Dispose(); bot=null; }
                    write(DateTime.Now.ToString("HH:mm:ss.fff")+" RETRY "+label+" nearby player"+Environment.NewLine,false);
                    if(clock.ElapsedMilliseconds+15000>=BotLimit) { note(false,label,"area still occupied"); return; }
                    stop.WaitHandle.WaitOne(15000);
                    index=session-1; // replay prerequisites such as the walk before a jump
                    continue;
                }
                bool ok=observed==step.Expected && timer.ElapsedMilliseconds<=step.Timeout;
                if(!note(ok,label,ok?answer:"expected "+step.Expected+" within "+step.Timeout+" ms, saw "+observed+" "+answer)) return;
                if(bot==null && index+1<plan.Count) stop.WaitHandle.WaitOne(5000);
            }
            if(bot!=null) note(false,"shared plan "+BotAccounts[who],"missing logout");
        }
        finally { if(bot!=null) bot.Dispose(); }
    }

    // --bot-test and --bot-window: without a window and without a question.
    internal static int BotTestAlone(bool window=false)
    {
        string password=null; bool refused;
        try { password=ReadCp03Credential(); }
        catch(Exception error) { Log("BOT_TEST_FAIL "+StopDiagnostic(error)); return 1; }
        return RunBots(password,CancellationToken.None,null,out refused,window)?0:1;
    }

    // The whole test. The result is in .worker-state\bot-result.txt, with the real game window in bot-window-result.txt.
    // Whatever happens: no GM, new passwords, everything stopped that it started.
    internal static bool RunBots(string databasePassword,CancellationToken stop,IProgress<string> show,out bool passwordRefused,bool window=false,bool shared=false)
    {
        passwordRefused=false;
        string folder=Path.GetFullPath(Path.Combine(Runtime,@"..\..\.worker-state"));
        if(!Directory.Exists(folder)) folder=Runtime;
        string result=Path.Combine(folder,window?"bot-window-result.txt":"bot-result.txt");
        int passed=0,failed=0;
        var clock=Stopwatch.StartNew();
        // A result file that is open elsewhere must not keep the end of the test from locking the accounts.
        Action<string,bool> write=(text,first)=>
        {
            try { if(first) File.WriteAllText(result,text); else File.AppendAllText(result,text); }
            catch(IOException) { failed++; }
            catch(UnauthorizedAccessException) { failed++; }
        };
        write((shared?"Shared server checks, ":"Test with bots, ")+DateTime.Now.ToString("yyyy-MM-dd HH:mm")+Environment.NewLine,true);
        long previous=0;
        string lastStep=null; // D29-TIME: the last step that had its result, named when the time runs out
        Func<bool,string,string,bool> note=(good,step,answer)=>
        {
            if(good) passed++; else failed++;
            lastStep=step;
            string line=(good?"PASS ":"FAIL ")+step;
            string more=String.Concat((answer??"").Split('\n').Where(x=>x.Trim().Length!=0).Select(x=>"    "+x.TrimEnd()+Environment.NewLine));
            long now=clock.ElapsedMilliseconds;
            string time="TIME "+DateTime.Now.ToString("HH:mm:ss.fff")+" +"+(now-previous)+" ms";
            previous=now;
            write(time+Environment.NewLine+line+Environment.NewLine+more.Replace(databasePassword,"[redacted]"),false);
            if(show!=null) show.Report("Test with bots: "+line);
            return good;
        };
        bool accounts=false,mine=false; // mine: the servers are those of this test, not those of the owner
        var ids=new uint[BotAccounts.Length];
        Dictionary<int,Tuple<int,uint>> knifeSkills=null;
        var knifeState=new KnifeState();
        var last=new string[BotAccounts.Length];
        var things=new string[BotAccounts.Length]; // null: not known since the last action
        var players=new BotTalk[BotAccounts.Length];
        try
        {
            if(shared)
            {
                if(window || BotTest || !IntegratedReady() || BindAddress!=PrivateEndpoint.Resolve(RealmAddress))
                    throw new InvalidOperationException("The private Login and Game servers must both be running.");
            }
            else RequireNothingOpen();
            if(window)
            {
                // Before anything starts. This test never asks for administrator rights.
                if(!PrivateEndpoint.IsAddressOfThisPc(OriginalClientPin.EndpointAddress))
                    throw new InvalidOperationException("The address for the game is not set on this PC. Press Start Server and Stop Server once, then start the test again.");
                RequireHash(BotWindowProgram,BotTestPin.Window);
            }
            mine=!shared;
            if(mine) BotTest=true;
            VerifyFiles(); VerifyDatabase(databasePassword);
            stop.ThrowIfCancellationRequested();
            var passwords=BotPasswords();
            accounts=true; // from here on they are locked again at the end
            SetBotAccounts(databasePassword,passwords,true,ids);
            var placed=new bool[BotAccounts.Length];
            if(mine)
            {
                if(!window) ClearBotPk(databasePassword);
                loginRows=loginFixture=null;
                int expected=window?0:PrepareLoginCheck(databasePassword,placed);
                Log("BOT_TEST_ON 127.0.0.1");
                if(show!=null) show.Report("Test with bots: starting Login and Game on 127.0.0.1...");
                StartServerPair(databasePassword,BotRealm,"520",true);
                if(!window)
                {
                    note(placed.All(value=>value),"P1 both living bots saved at 1616",
                        "testbot1="+placed[0]+" testbot2="+placed[1]+" (new characters need a second run)");
                    note(expected>0 && Regex.IsMatch(loginRows??"", "^LOGIN_PLACES_CHECKED rows="+expected+@" recovered=\d+ failed=0$"),
                        "P1 every saved place resolves","expected "+expected+"\n"+loginRows);
                    note(Regex.IsMatch(loginFixture??"", @"^LOGIN_PLACE_CHECK uid=10000044 valid=True to=\d+,\d+,\d+$"),
                        "P1 saved place of 12345",loginFixture);
                }
            }
            Func<int,string,bool> enter=(who,step)=>
            {
                things[who]=null;
                stop.ThrowIfCancellationRequested();
                if(shared && !IntegratedReady()) throw new InvalidOperationException("The private servers stopped answering.");
                players[who]=new BotTalk(who,passwords[who],shared);
                players[who].ObserveSave=reply=>last[who]=BotPossessions(reply) ?? last[who];
                string answer=players[who].Answer(clock,stop);
                if(placed[who])
                {
                    placed[who]=false;
                    string destination=who==0?@"1011 x=\d+ y=\d+":"1002 x=300 y=278";
                    note(BotGood(answer) && Regex.IsMatch(answer,@"^ENTERED state \w+ map="+destination+" ",RegexOptions.Multiline),
                        "P1 waiting room login "+BotAccounts[who],answer);
                }
                return note(BotGood(answer) && answer.Contains("ENTERED "),step,answer);
            };
            // The first line that is not refused counts: a wall can stand in one direction. The state behind it must show what is expected.
            Func<int,string,string,string[],bool> act=(who,step,expected,tries)=>
            {
                string all="";
                things[who]=null;
                foreach(string line in tries)
                {
                    string answer=players[who].Ask(line,clock,stop);
                    all+="> "+line+"\n"+answer+"\n";
                    if(BotGood(answer) && (expected==null || Regex.IsMatch(answer,expected,RegexOptions.Multiline))) return note(true,step,all);
                    if(answer.Contains("disconnected") || BotPossessions(answer)==null) break;
                }
                return note(false,step,all.Length==0?"nothing to try":all);
            };
            Func<int,string> look=who=>
            {
                string answer=players[who].Ask("state",clock,stop);
                things[who]=BotGood(answer)?BotAnswer.Things(answer):null;
                return answer;
            };
            Func<int,string,bool> leave=(who,step)=>
            {
                look(who); // what must be saved
                string answer=players[who].Ask("logout",clock,stop);
                players[who].Dispose(); players[who]=null;
                return note(answer=="LOGOUT",step,answer);
            };
            Func<int,bool> checkRecovery=who=>
            {
                bool prepared=placed[who];
                if(!enter(who,"login "+BotAccounts[who])) return false;
                if(!prepared) return true;
                string landing=last[who];
                act(who,"P1 one correct notice "+BotAccounts[who],@"^notices=1 correct=1\r?$",new[]{"loginnotice"});
                if(!leave(who,"P1 save recovery "+BotAccounts[who])) return false;
                Thread.Sleep(5000); // allow the normal disconnect save to finish
                if(!enter(who,"P1 reconnect "+BotAccounts[who])) return false;
                note(landing!=null && landing==last[who],"P1 saved landing "+BotAccounts[who],
                    "before "+landing+"\nafter "+last[who]);
                act(who,"P1 no repeated notice "+BotAccounts[who],@"^notices=0 correct=0\r?$",new[]{"loginnotice"});
                return true;
            };
            if(shared)
            {
                var plan=BotPlan.Load(Path.Combine(Runtime,"basic.txt"));
                for(int i=0;i<players.Length;i++)
                    SharedReplay(i,passwords,ids,plan,clock,stop,note,write);
                note(IntegratedReady(),"Login and Game still running",null);
            }
            else if(window)
            {
                // First without the game, on 127.0.0.1: the character exists then and stands at another place.
                if(!enter(0,"login testbot1") || !act(0,"Training Ground","^state .* map=1039 ",BotTraining) || !leave(0,"logout testbot1")) return false;
                Thread.Sleep(5000); // the server first saves the player who left
                if(!note(StopServerPair(),"Game confirmed that testbot1 is saved",StopFailure)) return false;
                last[0]=null; things[0]=null; // from here on the game moves it
                BotWindowTest(databasePassword,passwords[0],folder,clock,stop,note);
            }
            else if(checkRecovery(0))
            {
                int pk=-1;
                string trader=null,partner=null;
                // Direct entry has no tournament origin. Each bot keeps its own recovered town.
                const string square="^state .* map=1002 x=300 y=278 ";
                const string waiting="^state .* map=1616 x=54 y=65 ";
                var phoenix=Regex.Match(last[0] ?? "",@"^1011 (\d+) (\d+) ");
                if(phoenix.Success && act(0,"P1 waiting room from Phoenix Castle",waiting,new[]{"/map 54 65 1616"}))
                    act(0,"P1 waiting room portal to Phoenix Castle","^state .* map=1011 x="+phoenix.Groups[1].Value+" y="+phoenix.Groups[2].Value+" ",new[]{"portal"});
                // The example of /map in Commands.cs is the square of Twin City.
                if(act(0,"command /map",square,new[]{"/map 300 278 1002"}))
                {
                    bool walked=true;
                    for(int y=279;y<=281 && walked;y++)
                    {
                        Thread.Sleep(200); // above PacketHandler.StepPause
                        walked=act(0,"P1 approach "+y,"^state .* map=1002 x=300 y="+y+" ",new[]{"walk 0"});
                    }
                    if(walked)
                    {
                        unknownPortal=null;
                        act(0,"P1 unlisted portal returns to the square",square,new[]{"portal"});
                        bool logged=SpinWait.SpinUntil(()=>unknownPortal!=null,2000);
                        note(logged && unknownPortal=="PORTAL_UNKNOWN map=1002 x=300 y=281","P1 unlisted portal location",unknownPortal);
                    }
                    Thread.Sleep(200);
                }
                BotPortals(players,act,clock,stop);
                BotWays(act);
                act(0,"walk",null,Enumerable.Range(0,8).Select(d=>"walk "+d).ToArray());
                act(0,"run",null,Enumerable.Range(0,8).Select(d=>"run "+d).ToArray());
                act(0,"jump",null,new[]{"jump 304 282","jump 296 274","jump 304 274","jump 296 282"});
                act(0,"talk",null,new[]{"say bot check"});
                string seen=players[0].Ask("state",clock,stop);
                note(BotGood(seen),"state",seen);
                act(0,"NPC page","^page .*\\S",Regex.Matches(seen,@"^npc (\d+) ",RegexOptions.Multiline).Cast<Match>().Take(8).Select(m=>"npc "+m.Groups[1].Value).ToArray());
                // An interrupted run can leave a pair equipped. UP1 replaces only the right knife.
                string savedKnife=BotAnswer.Thing(seen,613019,5);
                if(savedKnife!=null)
                {
                    act(0,"AS1 unequip saved left knife",null,new[]{"item 6 "+savedKnife+" 5"});
                    string unpacked=look(0);
                    note(BotGood(unpacked) && Regex.IsMatch(unpacked,"^item "+savedKnife+" type=613019 place=0 ",RegexOptions.Multiline) &&
                        !Regex.IsMatch(unpacked,@"^item \d+ type=\d+ place=5 ",RegexOptions.Multiline),"AS1 saved knife in bag and left hand empty",unpacked);
                }
                if(act(0,"UP1 empty bag","^state .* bag=0 ",new[]{"/clearinventory"}) &&
                    act(0,"UP1 normal blade","^state .* bag=1 ",new[]{"/itemid 410005"}) &&
                    act(0,"UP1 fund ten Meteors and twelve DragonBalls",null,new[]{"/set CP 2710"}))
                    act(0,"UP1 repeated levels and quality to Super","^state .* bag=4 ",new[]{"upgrades"});
                BotFight(act,look,note);
                BotAttributes(players,act,look,note,clock,stop);
                BotWayBack(players,act,clock,stop);
                BotMonkZhen(players,act,clock,stop);
                // Capture XP and attributes together before /level changes them.
                if(!note(knifeState.RememberLevel(players[0].Ask("stats",clock,stop))>0,"JL1 original XP and attributes recorded",null))
                    throw new InvalidOperationException("Missing level snapshot");
                BotJail(players,act,look,note,jailPoints=>
                {
                    if(!leave(0,"JL1 logout")) return false;
                    Thread.Sleep(5000); // the server first saves the player who left
                    using(var c=new MySqlConnection(Conn(User,databasePassword)))
                    using(var q=new MySqlCommand("UPDATE characters c JOIN accounts a ON a.UID=c.UID SET c.Pk=@pk WHERE a.username=@name AND BINARY a.email=BINARY @mark",c))
                    {
                        c.Open(); Tls(c);
                        q.Parameters.AddWithValue("@pk",jailPoints);
                        q.Parameters.AddWithValue("@name",BotAccounts[0]);
                        q.Parameters.AddWithValue("@mark",BotMark);
                        note(q.ExecuteNonQuery()==1,"JL4 set PK on offline testbot1",null);
                    }
                    return enter(0,"JL1 login");
                },clock,stop);
                if(players[0]!=null) BotVipPacks(players,act,look,note,seconds=>BotVip(databasePassword,seconds),(step,seconds)=>
                {
                    if(!leave(0,step+": logout")) return false;
                    Thread.Sleep(5000); // the server first saves the player who left
                    if(seconds!=0) note(BotVip(databasePassword,seconds).StartsWith("3 "),step+": the end is near",null);
                    return enter(0,step);
                },clock,stop);
                if(checkRecovery(1))
                {
                    if(players[0]!=null) BotVipButtons(act,ids);
                    if(act(1,"P1 waiting room without event origin",waiting,new[]{"/map 54 65 1616"}))
                        act(1,"P1 waiting room portal to Twin City",square,new[]{"portal"});
                    act(1,"testbot2 goes to testbot1",@"^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
                    act(0,"testbot1 sees testbot2","^player \\d+ TestBot2 ",new[]{"state"});
                    // Recovery at login can leave a player with 1 HP. Test the spell, not a death on arrival.
                    for(int i=0;i<2;i++)
                        act(i,"Chain Bolt full life "+i,@"^state .* map=1002 .* life=([1-9]\d*)/\1 ",new[]{"/heal"});
                    act(0,"Chain Bolt lesson",null,new[]{"/skill 10309 4"});
                    act(0,"Chain Bolt XP",null,new[]{"/xp"});
                    act(0,"Chain Bolt in the square",null,new[]{"skill 10309"});
                    for(int i=0;i<2;i++)
                        act(i,"Chain Bolt quiet activation "+i,@"^bolt empty=0 first=0 hits=0\r?$",new[]{"boltcheck"});
                    // First three pheasant groups in mobspawns, moved by NewTwinCity.PlaceSpawn.
                    string mob=null;
                    foreach(string spot in new[]{"302 404","328 414","352 408"})
                    {
                        string move="/map "+spot+" 1002";
                        string here=players[0].Ask(move,clock,stop);
                        if(!BotGood(here) || !here.Contains(" x="+spot.Replace(" "," y=")+" ")) continue;
                        mob=BotAnswer.Near(look(0),"monster",9);
                        if(mob==null) continue;
                        act(1,"Chain Bolt observer beside caster","^state .* x="+spot.Replace(" "," y=")+" ",new[]{move});
                        break;
                    }
                    if(note(mob!=null,"Chain Bolt nearby monster",look(0)) && mob!=null)
                    {
                        act(0,"Chain Bolt targeted cast",null,new[]{"skill 10309 "+mob});
                        string casterPath=null;
                        for(int i=0;i<2;i++)
                        {
                            string reply=players[i].Ask("boltcheck",clock,stop);
                            var trace=Regex.Match(reply,"^bolt empty=0 first="+mob+@" hits=([1-4])\r?\nboltpath ([0-9/,]+)\r?$",RegexOptions.Multiline);
                            string path=trace.Groups[2].Value;
                            bool valid=BotGood(reply) && trace.Success && path.Split(',').Length.ToString()==trace.Groups[1].Value;
                            note(valid,"Chain Bolt live trace "+i,reply);
                            if(i==0 && valid) casterPath=path;
                            if(i==1) note(valid && path==casterPath,"Chain Bolt identical hits and damage","caster "+casterPath+"\nobserver "+path);
                        }
                    }
                    for(int i=0;i<2;i++)
                        act(i,"Chain Bolt return "+i,"^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
                    string beforeKnives=look(0);
                    if(!note(BotGood(beforeKnives) && UInt32.TryParse(BotAnswer.Thing(beforeKnives,410005,4),out knifeState.Blade) &&
                        knifeState.Blade!=0,"AS1 blade before logout",beforeKnives) || !leave(0,"AS1 logout before binding blade")) return false;
                    Thread.Sleep(5000); // wait for the disconnect save before changing Free
                    knifeSkills=BotKnifeSkills(databasePassword,ids[0],null,knifeState);
                    if(!enter(0,"AS1 login with bound blade")) return false;
                    BotKnives(players,act,look,note,clock,stop,knifeState);
                    BotWindowGear(players,act,look,note,clock,stop,knifeState,damage=>{
                        if(!leave(0,"TW1 logout wearing +12 gear")) return false;
                        Thread.Sleep(5000);
                        if(damage && !note(knifeState.Talismans(databasePassword,ids[0],true),"TW1 break both test talismans offline",null)) return false;
                        return enter(0,"TW1 login wearing +12 gear");
                    },()=>knifeState.Talismans(databasePassword,ids[0],false));
                    BotHands(players,act,look,note,clock,stop,knifeState,held=>BotSavedThings(databasePassword,0,held),knifeSkills.ContainsKey(10311),()=>
                    {
                        leave(0,"HW1 logout with spear and shield");
                        Thread.Sleep(5000);
                        note(BotKnifeSkills(databasePassword,ids[0],null).ContainsKey(10311),"HW1 saved Perseverance","Expected skill 10311 before login");
                        return enter(0,"HW1 Warrior login with spear and shield");
                    });
                    BotWarNames(players,act,note,clock,stop);
                    BotWarJail(players,act,look,note,clock,stop);
                    pk=BotPk(players,act,note,clock,stop);
                    pk=BotDeathDrop(players,act,look,note,clock,stop,knifeState,held=>BotSavedThings(databasePassword,0,held),pk,databasePassword,(who,step,offline)=>
                    {
                        if(!leave(who,step+": logout")) return false;
                        Thread.Sleep(5000); // the server first saves the player who left
                        if(offline!=null) offline();
                        return enter(who,step);
                    });
                    trader=Regex.Match(players[0].Ask("pk",clock,stop),@"^pk (\d+) ",RegexOptions.Multiline).Groups[1].Value;
                    partner=Regex.Match(players[1].Ask("pk",clock,stop),@"^pk (\d+) ",RegexOptions.Multiline).Groups[1].Value;
                    act(1,"VP1 enable City Teleport before the trade",null,new[]{"/vip 2"});
                    act(0,"LG1 invite testbot2",null,new[]{"traderequest "+partner});
                    act(1,"LG1 invitation received",null,new[]{"tradewait "+trader+" 1"});
                    act(1,"LG1 accept invitation",null,new[]{"traderequest "+trader});
                    act(0,"LG1 first table open",null,new[]{"tradewait "+partner+" 3"});
                    act(1,"LG1 partner table open",null,new[]{"tradewait "+trader+" 3"});
                    BotVipButtons(act,"trade","Finish your trade first.");
                }
                // Isolated servers only. Preserve the ordinary logout and reconnect checks below.
                string wrong=(passwords[0][0]=='0'?"1":"0")+passwords[0].Substring(1);
                using(var attempt=new BotTalk(0,wrong,false))
                {
                    string refusal=attempt.Answer(clock,stop);
                    note(refusal.Contains("Login refused, reason ") && BotGood(look(0)),
                        "LG1 wrong password leaves first player online",refusal);
                }
                if(trader!=null)
                {
                    act(0,"LG1 wrong password keeps trade open",null,new[]{"tradewait "+partner+" 3"});
                    look(0);
                }
                string prior=last[0],itemsBeforeKick=things[0];
                using(var attempt=new BotTalk(0,passwords[0],false))
                {
                    string refusal=attempt.Answer(clock,stop);
                    note(refusal.Contains("Login refused: Someone is already logged in with this account. If you think it is not you, please change the password. Log in again now."),
                        "LG1 second login notice",refusal);
                }
                string closed=players[0].Ask("secondlogin",clock,stop);
                note(closed=="NOTICE AND CLOSED","LG1 first player notified and disconnected",closed);
                players[0].Dispose(); players[0]=null;
                if(trader!=null)
                {
                    act(1,"LG1 partner table closed on disconnect",null,new[]{"tradewait "+trader+" 5"});
                    act(1,"VP1 clear guest VIP after trade",null,new[]{"/vip 0"});
                    leave(1,"logout testbot2");
                }
                if(!enter(0,"LG1 next login succeeds")) return false;
                string restored=look(0);
                note(BotGood(restored) && prior==last[0] && !String.IsNullOrEmpty(itemsBeforeKick) && itemsBeforeKick==things[0],
                    "LG1 same place, money, CP and items",restored);
                leave(0,"logout testbot1");
                string before=last[0],had=things[0];
                Thread.Sleep(5000); // the server first saves the player who left
                if(enter(0,"testbot1 comes back"))
                {
                    if(pk>0)
                    {
                        string again=players[0].Ask("pk",clock,stop);
                        int left=BotAnswer.Points(again);
                        note((left==pk || left==pk-1) && BotAnswer.Coloured(again,null,left),"PK points and name colour after coming back",again);
                    }
                    note(last[0]==before,"same place, money and CP after coming back","before "+before+"\nafter  "+last[0]);
                    look(0);
                    note(!String.IsNullOrEmpty(had) && things[0]==had,"same things after coming back","before\n"+had+"\nafter\n"+things[0]);
                    // Run last so the invitation cannot interfere with other NPC or PK checks.
                    if(act(0,"P1 event origin in Phoenix Castle","^state .* map=1011 ",
                        new[]{"/map 11 376 1011","/map 193 266 1011"}))
                    {
                        string snapshot=players[0].Ask("state",clock,stop);
                        var origin=Regex.Match(snapshot,@"^state \w+ (map=1011 x=\d+ y=\d+) ",RegexOptions.Multiline);
                        if(note(BotGood(snapshot) && origin.Success,"P1 snapshot before invitation",snapshot) &&
                            act(0,"P1 enter via event NPC 8589","^state .* map=1616 x=54 y=65 ",new[]{"jointdm"}))
                            act(0,"P1 portal to exact event origin","^state .* "+origin.Groups[1].Value+" ",new[]{"portal"});
                        act(0,"P1 return after event check",square,new[]{"/map 300 278 1002"});
                    }
                    string spear=null;
                    if(knifeState.Items!=null)
                    {
                        spear=BotAnswer.NewBagItem(knifeState.Items,look(0),560003);
                        if(spear==null && act(0,"HW1 a spear for the login",null,new[]{"/itemid 560003"}))
                            spear=BotAnswer.NewBagItem(knifeState.Items,look(0),560003);
                    }
                    if(leave(0,"logout testbot1 again") && spear!=null)
                    {
                        Thread.Sleep(5000); // the server first saves the player who left
                        last[0]=null; things[0]=null;
                        knifeState.Forbid(databasePassword,ids[0],UInt32.Parse(spear));
                        if(enter(0,"HW1 login with a spear and a blade in the hands"))
                        {
                            string apart=look(0),all=BotAnswer.Things(apart),stored=BotSavedThings(databasePassword,0,all);
                            note(BotAnswer.Thing(apart,560003,4)==spear && BotAnswer.Thing(apart,410005,0)==knifeState.Blade.ToString() && stored==all,
                                "HW1 the blade is in the bag after the login","seen\n"+apart+"\nsaved\n"+stored);
                            leave(0,"HW1 logout testbot1");
                        }
                    }
                    if(knifeState.Items!=null && players[0]==null)
                    {
                        Thread.Sleep(5000); // the server first saves the player who left
                        last[0]=null; things[0]=null;
                        knifeState.BeReborn(databasePassword,ids[0]);
                        if(enter(0,"AS3 login of the reborn Archer") && (players[1]!=null || enter(1,"AS3 login of testbot2")))
                        {
                            BotReborn(players,act,look,note,clock,stop,knifeState);
                            leave(1,"AS3 logout testbot2");
                            leave(0,"AS3 logout testbot1");
                        }
                    }
                }
            }
        }
        catch(OperationCanceledException) { note(false,"stopped by the owner",null); }
        catch(TimeoutException error) { note(false,"no answer in time",BotTimeoutDetail(error,lastStep)); }
        catch(Exception error) { note(false,"the test broke off",FailureReason(error,databasePassword,out passwordRefused)); }
        finally
        {
            if(BotGame!=null) // the game first, so that its player is saved
            {
                try { if(!BotGame.End()) note(false,"the game may still be open, close it by hand",null); }
                catch(Exception error) { note(false,"end of the game",StopDiagnostic(error)); }
                BotGame.Dispose(); BotGame=null;
            }
            foreach(var player in players) if(player!=null) player.Dispose();
            bool started=mine && HasIntegratedChildren,saved=false;
            try { if(started) saved=StopServerPair(); }
            catch(Exception error) { note(false,"stop of the servers",StopDiagnostic(error)); }
            if(started) note(saved,"Game confirmed that all players are saved",StopFailure);
            // Only the two test players can be inside, so nothing of a player is lost when it has to be ended.
            try { if(mine && HasIntegratedChildren && !StopServerPair(true)) note(false,"a server is still running",null); }
            catch(Exception error) { note(false,"end of the servers",StopDiagnostic(error)); }
            if(accounts)
            {
                try
                {
                    SetBotAccounts(databasePassword,BotPasswords(),false);
                    note(true,"no GM and new passwords for the test players",null);
                    for(int i=0;mine && i<last.Length;i++)
                    {
                        if(last[i]==null) continue;
                        string kept=BotSaved(databasePassword,i);
                        note(kept==last[i],"saved: "+BotAccounts[i],"seen  "+last[i]+"\nsaved "+kept);
                        if(things[i]==null) continue;
                        string stored=BotSavedThings(databasePassword,i,things[i]);
                        note(stored==things[i],"things saved: "+BotAccounts[i],"seen\n"+things[i]+"\nsaved\n"+stored);
                    }
                }
                catch(Exception error) { note(false,"the accounts of the test players were not locked or checked",StopDiagnostic(error)); }
            }
            if(mine && knifeState.NeedsLevelOnly(knifeSkills!=null))
            {
                try
                {
                    if(HasIntegratedChildren) throw new InvalidOperationException("Server still running");
                    BotKnifeSkills(databasePassword,ids[0],null,knifeState,true);
                    note(true,"JL1 level, XP and attributes restored before equipment snapshot",null);
                }
                catch(Exception error) { note(false,"JL1 level, XP and attributes restore",StopDiagnostic(error)); }
            }
            if(knifeSkills!=null && mine)
            {
                try
                {
                    if(HasIntegratedChildren) throw new InvalidOperationException("Server still running");
                    BotKnifeSkills(databasePassword,ids[0],knifeSkills,knifeState);
                    note(true,"AS1 to AS3 testbot1 skills, class, rebirths, attributes and items restored",null);
                }
                catch(Exception error)
                {
                    // Only fixed fixture diagnostics may leave the exception, never provider text.
                    bool known=error is InvalidOperationException && Regex.IsMatch(error.Message,
                        @"\A(Server still running|Unexpected bot database or owner|Unexpected testbot1 account|AS1 blade binding mismatch|Archer attributes restore failed|Rebirth restore failed|Peer vitality restore failed|Archer equipment or inventory restore failed|Skill restore failed for [0-9]+)\z");
                    note(false,"AS1 to AS3 testbot1 restore",StopDiagnostic(error)+(known?" reason="+error.Message:""));
                }
            }
            if(mine) BotTest=false;
            string end="BOT_TEST "+(failed==0 && passed!=0?"PASS ":"FAIL ")+passed+"/"+(passed+failed);
            write(end+Environment.NewLine,false);
            Log(end);
        }
        return failed==0 && passed!=0;
    }
}
