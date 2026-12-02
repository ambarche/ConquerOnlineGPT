using System;
internal static class ActualCandidateFixture
{
    static int Main(string[] args)
    {
        if(args.Length!=2)return 2;
        int count=OfflineCandidateManifest.Verify(args[0],args[1],"5F71DB91C330B406F87D5A59DC97D0D9555DF4AFF5B60B6E5F39E40836B182C1",26);
        Console.WriteLine("ACTUAL_CANDIDATE_HASH_PASS="+count);
        return count==26?0:1;
    }
}