using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    /// <summary>
    /// Used with dialog 489
    /// </summary>
    public unsafe struct NameChangePacket
    {
        public NameChangeAction Action;
        public ushort EditCount;
        public ushort EditAllowed;
        private fixed sbyte _name[16];

        public string Name
        {
            get { fixed (sbyte* ptr = _name) return new string(ptr, 0, 16, Encoding.Default).TrimEnd('\0'); }
            set
            {
                fixed (sbyte* ptr = _name)
                {
                    Native.memset(ptr, 0, 16);
                    value.CopyTo(ptr);
                }
            }
        }

        public static implicit operator NameChangePacket(byte* ptr)
        {
            var packet = new NameChangePacket();
            packet.Action = *((NameChangeAction*)(ptr + 4));
            packet.EditCount = *((ushort*)(ptr + 6));
            packet.EditAllowed = *((ushort*)(ptr + 8));
            Native.memcpy(packet._name, ptr + 10, 16);
            return packet;
        }

        public static implicit operator byte[](NameChangePacket packet)
        {
            var buffer = new byte[26 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2080);
                *((NameChangeAction*)(ptr + 4)) = packet.Action;
                *((ushort*)(ptr + 6)) = packet.EditCount;
                *((ushort*)(ptr + 8)) = packet.EditAllowed;
                packet.Name.CopyTo(ptr + 10);
            }
            return buffer;
        }
    }
}
