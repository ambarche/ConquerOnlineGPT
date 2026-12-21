using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct FriendPacket
    {
        public uint FriendId;
        public FriendAction Action;
        public byte OnlineFlag;
        public ushort Unknown10;
        public uint Unknown12;
        public uint Unknown16;
        private fixed sbyte _name[16];
        public uint Unknown36;

        public string Name
        {
            get
            {
                fixed (sbyte* ptr = _name)
                {
                    return new string(ptr).TrimEnd('\0');
                }
            }
            set
            {
                fixed (sbyte* ptr = _name)
                {
                    Native.memset(ptr, 0, 16);
                    value.CopyTo(ptr);
                }
            }
        }

        public static FriendPacket Create(FriendAction action, uint friendId, string name)
        {
            return Create(action, friendId, name, false);
        }

        public static FriendPacket Create(FriendAction action, uint friendId, string name, bool online)
        {
            if (!(friendId != 0 && action != 0)) return null;
            var packet = new FriendPacket();

            packet.FriendId = friendId;
            packet.Action = action;
            packet.OnlineFlag = (byte) (online ? 1 : 0);
            packet.Name = name;

            return packet;
        }

        public static implicit operator FriendPacket(byte* ptr)
        {
            var packet = new FriendPacket();
            packet.FriendId = *((uint*) (ptr + 4));
            packet.Action = *((FriendAction*) (ptr + 8));
            packet.OnlineFlag = *(ptr + 9);
            packet.Unknown10 = *((ushort*) (ptr + 10));
            packet.Unknown12 = *((uint*) (ptr + 12));
            packet.Unknown16 = *((uint*) (ptr + 16));
            packet.Name = new string((sbyte*) (ptr + 20), 0, 16, Encoding.Default);
            packet.Unknown36 = *((uint*) (ptr + 36));
            return packet;
        }

        public static implicit operator byte[](FriendPacket packet)
        {
            var buffer = new byte[40 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1019);
                *((uint*) (ptr + 4)) = packet.FriendId;
                *((FriendAction*) (ptr + 8)) = packet.Action;
                *(ptr + 9) = packet.OnlineFlag;
                *((ushort*) (ptr + 10)) = packet.Unknown10;
                *((uint*) (ptr + 12)) = packet.Unknown12;
                *((uint*) (ptr + 16)) = packet.Unknown16;
                Native.memcpy(ptr + 20, packet._name, 16);
                *((uint*) (ptr + 36)) = packet.Unknown36;
            }
            return buffer;
        }
    }
}
