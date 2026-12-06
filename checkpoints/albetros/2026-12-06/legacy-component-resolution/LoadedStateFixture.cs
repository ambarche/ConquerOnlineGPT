using System;
using System.IO;
using DMapLoader;

// Proposed new review-only fixture, not executed in this checkpoint.
// Only Loaded-state delta; prior map cells qualification is retained.
internal static class LoadedStateFixture
{
    private static void Check(bool value, string label)
    { if (!value) throw new Exception(label); }
    public static int Main()
    {
        var root = Path.Combine(Path.GetTempPath(), "SMapLoaded-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root,"ini"));
        Directory.CreateDirectory(Path.Combine(root,"map","smap"));
        try
        {
            using(var w = new BinaryWriter(File.Create(Path.Combine(root,"ini","GameMap.Dat"))))
            {
                w.Write(1); w.Write(7u);
                byte[] name = System.Text.Encoding.ASCII.GetBytes("map/map/test.dmap");
                w.Write(name.Length); w.Write(name); w.Write(0u);
            }
            using(var w = new BinaryWriter(File.Create(Path.Combine(root,"map","smap","7.smap"))))
            {
                w.Write(7); w.Write(3); w.Write(4); w.Write(4);
                w.Write(new byte[]{0x12,0x80,0}); w.Write(new byte[4]);
                w.Write(new byte[]{0xe4,0x1b,0x55}); w.Write(new byte[5]); w.Write(0);
            }
            var server = new DMapServer { ConquerPath = root };
            Check(!server.Loaded,"initial not loaded");
            server.Load(true);
            Check(server.Loaded && server.Maps.Count==1 && server.Maps[7].Check(1,0),"successful publication");
            var prior=server.Maps;
            File.WriteAllBytes(Path.Combine(root,"ini","GameMap.Dat"),new byte[]{1});
            bool failed=false;
            try { server.Load(true); } catch (IOException) { failed=true; }
            Check(failed && !server.Loaded && Object.ReferenceEquals(prior,server.Maps),"failure no partial publication");
            Console.WriteLine("LOADED_STATE_PASS=3"); return 0;
        }
        finally { Directory.Delete(root,true); }
    }
}
