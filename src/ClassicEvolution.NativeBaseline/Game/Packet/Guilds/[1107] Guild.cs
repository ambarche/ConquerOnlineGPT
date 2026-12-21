using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct GuildPacket
    {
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
