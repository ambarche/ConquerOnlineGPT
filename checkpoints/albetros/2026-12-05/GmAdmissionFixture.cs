using System;using System.Globalization;
public enum PlayerPermission : uint
    {
        Error = 0,
        Player = 1,
        Helper = 2,
        Moderator = 3,
        PM = 4,
        GM = 5,

        Banned = 255
    }
namespace Albetros.Core { public static class Common {public const int MAX_USERMONEY = 1000000000;}}
static class Database {internal static bool ValidNativeCurrency(uint money, uint cp)
        {
            return money <= (uint)Albetros.Core.Common.MAX_USERMONEY && cp <= int.MaxValue;
        }}
static class Handler {
internal enum NativeGmAction { Unavailable, Denied, Usage, Permission, Map, Money, CP, Item }
internal static NativeGmAction ClassifyNativeGmCommand(PlayerPermission permission, string[] data, bool talk)
        {
            if (!talk || data == null || data.Length == 0 || String.IsNullOrEmpty(data[0]))
                return NativeGmAction.Unavailable;
            string command = data[0].ToLowerInvariant();
            if (command == "/permission")
                return data.Length == 1 ? NativeGmAction.Permission : NativeGmAction.Usage;
            if (command != "/map" && command != "/set" && command != "/itemid")
                return NativeGmAction.Unavailable;
            if (permission != PlayerPermission.GM) return NativeGmAction.Denied;
            uint value; ushort x, y; uint map;
            if (command == "/map")
                return TryNativeMapCommand(data,out x,out y,out map) ? NativeGmAction.Map : NativeGmAction.Usage;
            if (command == "/itemid")
                return data.Length == 2 && uint.TryParse(data[1],NumberStyles.None,CultureInfo.InvariantCulture,out value) && value > 0
                    ? NativeGmAction.Item : NativeGmAction.Usage;
            if (data.Length != 3 || !uint.TryParse(data[2],NumberStyles.None,CultureInfo.InvariantCulture,out value))
                return NativeGmAction.Usage;
            if (String.Equals(data[1],"Money",StringComparison.OrdinalIgnoreCase) && Database.ValidNativeCurrency(value,0))
                return NativeGmAction.Money;
            if (String.Equals(data[1],"CP",StringComparison.OrdinalIgnoreCase) && Database.ValidNativeCurrency(0,value))
                return NativeGmAction.CP;
            return NativeGmAction.Usage;
        }
internal static bool TryNativeMapCommand(string[] data, out ushort x, out ushort y, out uint map)
        {
            x = 0; y = 0; map = 0;
            return data != null && data.Length == 4 &&
                ushort.TryParse(data[1], NumberStyles.None, CultureInfo.InvariantCulture, out x) &&
                ushort.TryParse(data[2], NumberStyles.None, CultureInfo.InvariantCulture, out y) &&
                uint.TryParse(data[3], NumberStyles.None, CultureInfo.InvariantCulture, out map) &&
                map > 0 && map <= Int32.MaxValue;
        }
}
static class Fixture {
 static int n;
 static void C(PlayerPermission p,bool talk,Handler.NativeGmAction expected,params string[] words){
  var actual=Handler.ClassifyNativeGmCommand(p,words,talk);
  if(actual!=expected)throw new Exception(String.Join(" ",words)+" expected "+expected+" actual "+actual);
  n++;Console.WriteLine("PASS "+p+" "+String.Join(" ",words)+" => "+actual);
 }
 static void Main(){
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Permission,"/permission");
  C(PlayerPermission.Player,true,Handler.NativeGmAction.Permission,"/permission");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Map,"/map","378","374","1002");
  C(PlayerPermission.Player,true,Handler.NativeGmAction.Denied,"/map","378","374","1002");
  C(PlayerPermission.Helper,true,Handler.NativeGmAction.Denied,"/map","378","374","1002");
  C(PlayerPermission.Banned,true,Handler.NativeGmAction.Denied,"/set","CP","100");
  C(PlayerPermission.PM,true,Handler.NativeGmAction.Denied,"/itemid","132006");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.CP,"/set","CP","100");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Money,"/set","Money","10000");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Item,"/itemid","132006");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Usage,"/itemid","132006","12");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Usage,"/set","Level","130");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Usage,"/set","5","100");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Usage,"/set","CP","2147483648");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Usage,"/set","Money","4294967295");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Usage,"/map","-1","374","1002");
  C(PlayerPermission.GM,false,Handler.NativeGmAction.Unavailable,"/set","CP","100");
  C(PlayerPermission.GM,true,Handler.NativeGmAction.Unavailable,"/teleport","378","374","1002");
  C(PlayerPermission.Player,true,Handler.NativeGmAction.Denied,"/itemid","132006");
  Console.WriteLine("TOTAL="+n);
 }
}