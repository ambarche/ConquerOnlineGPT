using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct StringPacket
    {
        private uint _data;
        public StringAction Action;
        public NetStringPacker Strings;

        #region Data

        public uint Data
        {
            get { return _data; }
            set { _data = value; }
        }

        public uint TargetId
        {
            get { return Data; }
            set { Data = value; }
        }

        public ushort PositionX
        {
            get { return (ushort)Data; }
            set { Data = (uint)((PositionY << 16) | value); }
        }

        public ushort PositionY
        {
            get { return (ushort)(Data >> 16); }
            set { Data = (uint)((value << 16) | PositionX); }
        }

        #endregion

        public static StringPacket Create()
        {
            var packet = new StringPacket();
            packet.Strings = new NetStringPacker();
            return packet;
        }

        public static StringPacket Create(StringAction action, uint userId)
        {
            var packet = new StringPacket();
            if (userId == 0) return packet;

            packet.Data = userId;
            packet.Action = action;
            packet.Strings = new NetStringPacker();
            return packet;
        }

        public static StringPacket Create(StringAction action, string name)
        {
            return Create(action, name, 0);
        }

        public static StringPacket Create(StringAction action, string name, uint data)
        {
            var packet = new StringPacket();
            packet.Action = action;
            packet.Data = data;
            packet.Strings = new NetStringPacker();
            packet.Strings.AddString(name);
            return packet;
        }

        public static StringPacket Create(StringAction action, string name, ushort posX, ushort posY)
        {
            var packet = new StringPacket();
            packet.Action = action;
            packet.PositionX = posX;
            packet.PositionY = posY;
            packet.Strings = new NetStringPacker();
            packet.Strings.AddString(name);
            return packet;
        }

        public static StringPacket CreateHead(StringAction action, uint data)
        {
            var packet = new StringPacket();
            if (action == StringAction.None) return packet;

            packet.Action = action;
            packet.Data = data;
            packet.Strings = new NetStringPacker();

            return packet;
        }

        public bool AppendString(string str, uint data)
        {
            if (string.IsNullOrEmpty(str)) return false;

            Data = data;
            Strings.AddString(str);

            return true;
        }

        // Native 5987 MsgName: constructor 0x7A6FE9, string list +13.
        // Restrict this adapter to the confirmed read-only QueryMate action.
        internal static bool TryDecodeNativeMate(byte[] frame, out uint target)
        {
            target = 0;
            if (frame == null || frame.Length < 23 || frame.Length > 1024 ||
                System.BitConverter.ToUInt16(frame, 0) + 8 != frame.Length ||
                System.BitConverter.ToUInt16(frame, 2) != 1015 ||
                frame[12] != (byte)StringAction.QueryMate) return false;
            int end = frame.Length - 8;
            int count = frame[13], pos = 14;
            if (count > 1) return false;
            if (count == 1)
            {
                if (pos >= end || frame[pos++] != 0) return false;
            }
            // Native fixed no-string form uses body 15; packed form uses
            // 15 + packed-list size, including two reserved trailing bytes.
            if (end != pos + 2 && !(count == 0 && end == 15)) return false;
            for (; pos < end; pos++) if (frame[pos] != 0) return false;
            target = System.BitConverter.ToUInt32(frame, 8);
            return target != 0;
        }

        // The whisper window asks for a player by name: action 26 at 12, string list at 13 (the constructor above).
        internal static bool TryDecodeNativeWhisper(byte[] frame, out string name)
        {
            name = null;
            if (frame == null || frame.Length < 24 || frame.Length > 1024 ||
                System.BitConverter.ToUInt16(frame, 0) + 8 != frame.Length ||
                System.BitConverter.ToUInt16(frame, 2) != 1015 ||
                frame[12] != (byte)StringAction.WhisperWindowInfo || frame[13] == 0) return false;
            int length = frame[14];
            if (length == 0 || length > 16 || 15 + length > frame.Length - 8) return false;
            name = System.Text.Encoding.Default.GetString(frame, 15, length).TrimEnd('\0');
            return name.Length != 0;
        }

        // The fields of the original answer; the original left battle power, guild, clan and nobility open, their places are those of Canyon and zf5517.
        internal static string WhisperDetails(uint uid, uint level, int battlePower, string guild, string clan, string spouse, uint nobility, uint mesh)
        {
            // Chat.dll strips the prefix and leaves a bare # blank. The two labels are Guild and Family.
            // 5987 looks up rank * 10 + gender in peerage.ini (Canyon Character.Gender).
            uint gender = mesh % 10000 / 1000;
            return string.Join(" ", uid, level, battlePower, "#" + (string.IsNullOrEmpty(guild) ? "None" : guild),
                "#" + (string.IsNullOrEmpty(clan) ? "None" : clan),
                string.IsNullOrEmpty(spouse) ? "None" : spouse, nobility, gender);
        }

        // The 5987 client reads a tick at 4 and everything else 4 bytes later (0x7A7281).
        internal static byte[] EncodeNative(byte[] legacy, uint tick)
        {
            if (legacy == null || legacy.Length < 19 || System.BitConverter.ToUInt16(legacy, 0) + 8 != legacy.Length ||
                System.BitConverter.ToUInt16(legacy, 2) != 1015) return null;
            var frame = new byte[legacy.Length + 4];
            System.Buffer.BlockCopy(System.BitConverter.GetBytes((ushort)(frame.Length - 8)), 0, frame, 0, 2);
            System.Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(tick), 0, frame, 4, 4);
            System.Buffer.BlockCopy(legacy, 4, frame, 8, legacy.Length - 12);
            return frame;
        }

        public static implicit operator StringPacket(byte* ptr)
        {
            var packet = new StringPacket();
            packet.Data = *((uint*)(ptr + 4));
            packet.Action = *((StringAction*)(ptr + 8));
            packet.Strings = new NetStringPacker(ptr + 9);
            return packet;
        }

        public static implicit operator byte[](StringPacket packet)
        {
            var buffer = new byte[9 + 2 + packet.Strings.Length + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1015);
                *((uint*)(ptr + 4)) = packet.Data;
                *((StringAction*)(ptr + 8)) = packet.Action;
                PacketBuilder.AppendNetStringPacker(ptr + 9, packet.Strings);
            }
            return buffer;
        }
    }
}
