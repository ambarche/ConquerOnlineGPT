using System;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using Albetros.Encryption;

internal static class LoginAdapterProbe
{
    static void srand(uint seed){msvcrt.msvcrt.srand((int)seed); }
    static int rand(){return msvcrt.msvcrt.rand();}
    static byte[] ReadExact(Stream stream, int size) {
        var buffer=new byte[size]; int offset=0;
        while(offset<size){int n=stream.Read(buffer,offset,size-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
        return buffer;
    }
    // Invert the existing local server transform using its zero-input mask.
    // Separate cipher instances maintain independent send/receive counters.
    static void ClientTransform(LoginCipher serverTransform, byte[] data) {
        var mask=new byte[data.Length]; serverTransform.Encrypt(mask,mask.Length);
        for(int i=0;i<data.Length;i++){int v=data[i]^mask[i];data[i]=(byte)((v>>4)|(v<<4));}
    }
    static void Put16(byte[] b,int p,ushort n){b[p]=(byte)n;b[p+1]=(byte)(n>>8);}
    static void Require(bool b,string error){if(!b)throw new InvalidDataException(error);}
    public static int Main(){
        try {
            string account="probe"+Guid.NewGuid().ToString("N").Substring(0,10);
            byte[] password=Encoding.ASCII.GetBytes("test");
            using(var tcp=new TcpClient()){
                tcp.ReceiveTimeout=4000;tcp.SendTimeout=4000;tcp.NoDelay=true;tcp.Connect("127.0.0.1",9959);
                using(var stream=tcp.GetStream()){
                    var receive=new LoginCipher();var send=new LoginCipher();
                    byte[] seed=ReadExact(stream,8);ClientTransform(receive,seed);
                    Require(BitConverter.ToUInt16(seed,0)==8&&BitConverter.ToUInt16(seed,2)==1059,"Seed header mismatch");
                    Console.WriteLine("SEED_DECODE PASS type=1059 size=8");
                    srand(BitConverter.ToUInt32(seed,4));var key=new byte[16];for(int i=0;i<16;i++)key[i]=(byte)rand();
                    var codec=new ConquerPasswordCryptographer(account);
                    var encoded=codec.Encrypt((byte[])password.Clone(),password.Length);
                    var block=new byte[16];Buffer.BlockCopy(encoded,0,block,0,encoded.Length);
                    var rc5=new RC5(key);var cipher=rc5.Encrypt(block);
                    var recovered=codec.Decrypt(rc5.Decrypt((byte[])cipher.Clone()),16);
                    Require(Encoding.ASCII.GetString(recovered).TrimEnd('\0')=="test","Password roundtrip mismatch");
                    var request=new byte[276];Put16(request,0,276);Put16(request,2,1060);
                    Encoding.ASCII.GetBytes(account).CopyTo(request,4);cipher.CopyTo(request,132);
                    ClientTransform(send,request);
                    var verify=(byte[])request.Clone();new LoginCipher().Decrypt(verify,verify.Length);
                    Require(BitConverter.ToUInt16(verify,0)==276&&BitConverter.ToUInt16(verify,2)==1060,"Request inverse mismatch");
                    Console.WriteLine("AUTH_ENCODE PASS type=1060 size=276 synthetic account");
                    stream.Write(request,0,request.Length);
                    // Read only the defined header and result; never log the undocumented tail.
                    byte[] response=ReadExact(stream,12);ClientTransform(receive,response);
                    Require(BitConverter.ToUInt16(response,0)==54&&BitConverter.ToUInt16(response,2)==1055,"Response header mismatch");
                    Require(BitConverter.ToUInt32(response,8)==57,"Expected unknown-account rejection");
                    Console.WriteLine("AUTH_REJECT PASS type=1055 unknown-account=57");
                    Array.Clear(request,0,request.Length);Array.Clear(verify,0,verify.Length);
                    Array.Clear(key,0,key.Length);Array.Clear(password,0,password.Length);
                    return 0;
                }
            }
        }catch(Exception e){Console.WriteLine("FAIL "+e.GetType().Name+": "+e.Message);return 1;}
    }
}

