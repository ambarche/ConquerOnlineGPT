using System;
using System.Reflection;
using Albetros.Game;
using Albetros.Game.Packet;
class NativeGhostReviveFixture {
 static int n;
 static void Check(bool b,string s){if(!b)throw new Exception(s);n++;}
 static MethodInfo Find(Type t,string name,Type[] types){return t.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic,null,types,null);}
 static MethodInfo move=Find(typeof(Player),"NativeMovementStateAllowed",new[]{typeof(uint),typeof(bool),typeof(bool),typeof(ushort)});
 static MethodInfo revive=Find(typeof(Player),"NativeCityReviveAllowed",new[]{typeof(uint),typeof(bool),typeof(bool),typeof(ushort),typeof(DateTime),typeof(DateTime)});
 static MethodInfo decode=Find(typeof(DataPacket),"TryDecodeNativeCityRevive",new[]{typeof(byte[]),typeof(uint)});
 static bool M(uint hp,bool dead,bool ghost,ushort transform){return (bool)move.Invoke(null,new object[]{hp,dead,ghost,transform});}
 static bool R(uint hp,bool dead,bool ghost,ushort transform,DateTime killed,DateTime now){return (bool)revive.Invoke(null,new object[]{hp,dead,ghost,transform,killed,now});}
 static bool D(byte[] b,uint uid=10000041){return (bool)decode.Invoke(null,new object[]{b,uid});}
 static byte[] Frame(){var f=new byte[50];f[0]=42;Buffer.BlockCopy(BitConverter.GetBytes((ushort)10010),0,f,2,2);Buffer.BlockCopy(BitConverter.GetBytes(10000041u),0,f,8,4);f[24]=94;return f;}
 static void Main(){
 Check(M(1,false,false,0),"living");
 Check(M(0,true,true,98),"ghost 98");Check(M(0,true,true,99),"ghost 99");
 Check(!M(0,true,true,0),"corpse");Check(!M(0,true,false,98),"missing ghost");
 Check(!M(0,false,true,98),"missing dead");Check(!M(0,false,false,0),"zero health");
 Check(!M(1,true,true,98),"inconsistent live state");Check(!M(0,true,true,100),"wrong transform");
 var now=new DateTime(2026,12,4,0,0,0);var death=now.AddSeconds(-20);
 Check(R(0,true,true,98,death,now),"20 second boundary");
 Check(!R(0,true,true,98,death.AddMilliseconds(1),now),"early");
 Check(!R(1,false,false,0,death,now),"duplicate/living");
 Check(!R(0,true,true,0,death,now),"corpse");Check(!R(0,true,true,99,DateTime.MinValue,now),"missing death timestamp");
 Check(!R(0,true,true,99,now.AddSeconds(1),now),"future time");
 Check(D(Frame()),"native city request");Check(!D(Frame(),123),"wrong uid");Check(!D(Frame(),0),"no session uid");Check(!D(null),"null");
 foreach(int i in new[]{0,2,8,12,13,24,26,28,41}){var f=Frame();f[i]^=1;Check(!D(f),"reject mutation "+i);}
 Check(!D(new byte[49]),"short");Check(!D(new byte[51]),"long");
 Console.WriteLine("NATIVE_GHOST_REVIVE_PASS "+n);
 }
}
