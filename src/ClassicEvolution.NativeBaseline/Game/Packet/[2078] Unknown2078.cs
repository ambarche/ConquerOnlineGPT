namespace Albetros.Game.Packet
{
    public unsafe struct Unknown2078Packet
    {
        // Read by the 5987 client at 0x7CCF61: the last login (seconds since 1970) at 4, a warning at 8, the place at 9.
        // It shows nothing for the time 0 (0x4222FD). With 0 at 9 it adds "Login Place: Different from this time", with 1 it shows only the time (0x4223E5).
        public uint Data;
        public bool NoPlace;

        public static Unknown2078Packet Create(uint data, bool noPlace = false)
        {
            var packet = new Unknown2078Packet();
            packet.Data = data;
            packet.NoPlace = noPlace;

            return packet;
        }

        public static implicit operator Unknown2078Packet(byte* ptr)
        {
            var packet = new Unknown2078Packet();
            packet.Data = *((uint*) (ptr + 4));
            return packet;
        }

        public static implicit operator byte[](Unknown2078Packet packet)
        {
            var buffer = new byte[264 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2078);
                *((uint*) (ptr + 4)) = packet.Data;
                *(ptr + 9) = (byte) (packet.NoPlace ? 1 : 0);
            }
            return buffer;
        }
    }
}
