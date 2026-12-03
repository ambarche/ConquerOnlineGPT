using System;
using System.Linq;
using System.Reflection;
using Albetros.Game.Packet;
class NativeMateFixture {
 static int n;
 static MethodInfo dec=typeof(StringPacket).GetMethod("TryDecodeNativeMate",BindingFlags.Static|BindingFlags.NonPublic);
 static MethodInfo enc=typeof(StringPacket).GetMethod("EncodeNativeMate",BindingFlags.Static|BindingFlags.NonPublic);
 static bool Decode(byte[] b,out uint uid){object[] a={b,0u};bool ok=(bool)dec.Invoke(null,a);uid=(uint)a[1];return ok;}
 static byte[] Encode(uint uid,string name){return (byte[])enc.Invoke(null,new object[]{uid,name});}
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);n++;}
 static void Main(){const uint id=10000041;uint target;
 var f=Encode(id,"");Check(f.Length==25&&Decode(f,out target)&&target==id,"empty packed request");
 var fixedForm=new byte[23];fixedForm[0]=15;fixedForm[2]=247;fixedForm[3]=3;Array.Copy(BitConverter.GetBytes(id),0,fixedForm,8,4);fixedForm[12]=16;
 Check(Decode(fixedForm,out target)&&target==id,"fixed request");
 var r=Encode(id,"Mate");Check(r.Length==29&&BitConverter.ToUInt16(r,0)==21&&BitConverter.ToUInt32(r,8)==id&&r[12]==16&&r[13]==1&&r[14]==4&&System.Text.Encoding.Default.GetString(r,15,4)=="Mate","native response");
 Check(!Decode(r,out target),"request cannot contain response text");
 Check(!Decode(f.Take(24).ToArray(),out target),"truncated");
 var b=(byte[])f.Clone();b[12]=26;Check(!Decode(b,out target),"unsupported action");
 b=(byte[])f.Clone();b[13]=255;Check(!Decode(b,out target),"invalid count");
 b=(byte[])f.Clone();b[14]=255;Check(!Decode(b,out target),"invalid string length");
 b=(byte[])f.Clone();b[15]=1;Check(!Decode(b,out target),"invalid reserved byte");
 b=(byte[])f.Clone();Array.Clear(b,8,4);Check(!Decode(b,out target),"zero target");
 Check(Encode(0,"Mate")==null&&Encode(id,new string('a',256))==null,"invalid response");
 Console.WriteLine("NATIVE_MATE_PASS "+n);}
}
