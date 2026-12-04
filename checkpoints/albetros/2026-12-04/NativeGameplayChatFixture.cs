using System;
using System.Collections.Generic;
using System.Text;
enum ChatType : uint { Talk=2000, Whisper=2001, System=2005, Ghost=2013, Entrance=2101, Register=2100, World=2021 }
class NetStringPacker {
 readonly string[] fields; public NetStringPacker(int n){fields=new string[n];}
 public void SetString(int i,string s){fields[i]=s;}
 public string GetString(int i){return fields[i];}
}
struct TalkPacket {
 public uint Color,Time; public ChatType Type; public NetStringPacker StringPacker;
         private static bool TryReadChatStrings(byte[] frame, int offset, int requiredCount, out byte[][] strings)
        {
            strings = null;
            if (frame == null || frame.Length < offset + 1 + requiredCount + 3 + 8 ||
                frame.Length > 1024 || System.BitConverter.ToUInt16(frame, 0) != frame.Length - 8 ||
                System.BitConverter.ToUInt16(frame, 2) != 1004 || frame[offset] != requiredCount)
                return false;
            int end = frame.Length - 8, pos = offset + 1;
            var values = new byte[requiredCount][];
            for (int i = 0; i < requiredCount; i++)
            {
                if (pos >= end) return false;
                int length = frame[pos++];
                if (length > end - pos || (i == 3 && length == 0)) return false;
                if ((i == 0 || i == 1 || i == 2 || i == 6) && length > 15) return false;
                for (int j = 0; j < length; j++) if (frame[pos + j] == 0) return false;
                values[i] = new byte[length];
                System.Buffer.BlockCopy(frame, pos, values[i], 0, length);
                pos += length;
            }
            if (end - pos != 3 || frame[pos] != 0 || frame[pos + 1] != 0 || frame[pos + 2] != 0)
                return false;
            strings = values;
            return true;
        }

        internal static bool TryDecodeNativeGameplayChat(byte[] frame, out TalkPacket packet)
        {
            packet = new TalkPacket();
            byte[][] strings;
            if (!TryReadChatStrings(frame, 28, 7, out strings)) return false;
            ChatType type = (ChatType)System.BitConverter.ToUInt16(frame, 12);
            // Only these existing gameplay routes have been selected for this compatibility slice.
            if (type != ChatType.Talk && type != ChatType.Whisper) return false;
            packet.Color = System.BitConverter.ToUInt32(frame, 8);
            packet.Type = type;
            packet.Time = System.BitConverter.ToUInt32(frame, 16);
            packet.StringPacker = new NetStringPacker(4);
            for (int i = 0; i < 4; i++)
                packet.StringPacker.SetString(i, System.Text.Encoding.Default.GetString(strings[i]));
            // Never trust the client to assign character identity or portrait fields.
            return true;
        }

        internal static bool IsNativeGameplayChatOutput(ChatType type)
        {
            return type == ChatType.Talk || type == ChatType.Whisper ||
                type == ChatType.System || type == ChatType.Ghost;
        }

        internal static byte[] EncodeNativeGameplayChat(byte[] legacy, uint tick, uint clock)
        {
            byte[][] strings;
            if (!TryReadChatStrings(legacy, 24, 4, out strings)) return null;
            ChatType type = (ChatType)System.BitConverter.ToUInt32(legacy, 8);
            if (!IsNativeGameplayChatOutput(type)) return null;
            int size = 28 + 1 + 7 + 3 + 8;
            foreach (var value in strings) size += value.Length;
            if (size > 1024) return null;
            var frame = new byte[size];
            System.Buffer.BlockCopy(System.BitConverter.GetBytes((ushort)(size - 8)), 0, frame, 0, 2);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes((ushort)1004), 0, frame, 2, 2);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(tick), 0, frame, 4, 4);
            System.Buffer.BlockCopy(legacy, 4, frame, 8, 4);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes((ushort)type), 0, frame, 12, 2);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(clock), 0, frame, 16, 4);
            // Unknown ancillary/portrait semantics are not mapped from unverified fields.
            // Zero is used for the ordinary text-only channels selected above.
            frame[28] = 7;
            int pos = 29;
            foreach (var value in strings)
            {
                frame[pos++] = (byte)value.Length;
                System.Buffer.BlockCopy(value, 0, frame, pos, value.Length);
                pos += value.Length;
            }
            // Remaining three empty strings, three padding bytes and footer are zero.
            // The existing transport owns the footer.
            return frame;
        }



}
class Fixture {
 static int checks;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
 static byte[] Build(int offset,ChatType type,params string[] values){
  var list=new List<byte>(new byte[offset]);list.Add((byte)values.Length);
  foreach(var s in values){var b=Encoding.ASCII.GetBytes(s);list.Add((byte)b.Length);list.AddRange(b);}
  list.AddRange(new byte[11]);var f=list.ToArray();Put(f,0,BitConverter.GetBytes((ushort)(f.Length-8)));Put(f,2,BitConverter.GetBytes((ushort)1004));
  Put(f,offset==28?8:4,BitConverter.GetBytes(0x00AABBCCu));
  if(offset==28){Put(f,12,BitConverter.GetBytes((ushort)type));Put(f,16,BitConverter.GetBytes(1234u));}
  else Put(f,8,BitConverter.GetBytes((uint)type));
  return f;
 }
 static void Put(byte[] f,int pos,byte[] value){Buffer.BlockCopy(value,0,f,pos,value.Length);}
 static byte[] Native(ChatType t,string words){return Build(28,t,"Synthetic","Target","",words,"","","");}
 static byte[] Legacy(ChatType t,string words){return Build(24,t,"Synthetic","Target","",words);}
 static bool Read(byte[] f){TalkPacket p;return TalkPacket.TryDecodeNativeGameplayChat(f,out p);}
 static byte[] Mutate(byte[] f,int i,byte value){var b=(byte[])f.Clone();b[i]=value;return b;}
 static void Main(){
  var input=Native(ChatType.Whisper,"hello");TalkPacket p;
  Check(TalkPacket.TryDecodeNativeGameplayChat(input,out p),"native whisper");
  Check(p.Type==ChatType.Whisper&&p.Color==0x00AABBCC&&p.Time==1234,"header");
  Check(p.StringPacker.GetString(0)=="Synthetic"&&p.StringPacker.GetString(1)=="Target"&&p.StringPacker.GetString(2)==""&&p.StringPacker.GetString(3)=="hello","string order");
  Check(Read(Native(ChatType.Talk,"/map 415 351 1002")),"map words");
  Check(!Read(Native(ChatType.System,"spoof")),"system input denied");
  Check(!Read(Native(ChatType.Entrance,"ANSWER_OK")),"entrance input denied");
  Check(!Read(Native(ChatType.World,"world")),"unqualified channel denied");
  Check(!Read(Legacy(ChatType.Talk,"hello")),"legacy offset not accepted");
  Check(!Read(null)&&!Read(new byte[12]),"null or short");
  Check(!Read(Mutate(input,28,6))&&!Read(Mutate(input,28,8)),"count mismatch");
  Check(!Read(Mutate(input,29,255)),"length overrun");
  Check(!Read(Mutate(input,30,0)),"embedded null");
  Check(!Read(Mutate(input,0,0)),"length mismatch");
  Check(!Read(Mutate(input,2,0)),"opcode mismatch");
  Check(!Read(Mutate(input,input.Length-9,1)),"padding mismatch");
  Check(!Read(Native(ChatType.Talk,"")),"empty words");
  Check(!Read(Build(28,ChatType.Whisper,new string('a',16),"Target","","hello","","","")),"oversize sender");
  Check(Read(Native(ChatType.Talk,new string('x',255))),"maximum word bytes");
  foreach(var type in new[]{ChatType.Talk,ChatType.Whisper,ChatType.System,ChatType.Ghost}){
   var legacy=Legacy(type,"hello");var output=TalkPacket.EncodeNativeGameplayChat(legacy,0x11223344,1234);
   Check(output!=null&&output.Length==legacy.Length+7,"output size "+type);
   Check(BitConverter.ToUInt16(output,0)==output.Length-8&&BitConverter.ToUInt16(output,2)==1004&&BitConverter.ToUInt32(output,4)==0x11223344&&BitConverter.ToUInt32(output,8)==0x00AABBCC&&BitConverter.ToUInt16(output,12)==(ushort)type&&BitConverter.ToUInt16(output,14)==0&&BitConverter.ToUInt32(output,16)==1234&&output[28]==7,"output header "+type);
   int pos=29;foreach(var expected in new[]{"Synthetic","Target","","hello","","",""}){int len=output[pos++];Check(Encoding.ASCII.GetString(output,pos,len)==expected,"output string "+type);pos+=len;}
   Check(output.Length-8-pos==3&&output[pos]==0&&output[pos+1]==0&&output[pos+2]==0,"output padding");
  }
  Check(TalkPacket.EncodeNativeGameplayChat(Legacy(ChatType.Entrance,"ANSWER_OK"),1,2)==null,"login not converted");
  Check(TalkPacket.EncodeNativeGameplayChat(Legacy(ChatType.Register,"ANSWER_OK"),1,2)==null,"creation not converted");
  Check(TalkPacket.EncodeNativeGameplayChat(input,1,2)==null,"native not reencoded");
  Check(TalkPacket.EncodeNativeGameplayChat(Mutate(Legacy(ChatType.Talk,"hello"),25,255),1,2)==null,"bad outbound rejected");
  Console.WriteLine("NATIVE_GAMEPLAY_CHAT_FIXTURE_PASS "+checks);
 }
}
