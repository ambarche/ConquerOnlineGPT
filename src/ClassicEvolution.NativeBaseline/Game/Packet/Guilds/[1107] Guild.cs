using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct GuildPacket
    {
        // 5987 Conquer 7BA231 builds a 284-byte notice. 7BA31B opens the
        // editor with its text and time. Canyon sends only the ID for a new ad.
        internal static byte[] NewRecruitNotice(byte[] request, uint guildId)
        {
            if (guildId == 0 || request.Length != 20 ||
                System.BitConverter.ToUInt16(request, 0) != 12 ||
                System.BitConverter.ToUInt16(request, 2) != 2227 ||
                System.BitConverter.ToUInt16(request, 4) != 2 ||
                System.BitConverter.ToUInt32(request, 8) != guildId) return null;
            var frame = new byte[284 + 8];
            System.BitConverter.GetBytes((ushort)284).CopyTo(frame, 0);
            System.BitConverter.GetBytes((ushort)2225).CopyTo(frame, 2);
            System.BitConverter.GetBytes(guildId).CopyTo(frame, 4);
            return frame;
        }

        public GuildAction Action;
        public uint Data;
        public int RequiredLevel;
        public int RequiredMetempsychosis;
        public int RequiredProfession;
        public NetStringPacker Strings;

        public static GuildPacket Create(GuildAction action, uint targetId, uint masterId)
        {
            var packet = new GuildPacket();
            if (action == GuildAction.None) return packet;

            packet.Action = action;
            packet.Data = targetId;
            packet.Strings = new NetStringPacker();

            return packet;
        }

        // The 5987 client (0x76F879 to 0x76FA11): action u16 @4, target @8, three numbers @12 and a list of strings @24 with 3 zeros behind it.
        internal static bool TryDecodeNative(byte[] frame, out GuildPacket packet)
        {
            packet = new GuildPacket { Strings = new NetStringPacker() };
            if (frame == null || frame.Length < 36 || frame.Length > 1024 || System.BitConverter.ToUInt16(frame, 0) + 8 != frame.Length ||
                System.BitConverter.ToUInt16(frame, 2) != 1107) return false;
            int end = frame.Length - 8, pos = 25;
            for (int i = 0; i < frame[24]; i++)
            {
                if (pos >= end || pos + 1 + frame[pos] > end) return false;
                string text = System.Text.Encoding.Default.GetString(frame, pos + 1, frame[pos]);
                if (text.IndexOf('\0') >= 0) return false;
                packet.Strings.AddString(text);
                pos += 1 + frame[pos];
            }
            if (end - pos != 3 || frame[pos] != 0 || frame[pos + 1] != 0 || frame[pos + 2] != 0) return false;
            packet.Action = (GuildAction)System.BitConverter.ToUInt16(frame, 4);
            // 5987 Member has two appointment commands with the same name and rank fields.
            if ((int)packet.Action == 34) packet.Action = GuildAction.PromoteMember;
            packet.Data = System.BitConverter.ToUInt32(frame, 8);
            packet.RequiredLevel = System.BitConverter.ToInt32(frame, 12);
            packet.RequiredMetempsychosis = System.BitConverter.ToInt32(frame, 16);
            packet.RequiredProfession = System.BitConverter.ToInt32(frame, 20);
            return true;
        }

        public static implicit operator GuildPacket(byte* ptr)
        {
            var packet = new GuildPacket();
            packet.Action = *((GuildAction*)(ptr + 4));
            packet.Data = *((uint*)(ptr + 8));
            packet.RequiredLevel = *((int*)(ptr + 12));
            packet.RequiredMetempsychosis = *((int*)(ptr + 16));
            packet.RequiredProfession = *((int*)(ptr + 20));
            packet.Strings = new NetStringPacker(ptr + 24);
            return packet;
        }

        public static implicit operator byte[](GuildPacket packet)
        {
            var buffer = new byte[28 + packet.Strings.Length + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1107);
                *((GuildAction*)(ptr + 4)) = packet.Action;
                *((uint*)(ptr + 8)) = packet.Data;
                *((int*)(ptr + 12)) = packet.RequiredLevel;
                *((int*)(ptr + 16)) = packet.RequiredMetempsychosis;
                *((int*)(ptr + 20)) = packet.RequiredProfession;
                PacketBuilder.AppendNetStringPacker(ptr + 24, packet.Strings);
            }
            return buffer;
        }
    }
}
