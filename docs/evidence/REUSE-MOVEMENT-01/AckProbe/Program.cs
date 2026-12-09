using System;
using System.IO;
using System.Reflection;
using Albetros.Game.Packet;
class Probe {
 static readonly BindingFlags F=BindingFlags.NonPublic|BindingFlags.Static;
 static readonly MethodInfo Ack=typeof(Albetros.Game.PacketHandler).GetMethod("Legacy5517CorrectionReplyAllowed",F);
 static readonly MethodInfo Mask=typeof(Albetros.Game.PacketHandler).GetMethod("Legacy5517JumpRejectionMask",F);
 static int count;
 static void Check(string label,bool ok){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);count++;}
 static DataPacket Decode(byte[] bytes){unsafe{fixed(byte* ptr=bytes)return ptr;}}
 static object[] AckArgs(){var bytes=File.ReadAllBytes("correction.bin");var v=Decode(bytes);
 if((int)v.Action!=146)throw new Exception("wrong action");
 return new object[]{bytes.Length,BitConverter.ToUInt16(bytes,0),v.Id,10000041u,v.Data4,1002u,v.Data1Low,v.Data1High,(ushort)523,(ushort)354,v.Direction,v.Data3,v.Data5,v.Data6,true,100u};}
 static bool Accept(object[] a){return (bool)Ack.Invoke(null,a);}
 static void Reject(string name,int i,object val){var a=AckArgs();a[i]=val;Check(name,!Accept(a));}
 static object[] JumpArgs(){var bytes=File.ReadAllBytes("jump-518-355.bin");var v=Decode(bytes);return new object[]{bytes.Length,BitConverter.ToUInt16(bytes,0),v.Id,10000041u,v.Data4,1002u,v.Data6,true,523,354,(int)v.Data3Low,(int)v.Data3High,(int)v.Data1Low,(int)v.Data1High,false,2000u,0u,v.Timestamp,0u,0u};}
 static int Reason(object[] a){return (int)Mask.Invoke(null,a);}
 static void Bit(string name,int i,object val,int bit){var a=JumpArgs();a[i]=val;Check(name,Reason(a)==bit);}
 static int Main(){
 Check("actual serializer correction accepted",Accept(AckArgs()));
 Reject("unsolicited/replayed ack",14,false);Reject("expired ack",15,5001u);Reject("wrong identity",2,10000042u);Reject("wrong map",4,1010u);Reject("wrong coordinates",6,(ushort)522);Reject("wrong direction",10,(ushort)8);Reject("unexpected origin",11,1u);Reject("reserved field",12,0u);Reject("nonzero flag",13,(byte)1);Reject("truncated frame",0,45);Reject("wrong declared length",1,(ushort)37);
 Check("actual jump fields no rejection",Reason(JumpArgs())==0);
 Bit("shape mask",0,45,1);Bit("state mask",7,false,2);Bit("origin mask",10,522,4);Bit("range mask",12,541,4);Bit("walk pacing mask",19,1950u,16);
 var a=JumpArgs();a[14]=true;a[16]=1900u;a[18]=1400u;Check("jump cooldown mask",Reason(a)==8);
 a=JumpArgs();a[7]=false;a[10]=522;Check("combined state and origin mask",Reason(a)==6);
 Console.WriteLine("REUSE_ACK_DIAGNOSTICS_PASS checks="+count);return 0;
 }
}
