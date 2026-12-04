using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
static class Database {
internal static bool VoteSettlementQualified { get { return false; } }
}
static class Handler {
internal static string NativeRecipeScriptHash(uint npc)
        {
            switch (npc)
            {
                case 10: return "5C782E08FAD512F7CA25590C59036CBAB7C40EAEA17EDB7CD5C9AB3E1BC22C08";
                case 45: return "E2FA8872995120C40DC9E8FC0FCA0EF0D707EAD61EA054ACE348F2AB21894094";
                case 380: return "A521115C5A076ED8623717435D36861368C8245B4D621D649CD63C78B5A838C1";
                case 950: return "1E52D8F08858FA0FC6D094BB0D1DC8C604B4E018068AC87B731923E7B303F004";
                case 1152: return "307096D450580F9E1F6A01E42AD612858603AA5C9FF769C82FE5B865F069857C";
                case 1338: return "2AF60D94F730FC18189138D4D5021661383D273BB7AA2971B77E4173B9EBBE6A";
                case 1342: return "F31678A5A621FF6D5D02728FFDA88442C2D95FF655B8C7AEC71F211C56A0B207";
                case 4293: return "4B18F7777E640BF6ACA9C3CD13C1AC89C8169721565FA48C7B13330014313AF5";
                case 5050: return "F66453409642FD369FC7E3A8A4828AB9E1BB97EF3FCED09C251FE3E3E0C480C2";
                case 5672: return "BA69588457532BB251935B23BEE24BEC0630111BE8D722AC93A4A91DE1890F1A";
                case 6135: return "BA90621EDEFCD5B55DE70025E66FA4BD53DCF57698194813A524E9BB5A3E7A9B";
                case 6297: return "4C6CA3C6393DB4B8F8D2E477B7E3E76F2A23E201ED5283A0A7A95DE057B2DF06";
                case 6298: return "158FB28C5F2DD2837E7C3AB9F0A0AC1C2A84EF29610BED274098494EC74B5B2E";
                case 6299: return "379CF7D7960AB2EB0075522597726B0BAA6F440EF23A3E3DBA58A96CC0BAE342";
                case 6701: return "4D5EAE28610607FA8C8D88D3A4D5BA4A28D58E3C1997A304C4D93E36A52B0B30";
                case 6702: return "E5BF3096EEAC6093B1EB6781893121C4FE2A46BF4D6C746A21B4A598226CDA7B";
                case 7000: return "4BB755CD743646F7B342DAE4690658B1CDD775B98D5637FB7DDA930C0B2F6B4F";
                case 8588: return "CA1148C9F2877DE4BF3BBADCD245A20BC8C9D1075B39ED9786D35655878A1DE9";
                case 8589: return "B6574AF3391679DC3417D0DF8647B197E10DD331EF8DCD54CE06319DDFEFE1CC";
                case 10054: return "D08B2FB007EF569E7E73FB08C2A07D9F57FAFF1B3AA06FCA0F4F36E87BE28FEB";
                case 600075: return "F5EF68320E8DF0DC60190F8B6E8E690EACF25ECBE13589BCAC346C472E33BDE9";
                case 31: return "565EF05F92EA15862B04A40C0D3B1FB8942D33F21D436FA69FD12A918FB81E0D";
                case 390: return "B98ADC3DDDB0EA1553F71EF0660B27669CCEE8E99A70C0CB6B26729B8CF3CDEB";
                case 5: return "2C52D1D129B4F552A4496D11DB854E2CD246B4CA189972D81FF5BE11009184FD";
                case 10003: return "E282C2947251F245B0838E00F6A10FDE2ADDC7603F5D142B59219AA0183307AF";
                case 10002: return "BDB1645270215EAE03F7F615BF5B2D67F39652BC6C67CF994F5075DD3AD5F6D7";
                case 10000: return "D885236FE638C7EA16F7B3BFBBD0E93AE629121FC4E8315CFB18EA9EE73D0338";
                case 10001: return "FFD3524657CB7A701B62B8A088F4CC25CC974BB0CDC6C9D28E0FDD60CE34E1FE";
                case 10022: return "3457C5D1A34E1E69A13670DA7276186E2396A79AD152AC35E50A8A76074B5307";
                case 400: return "97D31C9E27F5F2B70042A5A7BFA83F7581B114D67A234AC8DB822B256594F724";
                case 4972: return "09048EDDDB8EE26E0DB6035699F34180AD6E1545C5BC8B504C77A86BBDD29AC0";
                case 8314: return "227B2C8F93842930CFBBD1247D5E5D32ED0D327F03492B1946808E7708E4D877";
                case 1000:
                case 1002:
                case 1003: return "87C4434C6D280D99BF91019CA28150BBAC6D12B7AD66691962DC0B2FD5FB88D6";
                case 10021: return "29A990FB584406D1687263F6267085EC1123E3835893CBBEA8AE0AC0E95F5336";
                case 10050: return "FCA63744B262AADFA183B213BF5ECB6C0A91D80B447215D8D127BDFEA10CB7ED";
                case 10051: return "6E28FE346B9B6743F15867F86297B4BCEA30F1EAD7D62AD1BC7D11A6FE60F075";
                case 10052: return "018EF876B91066483BF5077DC010E63F7DD873660EB24947A431D3FDD456CC17";
                case 10053: return "57BEBE117DBF6CE6ED1662DA27D24315636B9D5D74430E02DDADD7BB98C70585";
                case 10056: return "0DA71337D32721F8D424DE294ABC137266AB37E9F0EB72C9732C0775414591F5";
                case 101607:
                case 101619:
                case 101621:
                case 101623:
                case 101625: return "8B0E0E0F59C5967FAC386E5D4F944D6BA4C8D830AF8186D2DAFD51C8DA1D3765";
                case 101611: return "7A2F7FE7B5F155B824DC898DEC108826C7D97D0CB9F9BA133B1FEFA1D8F1AA27";
                case 101613: return "A0195214FCB88D8BCAC2B04EFCCCCA2A9FCAACFFC91B50B9D35588FD7A94BE1A";
                case 101615: return "BC39D4B56D23C569B9E677C593A531995A2A19E6FAE6D52CE6CA73680C94BECF";
                case 101617: return "EDD1DEA18A254606A3E5468E6A599D0A11EF8C59246BC44EE427CB63786BD30B";
                case 102063:
                case 102105:
                case 102113: return "15F12BF593C20D69DC748F0060192DFA301106E638BC153AD09A49281FCB80E4";
                case 102091:
                case 102093:
                case 102097:
                case 102109: return "490EE05B4AFD4CAEE4BA5D870DC89A6D2F9B4E51556042EDCF59471C1F0D0BE3";
                case 42: return "6ADF65399772561AC5062015F7F4D23221C84BD2690F20C4CC6F6F6643ED9C68";
                case 43: return "7AC689E32460F61A88A7AD4C880C9178DC9FC7F1066801BDEF0D89DDDF6C32F1";
                case 1010: return "A10551B493AC00C00C030CD2230C621D1CB876AC05C09CB72D6FAF1A161AC79F";
                case 5322: return "0D9DAF97D8DA809C1A7AB98D0AEEC64525B893637FA0FF3D31E095155043887A";
                case 5600: return "443894F7297AE4555DADD3FDC18201CE08F357311A00E6AE6618B7A917D2239B";
                case 10010: return "8023F592FAAC65E0F2636C21E34134F3754ECEA8F21B5226BA474B5B040AF9F2";
                case 1339: return "1DA2B01BDC01C13E713FD69E16AB931DFE3914B96D38C146702E6294F691F367";
                case 1340: return "874313CD89621A6C5F2B9CC19B5B3E9AD087D1A777DFE713C71F97236872CC68";
                case 1341: return "3842E181B0829AB75AF1C1EE2691D11B25CD4D1CEEFF0831D951CDC563ED14FD";
                case 2065: return "223FCEF9CAC96357C7678ADCE6913DEEF3475611158897E542E0DA1725AFA1B9";
                case 2071: return "F77A8B2D25F4D8EAB9130851FF1C1D14CC26C5A331C69D89448453A3006CC1AC";
                case 5004: return "D1BEB6124A3E34A103F3ACD92BAB1A11DD5D8AF4A1F3214FAD0726B5FFD63BF0";
                default: return null;
            }
        }
internal static bool NativeRecipeScriptMatches(uint npc, byte[] script)
        {
            var expected = NativeRecipeScriptHash(npc);
            if (expected == null || script == null || script.Length == 0 || script.Length > 65536) return false;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return String.Equals(expected, BitConverter.ToString(sha.ComputeHash(script)).Replace("-", ""), StringComparison.Ordinal);
        }
internal static bool UnqualifiedVoteNpc(uint npc)
        {
            return npc==123 && !Database.VoteSettlementQualified;
        }
internal static bool NativeQuestMenu(uint npc,uint option)
        {
            return (npc==31 && option==0) || (npc==390 && (option==0 || option==1));
        }
internal static bool NativeQuestHelperDenied(uint npc,uint option)
        {
            return npc==2005 || ((npc==31 || npc==390) && !NativeQuestMenu(npc,option));
        }
}
static class Fixture {
 static int n;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);n++;Console.WriteLine("PASS "+label);}
 static void Before(string text,string first,string second,string label){
  int a=text.IndexOf(first,StringComparison.Ordinal),b=text.IndexOf(second,StringComparison.Ordinal);
  Check(a>=0&&b>a,label);
 }
 static string Helper(string text,string name){
  int i=text.IndexOf("scope.SetVariable(\""+name+"\"",StringComparison.Ordinal);
  if(i<0)throw new Exception("missing "+name);
  int j=text.IndexOf("scope.SetVariable(",i+1,StringComparison.Ordinal);
  return text.Substring(i,j<0?text.Length-i:j-i);
 }
 static void Main(){
  string root=@"D:\CQ GPT\Albetros-Validation\Native5987-QuestHelpers-20261204\";
  string npc=File.ReadAllText(root+"Npc.cs.after"),db=File.ReadAllText(root+"Database.cs.after"),player=File.ReadAllText(root+"Player.cs.after"),packet=File.ReadAllText(root+"PacketHandler.cs.after");
  Check(!Database.VoteSettlementQualified,"vote proof and settlement absent");
  Check(Handler.UnqualifiedVoteNpc(123)&&!Handler.UnqualifiedVoteNpc(124),"vote NPC only");
  foreach(uint id in new uint[]{31,390,2005}){
   var expected=id==31?new uint[]{0}:id==390?new uint[]{0,1}:new uint[0];
   Check(Enumerable.Range(0,256).All(x=>Handler.NativeQuestMenu(id,(uint)x)==expected.Contains((uint)x)),"exact menu matrix "+id);
   Check(Enumerable.Range(0,256).All(x=>Handler.NativeQuestHelperDenied(id,(uint)x)==!expected.Contains((uint)x)),"exact denial matrix "+id);
  }
  Check(Enumerable.Range(0,256).All(x=>!Handler.NativeQuestHelperDenied(10054,(uint)x)),"unrelated travel unchanged");
  foreach(uint id in new uint[]{31,390}){
   byte[] script=File.ReadAllBytes(@"D:\CQ GPT\Albetros1.1 source\Albetros.Game\bin\Debug\NPCs\"+id+".npc");
   Check(Handler.NativeRecipeScriptMatches(id,script),"exact script "+id);script[0]^=1;Check(!Handler.NativeRecipeScriptMatches(id,script),"script drift "+id);
  }
  string entry=npc.Substring(npc.IndexOf("public static void Npc(Player user,"));
  Before(entry,"if (UnqualifiedVoteNpc(npcID)","string code =","reward and quest gate before external script");
  Before(entry,"if (!NativeRecipeScriptMatches(npcID, script))","if(npcID==31 || npcID==390)","hash gate before quest menu");
  Before(entry,"if(!NativeQuestMenu(npcID,linkBack))return;","using(var questReader","exact read-only branches");
  foreach(string h in new[]{"AddItemID","AddItem","AddItemsID","AddItems","RemoveItems"})Before(Helper(npc,h),"if(user.UsesNative5987Game) return false;","return user.","native compound fallback "+h);
  foreach(string h in new[]{"AddProf","RemoveProf","AddSkill","RemoveSkill"})Before(Helper(npc,h),"if(user.UsesNative5987Game) return 0;","user."+h+"(","native progression fallback "+h);
  Before(Helper(npc,"MarriageIcon"),"if(user.UsesNative5987Game) return 0;","DataPacket pack","unqualified native marriage action");
  Before(Helper(npc,"Voted"),"if(!Database.VoteSettlementQualified) return 0;","Database.Voted(user);","vote script no writer");
  Before(db.Substring(db.IndexOf("public static void Voted(Player user)")),"if(!VoteSettlementQualified) return;","user.GainExpBall","vote reward owner gate before EXP");
  Before(db.Substring(db.IndexOf("public static bool CanVote(Player user)")),"if(!VoteSettlementQualified) return false;","DateTime LastVote","vote popup eligibility withheld");
  Before(player.Substring(player.IndexOf("public void DuelistSession()")),"if(UsesNative5987Game) return;","Stamina = MaxStamina;","native dynamic entry blocked before side effects");
  Before(packet.Substring(packet.IndexOf("case 1134:")),"if(user.UsesNative5987Game) break;","QuestPacket receive = ptr;","native quest opcode blocked before parser");
  Console.WriteLine("QUEST_HELPER_PASS "+n);
 }
}
