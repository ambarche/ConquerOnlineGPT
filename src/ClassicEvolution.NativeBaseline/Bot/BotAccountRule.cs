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

// BOT8: the pictures of one run lie in one folder with the time as its name.
internal static class BotPictureRule
{
    internal const string Name="yyyyMMdd-HHmmss";

    // The folders to remove before a new run, so that the last three runs stay. Anything with another name is left alone.
    internal static string[] Old(IEnumerable<string> folders)
    {
        return folders.Where(x=>Regex.IsMatch(x,@"\A[0-9]{8}-[0-9]{6}\z")).OrderByDescending(x=>x,StringComparer.Ordinal).Skip(2).ToArray();
    }
}

// BOT8: how far a saved place ("map x y money cp") is from a point. -1: another map or nothing saved.
internal static class BotPlaceRule
{
    internal static int Steps(string saved,int map,int x,int y)
    {
        var m=Regex.Match(saved??"",@"\A(\d+) (\d+) (\d+) ");
        if(!m.Success || Int32.Parse(m.Groups[1].Value)!=map) return -1;
        return Math.Max(Math.Abs(Int32.Parse(m.Groups[2].Value)-x),Math.Abs(Int32.Parse(m.Groups[3].Value)-y));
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

    // Window values: life, two attacks, defence, four final bonuses. The +12 necklace gives 2553 life.
    // FullBackup Macaque: at least 156*.85=132 before defence. Up to 120 defence leaves more than 1 for the Tower.
    internal static bool TowerAlone(string worn,string open)
    {
        if(String.IsNullOrEmpty(worn) || String.IsNullOrEmpty(open)) return false;
        long[] a=worn.Split(' ').Select(x=>Int64.Parse(x)).ToArray(),b=open.Split(' ').Select(x=>Int64.Parse(x)).ToArray();
        return a.Length==8 && b.Length==8 && b[0]+2553<=a[0] && b[3]<=120 && b[6]>1000 &&
            new[]{1,2,4,5,6,7}.All(i=>a[i]==b[i]);
    }

    internal static bool TalismansRepaired(string fresh,string broken,string repaired,string observer)
    {
        if(String.IsNullOrEmpty(fresh) || repaired!=fresh || observer!=fresh) return false;
        string[] fields=fresh.Split(' ');
        return fields.Length==8 && fields.Skip(4).All(x=>Regex.IsMatch(x,@"^[1-9]\d*$")) &&
            broken==String.Join(" ",fields.Take(4))+" 0 0 0 0";
    }

    internal static string NewBagItem(string before,string now,uint type)
    {
        var original=new HashSet<string>(before.Split('\n').Select(row=>row.Split(' ')[0]));
        return Regex.Matches(now,@"^item (\d+) type="+type+" place=0 ",RegexOptions.Multiline)
            .Cast<Match>().Select(m=>m.Groups[1].Value).FirstOrDefault(uid=>!original.Contains(uid));
    }

    // Albetros Equipment.EquipItem returns the previous right-hand weapon to the bag.
    internal static string ReturnedWeapon(string before)
    {
        var weapon=Regex.Match(before,@"^item \d+ type=\d+ place=4 amount=\d+ plus=\d+",RegexOptions.Multiline);
        return weapon.Value.Replace(" place=4 "," place=0 ");
    }

    internal static bool EmbedBagMatches(string returned,string after)
    {
        var bag=Regex.Matches(after,@"^item \d+ type=\d+ place=0 amount=\d+ plus=\d+",RegexOptions.Multiline);
        return returned.Length==0 ? bag.Count==0 : bag.Count==1 && bag[0].Value==returned;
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

    // The answer to "pk" (BotWorld.Names). -1: it is not there.
    static int Of(string answer,string field)
    {
        var m=Regex.Match(answer,@"^pk \d+ .*?\b"+field+@"=(\d+)",RegexOptions.Multiline);
        return m.Success?Int32.Parse(m.Groups[1].Value):-1;
    }
    internal static int Points(string answer) { return Of(answer,"points"); }
    internal static int Life(string answer) { return Of(answer,"life"); }

    // The answer to "stats" (BotWorld.Attributes): strength, agility, vitality, spirit, free points, life, most life, mana, most mana. Null: not there.
    internal static long[] Stats(string answer)
    {
        var m=Regex.Match(answer,@"^stats((?: \d+){9})\r?$",RegexOptions.Multiline);
        return m.Success?m.Groups[1].Value.Trim().Split(' ').Select(x=>Int64.Parse(x)).ToArray():null;
    }

    // Life for so much vitality, the formula of the original: 24 each, more for a Trojan (Common.cs).
    internal static long LifeOf(int job,int vitality)
    {
        int bonus=job>=10 && job<=15?new[]{100,105,108,110,112,115}[job-10]:100;
        return 24L*vitality*bonus/100;
    }

    // The name of this player, own or on the screen, has the colour of the points. Null: the own one.
    internal static bool Coloured(string answer,string uid,int points)
    {
        return Regex.IsMatch(answer,(uid==null?@"^pk \d+":"^(pk|sees) "+uid)+@" (points=\d+ )?name="+(points>99?"black":points>29?"red":"white")+@"\b",RegexOptions.Multiline);
    }

    // BN1: this player has the blue name of an attacker.
    internal static bool Blue(string answer,string uid) { return Regex.IsMatch(answer,"^blue "+uid+@"\r?$",RegexOptions.Multiline); }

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
