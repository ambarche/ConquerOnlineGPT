using System;
internal static class QualificationActualCandidateFixture
{
    static int Main(string[] args)
    {
        if(args.Length!=2)return 2;
        int count=OfflineCandidateManifest.Verify(args[0],args[1],"D869A44F499129AE982F25F643CBB802202EE28DBD82401FC9C1909CA10B9463",26);
        Console.WriteLine("ACTUAL_CANDIDATE_HASH_PASS="+count);
        return count==26?0:1;
    }
}