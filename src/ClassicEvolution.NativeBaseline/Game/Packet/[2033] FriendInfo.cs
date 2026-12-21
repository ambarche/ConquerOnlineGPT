using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct FriendInfoPacket
    {
        public uint FriendId;
        public uint Lookface;
        public byte Level;
        public byte Profession;
        public short Pk;
        public uint GuildId;
        private fixed sbyte _mate[16];
        public FriendInfoAction Action;

        public string Mate
        {
            get
            {
                fixed (sbyte* ptr = _mate)
                {
                    return new string(ptr).TrimEnd('\0');
                }
            }
            set
            {
                fixed (sbyte* ptr = _mate)
                {
                    Native.memset(ptr, 0, 16);
                    value.CopyTo(ptr);
                }
            }
        }

        public static FriendInfoPacket Create(FriendInfoAction action, uint friendId, uint lookface, byte level, byte profession, short pk, uint guildId, string mate)
        {
            if (string.IsNullOrEmpty(mate)) return null;
            var packet = new FriendInfoPacket();

            packet.FriendId = friendId;
            packet.Lookface = lookface;
            packet.Level = level;
            packet.Profession = profession;
            packet.Pk = pk;
            packet.GuildId = guildId;
            packet.Mate = mate;
            packet.Action = action;

            return packet;
        }

        public static implicit operator FriendInfoPacket(byte* ptr)
        {
            var packet = new FriendInfoPacket();
            packet.FriendId = *((uint*)(ptr + 4));
            packet.Lookface = *((uint*)(ptr + 8));
            packet.Level = *(ptr + 12);
            packet.Profession = *(ptr + 13);
            packet.Pk = *((short*)(ptr + 14));
            packet.GuildId = *((uint*)(ptr + 16));
            Native.memcpy(packet._mate, ptr + 27, 16);
            packet.Action = *((FriendInfoAction*)(ptr + 43));
            return packet;
        }

        public static implicit operator byte[](FriendInfoPacket packet)
        {
            var buffer = new byte[40];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2033);
                *((uint*)(ptr + 4)) = packet.FriendId;
                *((uint*)(ptr + 8)) = packet.Lookface;
                *(ptr + 12) = packet.Level;
                *(ptr + 13) = packet.Profession;
                *((short*)(ptr + 14)) = packet.Pk;
                *((uint*)(ptr + 16)) = packet.GuildId;
                Native.memcpy(ptr + 27, packet._mate, 16);
                *((FriendInfoAction*)(ptr + 43)) = packet.Action;
            }
            return buffer;
        }
    }
}
