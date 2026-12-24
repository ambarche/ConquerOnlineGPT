using System;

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
