using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Reflection;
using Albetros.Login;
using Albetros.Encryption;

internal static class LoginStreamTests {
    static MethodInfo receive=typeof(Player).GetMethod("ReceiveLoginFrames",BindingFlags.NonPublic|BindingFlags.Instance);
    static void Require(bool v,string msg){if(!v)throw new Exception(msg);}
    static byte[] Packet(int size, ushort type) {
        var b=new byte[size];b[0]=(byte)size;b[1]=(byte)(size>>8);b[2]=(byte)type;b[3]=(byte)(type>>8);
        for(int i=4;i<size;i++)b[i]=(byte)(i*13);
        return b;
    }
    static byte[] Encrypt(byte[] data) {
        var a=(byte[])data.Clone();var mask=new byte[a.Length];new LoginCipher().Encrypt(mask,mask.Length);
        for(int i=0;i<a.Length;i++){int v=a[i]^mask[i];a[i]=(byte)((v>>4)|(v<<4));}
        return a;
    }
    static byte[] Slice(byte[] b,int offset,int length){var a=new byte[length];Buffer.BlockCopy(b,offset,a,0,length);return a;}
    static bool Feed(Player p,byte[] bytes,Func<byte[],bool> callback){
        return (bool)receive.Invoke(p,new object[]{bytes,callback});
    }
    static int Main(){
        try{
            byte[] packet=Packet(276,1060);
            byte[] wire=Encrypt(packet);
            int splits=0;
            for(int cut=0;cut<=wire.Length;cut++){
                using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                    var p=new Player(socket);int calls=0;
                    Func<byte[],bool> callback=frame=>{Require(frame.SequenceEqual(packet),"frame content");calls++;return true;};
                    Require(Feed(p,Slice(wire,0,cut),callback),"first segment");
                    Require(calls==(cut==wire.Length?1:0),"premature dispatch");
                    Require(Feed(p,Slice(wire,cut,wire.Length-cut),callback),"second segment");
                    Require(calls==1,"exactly one dispatch");splits++;
                }
            }
            Console.WriteLine("ALL_SPLITS PASS "+splits);
            using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                var p=new Player(socket);var other=Packet(148,1086);var merged=Encrypt(packet.Concat(other).ToArray());var received=new List<byte[]>();
                Require(Feed(p,merged,frame=>{received.Add((byte[])frame.Clone());return true;}),"coalesced");
                Require(received.Count==2&&received[0].SequenceEqual(packet)&&received[1].SequenceEqual(other),"coalesced frames");
                Console.WriteLine("COALESCED PASS");
            }
            using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                var p=new Player(socket);int calls=0;var encrypted=Encrypt(packet);
                for(int i=0;i<encrypted.Length;i++)Require(Feed(p,Slice(encrypted,i,1),f=>{Require(f.SequenceEqual(packet),"one byte content");calls++;return true;}),"single byte");
                Require(calls==1,"one-byte dispatch");Console.WriteLine("BYTEWISE PASS");
            }
            foreach(int invalid in new[]{0,3,513,65535}){
                using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                    var p=new Player(socket);var bad=new byte[]{(byte)invalid,(byte)(invalid>>8),0,0};int calls=0;
                    Require(!Feed(p,Encrypt(bad),f=>{calls++;return true;}),"bad length accepted");
                    Require(!Feed(p,Encrypt(packet),f=>{calls++;return true;}),"closed state reopened");
                    Require(calls==0,"bad dispatch");
                }
            }
            Console.WriteLine("INVALID_LENGTHS PASS 4");
            using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                var p=new Player(socket);int calls=0;
                Require(!Feed(p,Encrypt(packet.Concat(packet).ToArray()),f=>{calls++;return false;}),"dispatch stop not honored");
                Require(calls==1,"dispatch after close");Console.WriteLine("DISPATCH_STOP PASS");
            }
            var close=typeof(Player).GetMethod("CloseLoginState",BindingFlags.NonPublic|BindingFlags.Instance);
            var flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var pending=typeof(Player).GetField("pendingLoginFrame",flags);
            var count=typeof(Player).GetField("pendingLoginBytes",flags);
            var account=typeof(Player).GetField("NativeAccountId",flags);
            var session=typeof(Player).GetField("NativeSession",flags);
            var closed=typeof(Player).GetField("receiveClosed",flags);
            Require(close!=null&&pending!=null&&count!=null&&account!=null&&session!=null&&closed!=null,"cleanup contract");
            Action<Player> assertClosed=p=>{
                Require((bool)closed.GetValue(p)&& (int)count.GetValue(p)==0,"terminal state");
                Require(((byte[])pending.GetValue(p)).All(b=>b==0),"pending buffer cleared");
                Require((uint)account.GetValue(p)==0&&session.GetValue(p)==null,"native references cleared");
            };
            foreach(bool explicitDisconnect in new[]{false,true}){
                using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                    var p=new Player(socket);int calls=0;account.SetValue(p,42u);
                    Require(Feed(p,Slice(wire,0,9),f=>{calls++;return true;}),"partial frame");
                    Require((int)count.GetValue(p)==9,"pending bytes populated");
                    if(explicitDisconnect)p.Disconnect();else close.Invoke(p,null);
                    close.Invoke(p,null);assertClosed(p);
                    var late=Slice(wire,9,wire.Length-9);
                    Require(!Feed(p,late,f=>{calls++;return true;})&&calls==0&&late.All(b=>b==0),"late chunk rejected and cleared");
                }
            }
            using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                var p=new Player(socket);int calls=0;byte[] captured=null;
                var merged=Encrypt(packet.Concat(packet).ToArray());
                Require(!Feed(p,merged,f=>{calls++;captured=f;close.Invoke(p,null);return true;}),"reentrant close");
                Require(calls==1&&captured.All(b=>b==0)&&merged.All(b=>b==0),"dispatch and chunk cleanup");
                assertClosed(p);
            }
            using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                var p=new Player(socket);var bytes=Encrypt(packet);bool threw=false;
                try{Feed(p,bytes,f=>{throw new InvalidOperationException("fixture");});}
                catch(TargetInvocationException ex){threw=ex.InnerException is InvalidOperationException;}
                Require(threw&&bytes.All(b=>b==0),"exception cleanup");assertClosed(p);
            }
            using(var socket=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                var p=new Player(socket);int calls=0;
                Require(Feed(p,Encrypt(packet),f=>{calls++;return true;})&&calls==1,"fresh reconnect receives");
            }
            Console.WriteLine("TERMINAL_RECEIVE_REGRESSIONS PASS");
            Console.WriteLine("LOGIN_STREAM_TESTS PASS");return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}