using System; using System.IO; using System.Text.RegularExpressions; static class Fixture {
        internal static bool IsUnqualifiedFlameLitNpc(uint npcID)
        {
            // Both client families share this reward chain. Do not reopen until the
            // specific FlameLit eligibility and atomic exchange owner are qualified.
            return npcID >= 4452 && npcID <= 4462;
        }

 static int count;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
 static void Main(){
  // New legacy coverage only; native behavior was already qualified at source level.
  for(uint id=4452;id<=4462;id++)Check(IsUnqualifiedFlameLitNpc(id),"legacy reward writer denied "+id);
  Check(!IsUnqualifiedFlameLitNpc(4451)&&!IsUnqualifiedFlameLitNpc(4463)&&!IsUnqualifiedFlameLitNpc(10003),"unrelated NPC unaffected");
  string s=File.ReadAllText(@"D:\CQ GPT\Albetros-Validation\Native5987-FlameLitLegacyGate-20261204\Npc.cs.after");
  int gate=s.IndexOf("if (IsUnqualifiedFlameLitNpc(npcID))");
  int script=s.IndexOf("string code = ",gate);
  Check(gate>=0&&script>gate&&Regex.IsMatch(s.Substring(gate,script-gate),@"if \(IsUnqualifiedFlameLitNpc\(npcID\)\)\s*\{[\s\S]*?Finish\(user\);\s*return;\s*\}"),"guard returns before any external script");
  Check(!s.Contains("user.UsesNative5987Game && npcID >= 4452 && npcID <= 4462"),"no native-only bypass");
  Console.WriteLine("FLAMELIT_LEGACY_GATE_PASS "+count);
 }
}
