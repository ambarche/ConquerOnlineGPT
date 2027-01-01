using System.Drawing;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public struct TalkPacket
    {
        public uint Color;
        public ChatType Type;
        public uint Time;
        public uint HearerLookface;
        public uint SpeakerLookface;
        public NetStringPacker StringPacker;

        public int Size
        {
            get { return 24 + StringPacker.Length; }
        }

        public string Speaker
        {
            get
            {
                string value;
                return StringPacker.GetString(0, out value) ? value : null;
            }
            set { StringPacker.SetString(0, value); }
        }

        public string Hearer
        {
            get
            {
                string value;
                return StringPacker.GetString(1, out value) ? value : null;
            }
            set { StringPacker.SetString(1, value); }
        }

        public string Emotion
        {
            get
            {
                string value;
                return StringPacker.GetString(2, out value) ? value : null;
            }
            set { StringPacker.SetString(2, value); }
        }

        public string Words
        {
            get
            {
                string value;
                return StringPacker.GetString(3, out value) ? value : null;
            }
            set { StringPacker.SetString(3, value); }
        }

        public TalkPacket(string words)
            : this(ChatType.Talk, words)
        {
        }

        public TalkPacket(ChatType type, string words)
            : this("SYSTEM", "ALLUSERS", words, string.Empty, 0x00ffffffu, type)
        {
        }

        public TalkPacket(string speaker, string hearer, string words, string emotion, Color color, ChatType type)
            : this(speaker, hearer, words, emotion, (uint)color.ToArgb(), type)
        {
        }

        public TalkPacket(string speaker, string hearer, string words, string emotion, uint color, ChatType type)
        {
            StringPacker = new NetStringPacker(4);
            Color = color;
            Type = type;
            Time = 0; //Kernel.SysTimeGet();
            HearerLookface = SpeakerLookface = 0;
            StringPacker.SetString(0, speaker);
            StringPacker.SetString(1, hearer);
            StringPacker.SetString(2, emotion);
            StringPacker.SetString(3, words);
            StringPacker.SetString(4, string.Empty);
            StringPacker.SetString(5, string.Empty);
        }

        public void FormatWords(string format, params object[] args)
        {
            Words = string.Format(format, args);
        }

        public unsafe static implicit operator byte[](TalkPacket packet)
        {
            var buffer = new byte[24 + 3 + packet.StringPacker.Length + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1004);
                *((uint*) (ptr + 4)) = packet.Color;
                *((ChatType*) (ptr + 8)) = packet.Type;
                *((uint*) (ptr + 12)) = packet.Time;
                //if (packet.Type == ChatType.Private)
                //{
                //    GameClient client;
                //    if ((client = ServerDatabase.FindPlayerByName(packet.Speaker)) != null)
                //        packet.SpeakerLookface = client.Lookface;
                //    if ((client = ServerDatabase.FindPlayerByName(packet.Hearer)) != null)
                //        packet.HearerLookface = client.Lookface;
                //}
                *((uint*) (ptr + 16)) = packet.HearerLookface;
                *((uint*) (ptr + 20)) = packet.SpeakerLookface;
                PacketBuilder.AppendNetStringPacker(ptr + 24, packet.StringPacker);
            }
            return buffer;
        }

        // Native gameplay MsgTalk: pinned 5987 constructor/receiver uses a 28-byte
        // fixed header, seven length-prefixed strings, and three zero padding bytes.
        private static bool TryReadChatStrings(byte[] frame, int offset, int requiredCount, out byte[][] strings, bool allowEmpty = false)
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
                if (length > end - pos || (i == 3 && length == 0 && !allowEmpty)) return false;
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
            // The channels that the original routes. A dead player talks on Ghost, so /revive arrives there too.
            if (type != ChatType.Talk && type != ChatType.Whisper && type != ChatType.Ghost && type != ChatType.World &&
                type != ChatType.Team && type != ChatType.Guild && type != ChatType.Clan && type != ChatType.Friend &&
                type != ChatType.Service) return false;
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
            return legacy != null && legacy.Length >= 12 &&
                IsNativeGameplayChatOutput((ChatType)System.BitConverter.ToUInt32(legacy, 8)) ?
                EncodeNativeText(legacy, tick, clock) : null;
        }

        // One layout for every channel: the client reads the type at 12 (0x79D84C) before it looks at the
        // text, also for login (2101 NEW_ROLE, ANSWER_OK) and character creation (2100).
        internal static byte[] EncodeNativeText(byte[] legacy, uint tick, uint clock)
        {
            byte[][] strings;
            if (!TryReadChatStrings(legacy, 24, 4, out strings, legacy != null && legacy.Length >= 12 &&
                System.BitConverter.ToUInt32(legacy, 8) == (uint)ChatType.GuildWarFirst)) return null;
            ChatType type = (ChatType)System.BitConverter.ToUInt32(legacy, 8);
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
            // Albetros and Canyon put the hearer before the speaker. 5987 reads the speaker at +24 (0x79DA75).
            if (type == ChatType.Whisper)
                System.Buffer.BlockCopy(legacy, 16, frame, 20, 8);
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


        // Historical legacy-layout validator; not the native gameplay wire contract.
        internal static bool ValidNativeChatFrame(byte[] frame)
        {
            if (frame == null || frame.Length < 37 || frame.Length > 2048 ||
                System.BitConverter.ToUInt16(frame, 0) != frame.Length - 8 ||
                System.BitConverter.ToUInt16(frame, 2) != 1004) return false;
            int end = frame.Length - 8, pos = 25, count = frame[24];
            if (count < 4 || count > 16) return false;
            for (int i = 0; i < count; i++)
            {
                if (pos >= end) return false;
                int length = frame[pos++];
                if (length > end - pos || (i == 3 && length == 0)) return false;
                pos += length;
            }
            return true;
        }

        public unsafe static implicit operator TalkPacket(byte* ptr)
        {
            TalkPacket packet = new TalkPacket();
            packet.Color = *((uint*) (ptr + 4));
            packet.Type = *((ChatType*) (ptr + 8));
            packet.Time = *((uint*) (ptr + 12));
            packet.HearerLookface = *((uint*) (ptr + 16));
            packet.SpeakerLookface = *((uint*) (ptr + 20));
            packet.StringPacker = new NetStringPacker(ptr + 24);
            return packet;
        }
    }
}
