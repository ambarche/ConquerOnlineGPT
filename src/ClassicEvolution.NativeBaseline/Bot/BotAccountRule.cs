using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Which accounts a test with bots may change. The server program works by it, and the check of the bot program proves it.
internal static class BotAccountRule
{
    // Stands in accounts.email (varchar 40) of the accounts that a test made itself. Without it an account belongs to somebody else and is never changed.
    internal const string Mark="ClassicEvolution.Bot test player";

    // What to do with one name: 0 nothing, 1 make the account, 2 change it. owned: how many of the found ones carry the mark.
    internal static int Step(string name,int found,int owned,bool gm)
    {
        if(found==0) return gm?1:0;
        if(!gm) return owned==1?2:0; // locking changes only the marked account, also when somebody else took the same name
        if(found==1 && owned==1) return 2;
        throw new InvalidOperationException("The account "+name+" was not made by the test with bots. It stays as it is.");
    }
}

// Reads the answer to "state" of the test player (BotPlayer.Do, BotWorld.Describe). The check of the bot program proves that both fit together.
internal static class BotAnswer
{
    // The number of one thing of this type; place 0 is the bag. Null: there is none.
    internal static string Thing(string state,uint type,int place)
    {
        var m=Regex.Match(state,@"^item (\d+) type="+type+" place="+place+" ",RegexOptions.Multiline);
        return m.Success?m.Groups[1].Value:null;
    }

    // Every thing in the state, one line each: number, type, place, amount, plus.
    internal static string Things(string state)
    {
        return Sorted(Regex.Matches(state,@"^item (\d+) type=(\d+) place=(\d+) amount=(\d+) plus=(\d+)",RegexOptions.Multiline).Cast<Match>()
            .Select(m=>String.Join(" ",Enumerable.Range(1,5).Select(i=>m.Groups[i].Value))));
    }

    // The saved rows that must equal the seen things: all of the bag and every seen one. The state does not show what lies in a warehouse.
    internal static string Kept(string seen,IEnumerable<string> rows)
    {
        var known=new HashSet<string>(seen.Split('\n').Select(x=>x.Split(' ')[0]));
        return Sorted(rows.Where(x=>{ var part=x.Split(' '); return part[2]=="0" || known.Contains(part[0]); }));
    }

    static string Sorted(IEnumerable<string> lines) { return String.Join("\n",lines.OrderBy(x=>x,StringComparer.Ordinal)); }

    // The number of a living one of this kind at most so many steps away. Null: there is none.
    internal static string Near(string state,string kind,int reach)
    {
        var own=Regex.Match(state,@"^state \w+ map=\d+ x=(\d+) y=(\d+) ",RegexOptions.Multiline);
        if(!own.Success) return null;
        int x=Int32.Parse(own.Groups[1].Value),y=Int32.Parse(own.Groups[2].Value);
        foreach(Match m in Regex.Matches(state,"^"+kind+@" (\d+) .*?(\d+),(\d+) level=\d+ life=-?\d+\r?$",RegexOptions.Multiline))
            if(Math.Abs(Int32.Parse(m.Groups[2].Value)-x)<=reach && Math.Abs(Int32.Parse(m.Groups[3].Value)-y)<=reach) return m.Groups[1].Value;
        return null;
    }
}
