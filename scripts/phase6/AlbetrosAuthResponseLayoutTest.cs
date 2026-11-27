using System;
using System.Reflection;
using System.Text;
using Albetros.Core.Packets.Login;
class AuthResponseLayoutTest {
    static void Check(bool b,string name){if(!b)throw new Exception(name);}
    static int Main(){
        try {
            var method=typeof(Albetros.Login.LoginServer).GetMethod("EncodeAuthResponse",BindingFlags.Static|BindingFlags.NonPublic);
            Check(method!=null,"encoder missing");
            foreach(uint key in new uint[]{1,12,57,10000041}){
                var packet=AuthResponsePacket.Create();
                packet.Key=key;
                if(key==10000041){packet.UID=123;packet.Port=5816;packet.IPAddress="127.0.0.1";}
                var b=(byte[])method.Invoke(null,new object[]{packet});
                Check(b.Length==54 && BitConverter.ToUInt16(b,0)==54 && BitConverter.ToUInt16(b,2)==1055,"header");
                Check(BitConverter.ToUInt32(b,8)==key,"result");
                for(int i=36;i<54;i++)Check(b[i]==0,"nonzero tail");
                if(key==10000041){
                    Check(BitConverter.ToUInt32(b,4)==123 && BitConverter.ToUInt32(b,12)==5816,"handoff layout");
                    Check(Encoding.ASCII.GetString(b,20,16).TrimEnd('\0')=="127.0.0.1","address");
                }
                Console.WriteLine("PASS response key class "+(key==10000041?"synthetic success":key.ToString())+"; length=54; zero tail");
            }
            var bad=AuthResponsePacket.Create();bad.Size=36;
            try{method.Invoke(null,new object[]{bad});throw new Exception("bad size accepted");}
            catch(TargetInvocationException ex){Check(ex.InnerException is InvalidOperationException,"wrong rejection");}
            Console.WriteLine("PASS invalid size rejected");
            return 0;
        }catch(Exception e){Console.WriteLine("FAIL "+e.GetType().Name+": "+e.Message);return 1;}
    }
}

