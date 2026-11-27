using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Albetros.Encryption;

internal static class AlbetrosGameHandoff
{
    static void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
    static byte[] ReadExact(Stream s,int n){
        Check(n>=0&&n<=4096,"Invalid read length");
        var b=new byte[n];for(int i=0;i<n;){int k=s.Read(b,i,n-i);if(k==0)throw new EndOfStreamException();i+=k;}return b;
    }
    static byte[] ReadField(BinaryReader r,int max){
        int n=r.ReadInt32();Check(n>=0&&n<=max,"Invalid exchange field length");
        byte[] b=r.ReadBytes(n);Check(b.Length==n,"Truncated exchange field");return b;
    }
    static string Hex(byte[] b){
        string s=Encoding.ASCII.GetString(b);
        Check(s.Length>0,"Empty DH field");foreach(char c in s)Check(Uri.IsHexDigit(c),"Invalid DH field");return s;
    }
    static void Put16(byte[] b,int p,ushort v){b[p]=(byte)v;b[p+1]=(byte)(v>>8);}
    static void Put32(byte[] b,int p,uint v){Buffer.BlockCopy(BitConverter.GetBytes(v),0,b,p,4);}
    internal static byte[] CreationFrame(string name,uint account){
        Check(account==10000042,"Only the provisioned disposable account is allowed");
        Check(name!=null&&name.Length>=3&&name.Length<=15,"Invalid test character name");
        foreach(char c in name)Check((c>='A'&&c<='Z')||(c>='a'&&c<='z')||(c>='0'&&c<='9'),"Invalid name character");
        // Candidate wire shape derived from the existing case 1001 decoder.
        byte[] packet=new byte[132];
        Put16(packet,0,124);Put16(packet,2,1001);
        Encoding.ASCII.GetBytes(name).CopyTo(packet,24);
        Put16(packet,72,1003);Put16(packet,74,10);Put32(packet,76,account);
        Encoding.ASCII.GetBytes("TQClient").CopyTo(packet,124);
        return packet;
    }
    internal static void TestCreationLayout(){
        var p=CreationFrame("LayoutProbe",10000042);
        Check(p.Length==132&&BitConverter.ToUInt16(p,0)==124&&BitConverter.ToUInt16(p,2)==1001&&p[4]==0,"Header");
        Check(Encoding.ASCII.GetString(p,24,16).TrimEnd('\0')=="LayoutProbe"&&BitConverter.ToUInt16(p,72)==1003&&BitConverter.ToUInt16(p,74)==10&&BitConverter.ToUInt32(p,76)==10000042,"Fields");
        Check(Encoding.ASCII.GetString(p,124,8)=="TQClient","Footer");
        bool rejected=false;try{CreationFrame("LayoutProbe",10000043);}catch(InvalidDataException){rejected=true;}Check(rejected,"Account guard");
        rejected=false;try{CreationFrame("abcdefghijklmnop",10000042);}catch(InvalidDataException){rejected=true;}Check(rejected,"Name guard");
        Console.WriteLine("CHARACTER_LAYOUT PASS");
    }
    static void EnterWorld(Stream stream,GameCryptography crypto,uint account){
        var request=WorldRequest(account,74);crypto.Encrypt(request);stream.Write(request,0,request.Length);
        bool mapReply=false,mapInfo=false,itemSetSent=false,itemAck=false;
        int staminaUpdates=0,frames=0;
        var clock=System.Diagnostics.Stopwatch.StartNew();
        long lastStamina=-1000;
        for(int i=0;i<256&&clock.ElapsedMilliseconds<20000;i++){
            var header=ReadExact(stream,4);crypto.Decrypt(header);
            int n=BitConverter.ToUInt16(header,0);ushort type=BitConverter.ToUInt16(header,2);
            Check(n>=4&&n<=2048,"Invalid world frame length");
            var frame=ReadExact(stream,n+4);crypto.Decrypt(frame);
            Check(Encoding.ASCII.GetString(frame,frame.Length-8,8)=="TQServer","Invalid world footer");
            frames++;
            if(type!=10017)Console.WriteLine("WORLD_FRAME type="+type+" size="+n);
            if(type==10010&&n>=37){
                ushort action=BitConverter.ToUInt16(frame,16);
                if(action==74){
                    Check(BitConverter.ToUInt32(frame,0)==1010&&BitConverter.ToUInt32(frame,4)==1010&&BitConverter.ToUInt16(frame,20)==89&&BitConverter.ToUInt16(frame,22)==38,"Unexpected map or coordinates");
                    mapReply=true;
                }
                if(action==75&&itemSetSent){Check(BitConverter.ToUInt32(frame,0)==account,"Item-set identity mismatch");itemAck=true;}
            }
            if(type==1110&&n>=20){Check(BitConverter.ToUInt32(frame,0)==1010,"Unexpected map info");mapInfo=true;}
            if(mapReply&&mapInfo&&!itemSetSent){
                Console.WriteLine("MAP_ENTRY_RESPONSE PASS; map=1010 x=89 y=38");
                request=WorldRequest(account,75);crypto.Encrypt(request);stream.Write(request,0,request.Length);itemSetSent=true;
            }
            // The old chat marker can be rate-limited. UpStam is scheduled by
            // GetItemSet after map insertion, FinishedLogin and DB online update.
            if(itemAck&&type==10017&&n>=32&&BitConverter.ToUInt32(frame,0)==account){
                uint count=BitConverter.ToUInt32(frame,4);
                if(count<=100&&12L+20L*count==n){
                    for(int k=0;k<(int)count;k++){
                        if(BitConverter.ToUInt32(frame,8+20*k)!=8)continue;
                        ulong value=BitConverter.ToUInt64(frame,12+20*k);
                        Check(value<=150,"Invalid stamina");
                        long now=clock.ElapsedMilliseconds;
                        if(now-lastStamina>=400){
                            staminaUpdates++;lastStamina=now;
                            Console.WriteLine("WORLD_STAMINA_UPDATE "+staminaUpdates+" value="+value);
                        }
                    }
                }
            }
            if(mapReply&&mapInfo&&itemAck&&staminaUpdates>=2){
                Console.WriteLine("WORLD_INITIALIZATION PASS; map, item-set and scheduled stamina verified; rendering NOT TESTED");return;
            }
        }
        Console.WriteLine("WORLD_INCOMPLETE map="+mapReply+" info="+mapInfo+" items="+itemAck+" stamina="+staminaUpdates+" frames="+frames);
        throw new InvalidDataException("World initialization completion not observed");
    }
    internal static void Accept(byte[] loginResponse){Accept(loginResponse,null,false);}
    internal static void Accept(byte[] loginResponse,string characterName,bool reconnect){Accept(loginResponse,characterName,reconnect,false);}
    static byte[] WorldRequest(uint account,ushort action){
        Check(account==10000042&&(action==74||action==75),"Unexpected world request");
        var packet=new byte[45];
        Put16(packet,0,37);Put16(packet,2,10010);Put32(packet,4,account);
        Put32(packet,16,unchecked((uint)Environment.TickCount));Put16(packet,20,action);
        Encoding.ASCII.GetBytes("TQClient").CopyTo(packet,37);
        return packet;
    }
    internal static void TestWorldLayout(){
        foreach(ushort action in new ushort[]{74,75}){
            var p=WorldRequest(10000042,action);
            Check(p.Length==45&&BitConverter.ToUInt16(p,0)==37&&BitConverter.ToUInt16(p,2)==10010&&BitConverter.ToUInt32(p,4)==10000042&&BitConverter.ToUInt16(p,20)==action&&Encoding.ASCII.GetString(p,37,8)=="TQClient","World layout");
        }
        bool rejected=false;try{WorldRequest(10000042,95);}catch(InvalidDataException){rejected=true;}Check(rejected,"Action guard");
        Console.WriteLine("WORLD_LAYOUT PASS");
    }
    internal static void Accept(byte[] loginResponse,string characterName,bool reconnect,bool world){
        Check(loginResponse.Length==54&&BitConverter.ToUInt16(loginResponse,2)==1055,"Invalid auth response");
        uint handoff=BitConverter.ToUInt32(loginResponse,4);
        uint account=BitConverter.ToUInt32(loginResponse,8);
        Check(handoff!=0&&account>=1000000&&BitConverter.ToUInt32(loginResponse,12)==5816&&Encoding.ASCII.GetString(loginResponse,20,16).TrimEnd('\0')=="127.0.0.1","Unexpected handoff endpoint");
        if(characterName!=null)Check(account==10000042,"Unexpected disposable account");
        using(var tcp=new TcpClient()){
            tcp.ReceiveTimeout=4000;tcp.SendTimeout=4000;tcp.NoDelay=true;tcp.Connect("127.0.0.1",5816);
            using(var stream=tcp.GetStream()){
                var crypto=new GameCryptography(Encoding.ASCII.GetBytes(Albetros.Core.Common.GameKey));
                try{
                    byte[] prefix=ReadExact(stream,15);crypto.Decrypt(prefix);
                    int declared=BitConverter.ToInt32(prefix,11);
                    Check(declared>=64&&declared<=1024,"Invalid server exchange length");
                    var body=ReadExact(stream,declared-4);crypto.Decrypt(body);
                    byte[] txIv,rxIv;string p,g,serverPublic;
                    using(var br=new BinaryReader(new MemoryStream(body))){
                        ReadField(br,64);
                        txIv=ReadField(br,8);rxIv=ReadField(br,8);
                        Check(txIv.Length==8&&rxIv.Length==8,"Invalid IV size");
                        p=Hex(ReadField(br,256));g=Hex(ReadField(br,16));serverPublic=Hex(ReadField(br,256));
                        Check(p.Length>=120&&p.Length<=128&&g=="05"&&serverPublic.Length<=p.Length,"Unexpected DH parameters");
                        Check(Encoding.ASCII.GetString(br.ReadBytes(8))=="TQServer"&&br.BaseStream.Position==br.BaseStream.Length,"Invalid server exchange footer");
                    }
                    Console.WriteLine("GAME_GREETING PASS");
                    var dh=new OpenSSL.DH(OpenSSL.BigNumber.FromHexString(p),OpenSSL.BigNumber.FromHexString(g));
                    dh.GenerateKeys();
                    byte[] pub=Encoding.ASCII.GetBytes(dh.PublicKey.ToHexString());
                    byte[] secret=dh.ComputeKey(OpenSSL.BigNumber.FromHexString(serverPublic));
                    Check(secret.Length>0,"DH secret missing");
                    using(var ms=new MemoryStream()){
                        using(var w=new BinaryWriter(ms)){
                            w.Write(new byte[7]);w.Write(4+4+12+4+pub.Length+8);
                            w.Write(12);w.Write(new byte[12]);w.Write(pub.Length);w.Write(pub);w.Write(Encoding.ASCII.GetBytes("TQClient"));
                            w.Flush();var keyPacket=ms.ToArray();crypto.Encrypt(keyPacket);stream.Write(keyPacket,0,keyPacket.Length);
                        }
                    }
                    crypto.SetKey(secret);crypto.SetIvs(rxIv,txIv);Array.Clear(secret,0,secret.Length);
                    // Legacy server processes the exchange and first game frame separately.
                    Thread.Sleep(200);
                    byte[] connect=new byte[36];Put16(connect,0,28);Put16(connect,2,1052);
                    Put32(connect,4,handoff);Put32(connect,8,account);
                    Encoding.ASCII.GetBytes("TQClient").CopyTo(connect,28);
                    crypto.Encrypt(connect);stream.Write(connect,0,connect.Length);Array.Clear(connect,0,connect.Length);
                    bool creationSent=false, entranceAccepted=false;
                    for(int i=0;i<32;i++){
                        var header=ReadExact(stream,4);crypto.Decrypt(header);
                        int n=BitConverter.ToUInt16(header,0);ushort type=BitConverter.ToUInt16(header,2);
                        Check(n>=4&&n<=2048,"Invalid game frame length");
                        var frame=ReadExact(stream,n+4);crypto.Decrypt(frame);
                        Check(Encoding.ASCII.GetString(frame,frame.Length-8,8)=="TQServer","Invalid game footer");
                        Console.WriteLine("GAME_FRAME type="+type+" size="+n);
                        if(type==1004){
                            string text=Encoding.ASCII.GetString(frame);
                            if(text.Contains("NEW_ROLE")){
                                Check(!reconnect&&!creationSent,"Unexpected NEW_ROLE");
                                if(characterName==null){
                                    Console.WriteLine("GAME_HANDOFF PASS; NEW_ROLE received; character creation NOT TESTED");
                                    return;
                                }
                                var create=CreationFrame(characterName,account);
                                crypto.Encrypt(create);stream.Write(create,0,create.Length);
                                creationSent=true;
                            }
                            if(text.Contains("ANSWER_OK")){
                                if(creationSent&&!reconnect){Console.WriteLine("CHARACTER_REGISTER PASS; database readback not yet verified");return;}
                                Check(reconnect&&characterName!=null,"Unexpected existing character; stop");
                                entranceAccepted=true;
                            }
                        }
                        if(type==1006&&reconnect&&entranceAccepted){
                            // frame contains bytes after the 4-byte header.
                            Check(n>=112&&BitConverter.ToUInt32(frame,0)==account,"Unexpected player identity");
                            Check(frame[65]==10,"Unexpected profession");
                            int nameLength=frame[107];
                            Check(frame[106]>=1&&nameLength>0&&108+nameLength<=n-4,"Invalid name field");
                            Check(Encoding.ASCII.GetString(frame,108,nameLength)==characterName,"Character name mismatch");
                            Console.WriteLine("CHARACTER_RECONNECT PASS; player identity and name verified");
                            if(world)EnterWorld(stream,crypto,account);
                            return;
                        }
                    }
                    throw new InvalidDataException("Expected game response not received");
                }finally{crypto.Blowfish.Dispose();}
            }
        }
    }
}
