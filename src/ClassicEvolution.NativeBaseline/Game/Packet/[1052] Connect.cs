using System.Text;
using Albetros.Core;

namespace Albetros.Game.Packet
{
    public unsafe struct ConnectPacket
    {
        public uint AccountId;
        public uint Data;
        private fixed sbyte _info[16];

        public string Info
        {
            get
            {
                fixed (sbyte* ptr = _info)
                {
                    return new string(ptr, 0, 16, Encoding.Default).TrimEnd('\0');
                }
            }
            set
            {
                fixed (sbyte* ptr = _info)
                {
                    Native.memset(ptr, 0, 16);
                    value.CopyTo(ptr);
                }
            }
        }

        public static implicit operator ConnectPacket(byte* ptr)
        {
            ConnectPacket packet = new ConnectPacket();
            packet.AccountId = *((uint*) (ptr + 4));
            packet.Data = *((uint*) (ptr + 8));
            Native.memcpy(packet._info, ptr + 12, 16);
            return packet;
        }
    }
}
