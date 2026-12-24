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
    const int BotLimit=20*60*1000;
    static bool BotTest; // Login and Game only on 127.0.0.1

    // The standard input and output of one ClassicEvolution.Bot.exe --play. Each answer ends with a line that holds one point.
    sealed class BotTalk : IDisposable
    {
        readonly Process process;
        readonly BlockingCollection<string> lines=new BlockingCollection<string>();
        readonly ConcurrentQueue<string> errors=new ConcurrentQueue<string>();

        internal BotTalk(int who,string password)
        {
            string exe=Path.Combine(Runtime,"ClassicEvolution.Bot.exe");
            RequireHash(exe,BotTestPin.Bot);
            process=new Process { StartInfo=new ProcessStartInfo(exe,"--play "+BotAccounts[who]+" "+BotRealm+" "+BotNames[who]+" "+BotPlaces[who])
                { WorkingDirectory=Runtime,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true } };
            process.OutputDataReceived+=(sender,e)=>{ if(e.Data==null) lines.CompleteAdding(); else lines.Add(e.Data); };
            process.ErrorDataReceived+=(sender,e)=>{ if(e.Data!=null) errors.Enqueue(e.Data); };
            if(!process.Start()) throw new InvalidOperationException("The bot did not start.");
            process.BeginOutputReadLine(); process.BeginErrorReadLine();
            Write(password);
        }

        void Write(string line)
        {
            var bytes=Encoding.ASCII.GetBytes(line+"\n");
            process.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
            process.StandardInput.BaseStream.Flush();
        }

        internal string Ask(string line,Stopwatch clock,CancellationToken stop) { Write(line); return Answer(clock,stop); }

        internal string Answer(Stopwatch clock,CancellationToken stop)
        {
            var text=new StringBuilder();
            var wait=Stopwatch.StartNew();
            while(true)
            {
                long left=Math.Min(120000-wait.ElapsedMilliseconds,BotLimit-clock.ElapsedMilliseconds);
                string line;
                if(left<=0) throw new TimeoutException();
                if(lines.TryTake(out line,(int)left,stop))
                {
                    if(line==".") return text.ToString().TrimEnd();
                    text.Append(line).Append('\n');
                }
                else if(lines.IsCompleted) // the bot has ended
                {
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
        foreach(string name in new[]{"Conquer","ClassicEvolution.Launcher","Albetros.Game","Albetros.Login","ClassicEvolution.Bot"})
        {
            var open=Process.GetProcessesByName(name);
            foreach(var one in open) one.Dispose();
            if(open.Length!=0) throw new InvalidOperationException(name+" is open. Close it, then start the test again.");
        }
        if(HasIntegratedChildren) throw new InvalidOperationException("The server is running. Stop it, then start the test again.");
        FreePorts();
    }

    // Only the two accounts of the bot. A test makes them when they are missing and gives them GM; without GM they get a password that nobody knows.
    static void SetBotAccounts(string databasePassword,string[] passwords,bool gm)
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
            using(var q=new MySqlCommand("SELECT i.UID,i.ID,i.Position,i.Amount,i.Plus FROM Items i JOIN accounts a ON a.UID=i.Owner WHERE a.username=@name",c))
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
        string mine=BotAnswer.Thing(look(0),blade,0);
        act(0,"item: wear the blade",null,mine==null?new string[0]:new[]{"item 4 "+mine+" 4"}); // original ItemAction.Use, right hand
        string worn=look(0);
        note(mine!=null && BotAnswer.Thing(worn,blade,4)==mine,"the blade is in the right hand",worn);
        // The first row of stakes: 472,522 and every four steps to the north east (NewTwinCity.PlaceStake).
        act(0,"Training Ground","^state .* map=1039 ",new[]{"/map 473 522 1039","/map 472 523 1039","/map 477 518 1039","/map 476 519 1039","/map 481 514 1039"});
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

    // --bot-test: without a window and without a question.
    internal static int BotTestAlone()
    {
        string password=null; bool refused;
        try { password=ReadCp03Credential(); }
        catch(Exception error) { Log("BOT_TEST_FAIL "+StopDiagnostic(error)); return 1; }
        return RunBots(password,CancellationToken.None,null,out refused)?0:1;
    }

    // The whole test. The result is in .worker-state\bot-result.txt. Whatever happens: no GM, new passwords, everything stopped that it started.
    internal static bool RunBots(string databasePassword,CancellationToken stop,IProgress<string> show,out bool passwordRefused)
    {
        passwordRefused=false;
        string folder=Path.GetFullPath(Path.Combine(Runtime,@"..\..\.worker-state"));
        if(!Directory.Exists(folder)) folder=Runtime;
        string result=Path.Combine(folder,"bot-result.txt");
        int passed=0,failed=0;
        var clock=Stopwatch.StartNew();
        // A result file that is open elsewhere must not keep the end of the test from locking the accounts.
        Action<string,bool> write=(text,first)=>
        {
            try { if(first) File.WriteAllText(result,text); else File.AppendAllText(result,text); }
            catch(IOException) { failed++; }
            catch(UnauthorizedAccessException) { failed++; }
        };
        write("Test with bots, "+DateTime.Now.ToString("yyyy-MM-dd HH:mm")+Environment.NewLine,true);
        Func<bool,string,string,bool> note=(good,step,answer)=>
        {
            if(good) passed++; else failed++;
            string line=(good?"PASS ":"FAIL ")+step;
            string more=String.Concat((answer??"").Split('\n').Where(x=>x.Trim().Length!=0).Select(x=>"    "+x.TrimEnd()+Environment.NewLine));
            write(line+Environment.NewLine+more.Replace(databasePassword,"[redacted]"),false);
            if(show!=null) show.Report("Test with bots: "+line);
            return good;
        };
        bool accounts=false,mine=false; // mine: the servers are those of this test, not those of the owner
        var last=new string[BotAccounts.Length];
        var things=new string[BotAccounts.Length]; // null: not known since the last action
        var players=new BotTalk[BotAccounts.Length];
        try
        {
            RequireNothingOpen();
            mine=true; BotTest=true;
            VerifyFiles(); VerifyDatabase(databasePassword);
            var passwords=BotPasswords();
            accounts=true; // from here on they are locked again at the end
            SetBotAccounts(databasePassword,passwords,true);
            Log("BOT_TEST_ON 127.0.0.1");
            if(show!=null) show.Report("Test with bots: starting Login and Game on 127.0.0.1...");
            StartServerPair(databasePassword,BotRealm,"520",true);
            Func<int,string,bool> enter=(who,step)=>
            {
                things[who]=null;
                players[who]=new BotTalk(who,passwords[who]);
                string answer=players[who].Answer(clock,stop);
                last[who]=BotPossessions(answer) ?? last[who];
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
                    last[who]=BotPossessions(answer) ?? last[who];
                    all+="> "+line+"\n"+answer+"\n";
                    if(BotGood(answer) && (expected==null || Regex.IsMatch(answer,expected,RegexOptions.Multiline))) return note(true,step,all);
                    if(answer.Contains("disconnected") || BotPossessions(answer)==null) break;
                }
                return note(false,step,all.Length==0?"nothing to try":all);
            };
            Func<int,string> look=who=>
            {
                string answer=players[who].Ask("state",clock,stop);
                last[who]=BotPossessions(answer) ?? last[who];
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
            if(enter(0,"login testbot1"))
            {
                // The example of /map in Commands.cs is the square of Twin City.
                act(0,"command /map","^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
                act(0,"walk",null,Enumerable.Range(0,8).Select(d=>"walk "+d).ToArray());
                act(0,"run",null,Enumerable.Range(0,8).Select(d=>"run "+d).ToArray());
                act(0,"jump",null,new[]{"jump 304 282","jump 296 274","jump 304 274","jump 296 282"});
                act(0,"talk",null,new[]{"say bot check"});
                string seen=players[0].Ask("state",clock,stop);
                note(BotGood(seen),"state",seen);
                act(0,"NPC page","^page .*\\S",Regex.Matches(seen,@"^npc (\d+) ",RegexOptions.Multiline).Cast<Match>().Take(8).Select(m=>"npc "+m.Groups[1].Value).ToArray());
                BotFight(act,look,note);
                if(enter(1,"login testbot2"))
                {
                    act(1,"testbot2 goes to testbot1",@"^state .* map=1002 x=300 y=278 ",new[]{"/map 300 278 1002"});
                    act(0,"testbot1 sees testbot2","^player \\d+ TestBot2 ",new[]{"state"});
                    leave(1,"logout testbot2");
                }
                leave(0,"logout testbot1");
                string before=last[0],had=things[0];
                Thread.Sleep(5000); // the server first saves the player who left
                if(enter(0,"testbot1 comes back"))
                {
                    note(last[0]==before,"same place, money and CP after coming back","before "+before+"\nafter  "+last[0]);
                    look(0);
                    note(!String.IsNullOrEmpty(had) && things[0]==had,"same things after coming back","before\n"+had+"\nafter\n"+things[0]);
                    leave(0,"logout testbot1 again");
                }
            }
        }
        catch(OperationCanceledException) { note(false,"stopped by the owner",null); }
        catch(TimeoutException) { note(false,"no answer in time",null); }
        catch(Exception error) { note(false,"the test broke off",FailureReason(error,databasePassword,out passwordRefused)); }
        finally
        {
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
                    for(int i=0;i<last.Length;i++)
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
            BotTest=false;
            string end="BOT_TEST "+(failed==0 && passed!=0?"PASS ":"FAIL ")+passed+"/"+(passed+failed);
            write(end+Environment.NewLine,false);
            Log(end);
        }
        return failed==0 && passed!=0;
    }
}
