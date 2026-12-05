using System;
using System.Reflection;
using System.Threading;
using Rng = msvcrt.msvcrt;
class Acceptance
{
    static int checks;
    static void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks++; }
    static void Main()
    {
        int[] seeds = { 0, 1, -1, int.MinValue, int.MaxValue, 12345, 65536, -12345 };
        short[][] expected = { new short[] { 38, 7719, 21238, 2437, 8855, 11797, 8365, 32285, 10450, 30612, 5853, 28100, 1142, 281, 20537, 15921 },
            new short[] { 41, 18467, 6334, 26500, 19169, 15724, 11478, 29358, 26962, 24464, 5705, 28145, 23281, 16827, 9961, 491 },
            new short[] { 35, 29739, 3374, 11141, 31308, 7870, 5253, 2445, 26706, 3992, 6001, 28056, 11771, 16503, 31113, 31351 },
            new short[] { 38, 7719, 21238, 2437, 8855, 11797, 8365, 32285, 10450, 30612, 5853, 28100, 1142, 281, 20537, 15921 },
            new short[] { 35, 29739, 3374, 11141, 31308, 7870, 5253, 2445, 26706, 3992, 6001, 28056, 11771, 16503, 31113, 31351 },
            new short[] { 7584, 19164, 25795, 22125, 5828, 23405, 27477, 5413, 29072, 23404, 14959, 14800, 20443, 21732, 9534, 14076 },
            new short[] { 17443, 1584, 32475, 22998, 13732, 26862, 5154, 14270, 16367, 26173, 12002, 31157, 25763, 21650, 31182, 21874 },
            new short[] { 25261, 29042, 16681, 15517, 11882, 189, 22021, 26390, 24596, 5052, 29515, 8633, 14610, 11598, 31540, 17765 } };
        var a = typeof(Rng).Assembly.GetName();
        Check(a.Name == "msvcrt" && a.Version.ToString() == "1.0.0.0" && (a.GetPublicKeyToken() == null || a.GetPublicKeyToken().Length == 0), "assembly identity");
        Check(typeof(Rng).FullName == "msvcrt.msvcrt" && typeof(Rng).IsPublic && !typeof(Rng).IsAbstract && !typeof(Rng).IsSealed, "type identity");
        Check(typeof(Rng).GetConstructor(Type.EmptyTypes) != null, "public ctor");
        Check(typeof(Rng).GetMethod("srand",new[]{typeof(int)}).ReturnType == typeof(void), "srand signature");
        Check(typeof(Rng).GetMethod("rand",Type.EmptyTypes).ReturnType == typeof(short), "rand signature");
        Check(typeof(Rng).Assembly.GetReferencedAssemblies().Length == 1 && typeof(Rng).Assembly.GetReferencedAssemblies()[0].Name == "mscorlib", "dependency closure");
        Check(Rng.rand() == expected[0][0], "unseeded default zero");
        for (int j=0;j<seeds.Length;j++) {
            Rng.srand(seeds[j]);
            for(int i=0;i<16;i++) Check(Rng.rand()==expected[j][i], "vector "+j+":"+i);
            Rng.srand(seeds[j]); Check(Rng.rand()==expected[j][0], "reseed "+j);
        }
        using(var ready = new Barrier(2)) {
            Exception failure = null;
            var t = new Thread(() => {
                try { Rng.srand(seeds[5]); ready.SignalAndWait();
                    for(int i=0;i<16;i++) if(Rng.rand()!=expected[5][i]) throw new Exception("worker isolation");
                } catch(Exception e) { failure=e; }
            });
            Rng.srand(seeds[1]); t.Start(); ready.SignalAndWait();
            for(int i=0;i<16;i++) Check(Rng.rand()==expected[1][i], "main isolation "+i);
            t.Join(); Check(failure==null, "worker isolation");
        }
        Console.WriteLine("PASS assertions="+checks);
    }
}
