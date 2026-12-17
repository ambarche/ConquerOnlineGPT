using System;
public class NativeJumpFixture {
 internal static bool NativeJumpAllowed(int x, int y, int originX, int originY, int targetX, int targetY,
            bool seen, uint now, uint last, uint clientNow, uint clientLast)
        {
            int distance = Math.Max(Math.Abs(targetX - x), Math.Abs(targetY - y));
            return originX == x && originY == y && distance > 0 && distance < 18 &&
                (!seen || (unchecked(now - last) >= 400 &&
                    unchecked(clientNow - clientLast) >= 400 && unchecked(clientNow - clientLast) < 0x80000000u));
        }
 static int n;
 static void Check(bool test, string label){if(!test)throw new Exception(label);n++;}
 static int Main(){try{
 Check(NativeJumpAllowed(100,100,100,100,101,100,false,1000,999,1000,999),"first");
 Check(!NativeJumpAllowed(100,100,99,100,101,100,false,1000,999,1000,999),"origin");
 Check(!NativeJumpAllowed(100,100,100,100,100,100,false,1000,999,1000,999),"zero");
 Check(!NativeJumpAllowed(100,100,100,100,118,100,false,1000,999,1000,999),"distance18");
 Check(NativeJumpAllowed(100,100,100,100,117,100,false,1000,999,1000,999),"distance17");
 Check(!NativeJumpAllowed(100,100,100,100,101,100,true,1399,1000,1400,1000),"servercooldown");
 Check(!NativeJumpAllowed(100,100,100,100,101,100,true,1400,1000,1399,1000),"clientcooldown");
 Check(NativeJumpAllowed(100,100,100,100,101,100,true,1400,1000,1400,1000),"cooldown400");
 Console.WriteLine("T50_NATIVE_JUMP_SOURCE_PASS "+n);return 0;
 }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}}
}