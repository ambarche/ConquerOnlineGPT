namespace Albetros.Game.Packet
{
    public unsafe struct MapInfoPacket
    {
        public uint MapId;
        public uint DocId;
        public ulong Flags;

        public static MapInfoPacket Create(uint mapId, uint docId, ulong flags)
        {
            var packet = new MapInfoPacket();
            packet.MapId = mapId;
            packet.DocId = docId;
            packet.Flags = flags;
            return packet;
        }

        public static implicit operator byte[](MapInfoPacket packet)
        {
            var buffer = new byte[20 + 8];
            fixed (byte* ptr=buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1110);
                *((uint*) (ptr + 4)) = packet.MapId;
                *((uint*) (ptr + 8)) = packet.DocId;
                *((ulong*) (ptr + 12)) = packet.Flags;
            }
            return buffer;
        }
    }
}
