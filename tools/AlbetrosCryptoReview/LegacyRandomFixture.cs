using System;
using System.Threading.Tasks;
using Albetros.Encryption;

internal static class LegacyRandomFixture
{
    static void Check(bool condition,string label)
    {
        if(!condition)throw new InvalidOperationException(label);
        Console.WriteLine("PASS "+label);
    }
    static int Main()
    {
        var one=new LegacyRandom(1);
        int[] expected={41,18467,6334,26500,19169};
        foreach(int value in expected)Check(one.Next()==value,"fixed vector "+value);
        var a=new LegacyRandom(1);
        var b=new LegacyRandom(1);
        for(int i=0;i<1024;i++)if(a.Next()!=b.Next())throw new Exception("interleaved instance mismatch");
        Check(true,"1024 interleaved values");
        var baseline=new short[64][];
        for(int i=0;i<baseline.Length;i++){
            var x=new LegacyRandom(i-32);baseline[i]=new short[64];
            for(int j=0;j<64;j++)baseline[i][j]=x.Next();
        }
        Parallel.For(0,64,i=>{
            var x=new LegacyRandom(i-32);
            for(int j=0;j<64;j++)if(x.Next()!=baseline[i][j])throw new Exception("parallel instance mismatch");
        });
        Check(true,"64 independent concurrent sequences");
        Console.WriteLine("PASS_COUNT=7");
        return 0;
    }
}
