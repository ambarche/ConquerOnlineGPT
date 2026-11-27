using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using Albetros.Encryption;

internal static class LoginAdapterProbe
{
    static byte[] ReadExact(Stream stream, int size) {
        var buffer = new byte[size];
        for (int offset=0; offset<size;) {
            int n=stream.Read(buffer,offset,size-offset);
            if(n==0) throw new EndOfStreamException();
            offset+=n;
        }
        return buffer;
    }
    static void Transform(LoginCipher cipher, byte[] data) {
        var mask=new byte[data.Length];
        cipher.Encrypt(mask,mask.Length);
        for(int i=0;i<data.Length;i++){int v=data[i]^mask[i];data[i]=(byte)((v>>4)|(v<<4));}
    }
    static void Put16(byte[] b,int p,ushort n){b[p]=(byte)n;b[p+1]=(byte)(n>>8);}
    static void Require(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
    static bool IsLetter(char c){return (c>='a'&&c<='z')||(c>='A'&&c<='Z');}
    static byte[] ReadPassword(){
        var b=new byte[16]; int n=0;
        try{
            while(true){
                var k=Console.ReadKey(true);
                if(k.Key==ConsoleKey.Enter)break;
                if(k.Key==ConsoleKey.Escape)throw new OperationCanceledException();
                if(k.Key==ConsoleKey.Backspace){if(n>0)b[--n]=0;continue;}
                if(!IsLetter(k.KeyChar)||n==16)throw new InvalidDataException("Use the provisioned alphabetic test password (maximum 16 characters).");
                b[n++]=(byte)k.KeyChar;
            }
            Console.WriteLine();
            Require(n>0,"Password required.");
            var result=new byte[n];Buffer.BlockCopy(b,0,result,0,n);return result;
        }finally{Array.Clear(b,0,b.Length);}
    }
    static int Main(string[] args){
        if(args.Length==1&&args[0]=="--character-layout-test"){AlbetrosGameHandoff.TestCreationLayout();return 0;}
        if(args.Length==1&&args[0]=="--world-layout-test"){AlbetrosGameHandoff.TestWorldLayout();return 0;}
        bool regression=args.Length==1&&args[0]=="--session-regression";
        bool world=regression||(args.Length==1&&args[0]=="--world");
        int cycles=regression?3:1;
        bool character=args.Length==1&&args[0]=="--character";
        bool game=world||character||(args.Length==1&&args[0]=="--player-game"); bool interactive=game||(args.Length==1&&args[0]=="--player");
        string characterName=null;
        byte[] password=null,key=null,request=null,plain=null,encoded=null,block=null,reply=null;
        string result="NOT_TESTED";
        int exit=1;
        try{
            Require(args.Length==0||interactive,"Unsupported arguments.");
            string account;
            if(interactive){
                Console.Title="Albetros - Player Login Test";
                Console.Write("Account: ");account=Console.ReadLine()??"";
                Require(account.Length>0&&account.Length<=16,"Account length invalid.");
                foreach(char c in account)Require(IsLetter(c)||(c>='0'&&c<='9'),"Account must be ASCII alphanumeric.");
                Console.Write("Password (hidden): ");password=ReadPassword();
            }else{
                account="probe"+Guid.NewGuid().ToString("N").Substring(0,10);
                password=Encoding.ASCII.GetBytes("test");
            }
            if(character||world){
                string live=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\Runtime-Local\Albetros.Game\bin\Debug\Albetros.Game.exe"));
                using(var sha=System.Security.Cryptography.SHA256.Create())
                using(var f=File.OpenRead(live))
                    Require(BitConverter.ToString(sha.ComputeHash(f)).Replace("-","")==(regression?"66487F5DA8D9E5200D5AC431B5468B911D88F5D242AF6FFDF6E0B0BEBD9A5AD3":"B852F2E2B717CE116245A0272659CCCB25171F2EC277CD4D27DC58FFE7CC783A"),"Expected Game EXE is not active on disk.");
                var processes=System.Diagnostics.Process.GetProcessesByName("Albetros.Game");
                Require(processes.Length==1&&String.Equals(processes[0].MainModule.FileName,live,StringComparison.OrdinalIgnoreCase),"Unexpected running Game process");
                if(world){characterName="test1";}
                else{
                    Console.Write("New disposable character name: ");characterName=Console.ReadLine();
                    AlbetrosGameHandoff.CreationFrame(characterName,10000042);
                    Console.WriteLine("Create one persistent test character on the disposable account? Type YES:");
                    Require(Console.ReadLine()=="YES","Cancelled");
                }
            }
            for(int attempt=0;attempt<(character?2:cycles);attempt++){
            if(regression)Console.WriteLine("SESSION_CYCLE "+(attempt+1)+"/"+cycles);
            using(var tcp=new TcpClient()){
                tcp.ReceiveTimeout=4000;tcp.SendTimeout=4000;tcp.NoDelay=true;
                tcp.Connect("127.0.0.1",9959);
                using(var stream=tcp.GetStream()){
                    var rx=new LoginCipher();var tx=new LoginCipher();
                    var seed=ReadExact(stream,8);Transform(rx,seed);
                    Require(BitConverter.ToUInt16(seed,0)==8&&BitConverter.ToUInt16(seed,2)==1059,"Invalid seed.");
                    Console.WriteLine("SEED_DECODE PASS");
                    msvcrt.msvcrt.srand((int)BitConverter.ToUInt32(seed,4));key=new byte[16];
                    for(int i=0;i<16;i++)key[i]=(byte)msvcrt.msvcrt.rand();
                    var codec=new ConquerPasswordCryptographer(account);
                    encoded=codec.Encrypt((byte[])password.Clone(),password.Length);
                    block=new byte[16];Buffer.BlockCopy(encoded,0,block,0,encoded.Length);
                    var rc5=new RC5(key);var cipher=rc5.Encrypt(block);
                    plain=codec.Decrypt(rc5.Decrypt((byte[])cipher.Clone()),16);
                    Require(Encoding.ASCII.GetString(plain).TrimEnd('\0')==Encoding.ASCII.GetString(password),"Legacy password roundtrip failed; no request sent.");
                    request=new byte[276];Put16(request,0,276);Put16(request,2,1060);
                    Encoding.ASCII.GetBytes(account).CopyTo(request,4);cipher.CopyTo(request,132);
                    Transform(tx,request);stream.Write(request,0,request.Length);
                    reply=ReadExact(stream,54);Transform(rx,reply);
                    Require(BitConverter.ToUInt16(reply,0)==54&&BitConverter.ToUInt16(reply,2)==1055,"Invalid response header.");
                    for(int i=36;i<54;i++)Require(reply[i]==0,"Response tail is not zero.");
                    Console.WriteLine("RESPONSE_LAYOUT PASS size=54 zero_tail=18");
                    uint status=BitConverter.ToUInt32(reply,8);
                    if(!interactive){Require(status==57,"Expected nonexistent account rejection.");result="AUTH_REJECT PASS";exit=0;}
                    else{
                        uint port=BitConverter.ToUInt32(reply,12);
                        string ip=Encoding.ASCII.GetString(reply,20,16).TrimEnd('\0');
                        bool accepted=status>=1000000&&BitConverter.ToUInt32(reply,4)!=0&&port==5816&&ip=="127.0.0.1";
                        result=accepted?"PLAYER_LOGIN PASS; handoff received; world entry NOT TESTED":"PLAYER_LOGIN REJECTED";
                        if(world){
                            Require(accepted&&status==10000042,"Unexpected disposable account or rejected login");
                            AlbetrosGameHandoff.Accept(reply,characterName,true,true);
                            if(regression){
                                Console.WriteLine("SESSION_CYCLE "+(attempt+1)+" PASS");
                                result="SESSION_REGRESSION "+(attempt+1)+"/"+cycles+" PASS; rendering NOT TESTED";
                                exit=attempt+1==cycles?0:1;
                            }else{result="WORLD_INITIALIZATION PASS; rendering NOT TESTED";exit=0;}
                        }else if(character){
                            Require(accepted&&status==10000042,"Unexpected disposable account or rejected login");
                            AlbetrosGameHandoff.Accept(reply,characterName,attempt==1);
                            result=attempt==0?"CHARACTER_REGISTER PASS; reconnect pending":"CHARACTER_RECONNECT PASS; DB direct readback NOT TESTED";
                            exit=attempt==1?0:1;
                        }else{
                            if(accepted&&game){AlbetrosGameHandoff.Accept(reply);result="GAME_HANDOFF PASS";} exit=accepted?0:1;
                        }
                    }
                }
            }
            foreach(var b in new[]{key,request,plain,encoded,block,reply})if(b!=null)Array.Clear(b,0,b.Length);
            if((character&&attempt==0)||(regression&&attempt+1<cycles)){System.Threading.Thread.Sleep(1500);}
            }
        }catch(Exception e){exit=1;Console.WriteLine("Test stopped: "+e.GetType().Name);if(e is InvalidDataException)Console.WriteLine(e.Message);result="TEST_FAILED";}
        finally{
            foreach(var b in new[]{password,key,request,plain,encoded,block,reply})if(b!=null)Array.Clear(b,0,b.Length);
            Console.WriteLine(result);
            if(interactive){
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,regression?"session-regression-result.log":"player-login-result.log"),DateTime.UtcNow.ToString("o")+" "+result+Environment.NewLine);
                Console.WriteLine("Press Enter to close.");Console.ReadLine();
            }
        }
        return exit;
    }
}
