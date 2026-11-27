using System;
using System.Reflection;
using System.Text;
using Albetros.Core.Packets.Login;
class CompatibilityLayoutTest {
    static void Check(bool ok,string label){if(!ok)throw new InvalidOperationException(label);}
    static int Main(){
        try{
            var method=typeof(Albetros.Login.LoginServer).GetMethod("EncodeAuthResponse",BindingFlags.Static|BindingFlags.NonPublic);
            Check(method!=null,"Encoder missing");
            foreach(int size in new[]{54,36}){
                Environment.SetEnvironmentVariable("ALBETROS_AUTH_5517",size==36?"1":null);
                foreach(uint key in new uint[]{1,12,57,10000041}){
                    var p=AuthResponsePacket.Create();p.Key=key;
                    if(key==10000041){p.UID=123;p.Port=5816;p.IPAddress="127.0.0.1";}
                    byte[] bytes=(byte[])method.Invoke(null,new object[]{p});
                    Check(bytes.Length==size && BitConverter.ToUInt16(bytes,0)==size && BitConverter.ToUInt16(bytes,2)==1055,"Header");
                    Check(BitConverter.ToUInt32(bytes,8)==key,"Result");
                    for(int i=36;i<size;i++)Check(bytes[i]==0,"Legacy tail");
                    if(key==10000041){
                        Check(BitConverter.ToUInt32(bytes,4)==123 && BitConverter.ToUInt32(bytes,12)==5816,"Handoff");
                        Check(Encoding.ASCII.GetString(bytes,20,16).TrimEnd('\0')=="127.0.0.1","Address");
                    }
                }
                Console.WriteLine("AUTH_RESPONSE_LAYOUT PASS size="+size+" cases=4");
            }
            var invalid=AuthResponsePacket.Create();invalid.Size=35;
            try{method.Invoke(null,new object[]{invalid});throw new Exception("Invalid input accepted");}catch(TargetInvocationException e){Check(e.InnerException is InvalidOperationException,"Wrong rejection");}
            Console.WriteLine("INVALID_INPUT_REJECTED PASS");return 0;
        }catch(Exception e){Console.WriteLine("FAIL "+e.GetType().Name+": "+e.Message);return 1;}
    }
}
