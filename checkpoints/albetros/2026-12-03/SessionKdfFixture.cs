using System;
using System.Linq;
using System.Reflection;
using System.Text;
using Albetros.Game;
class SessionKdfFixture {
 static byte[] H(string s){return Enumerable.Range(0,s.Length/2).Select(i=>Convert.ToByte(s.Substring(2*i,2),16)).ToArray();}
 static int Main(){
 var t=typeof(Player).Assembly.GetType("Albetros.Game.Native5987CastCipher",true);
 var m=t.GetMethod("DeriveSessionKey",BindingFlags.Static|BindingFlags.NonPublic);
 string[] inputs={"0102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f202122232425262728292a2b2c2d2e2f303132333435363738393a3b3c3d3e3f40","61626300646566","ff8001","000102"};
 string[] expected={"50e845bfe6c70fee663ab5500fd0c411a48f02228e41475a4201e8bd1e9e1e09","900150983cd24fb0d6963f7d28e17f72826841b584f7f48fed12b157cf1e08c9","984df5f691901764666f4ed5d1e4fab133da3f5f5a950f6d6091c9cc8b40055f","d41d8cd98f00b204e9800998ecf8427e020eb29b524d7ba672d9d48bc72db455"};
 for(int i=0;i<inputs.Length;i++){var b=(byte[])m.Invoke(null,new object[]{H(inputs[i])});if(Encoding.ASCII.GetString(b)!=expected[i])return 1;Console.WriteLine("PASS synthetic KDF "+(i+1));}
 Console.WriteLine("SESSION_KDF_PASS 4/4");return 0;
 }
}
