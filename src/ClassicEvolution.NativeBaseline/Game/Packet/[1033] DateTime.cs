using System;

namespace Albetros.Game.Packet
{
    public unsafe struct DateTimePacket
    {
        public int Unknown;
        public int Year;
        public int Month;
        public int DayOfYear;
        public int Day;
        public int Hour;
        public int Minute;
        public int Second;

        /// <summary>
        /// Creates an instance of <see cref="DateTimePacket"/> set to the current local time
        /// </summary>
        /// <returns></returns>
        public static DateTimePacket Create()
        {
            return Create(DateTime.Now);
        }

        /// <summary>
        /// Creates an instance of <see cref="DateTimePacket"/> set to the specified time
        /// </summary>
        /// <param name="now"></param>
        /// <returns></returns>
        public static DateTimePacket Create(DateTime now)
        {
            var packet = new DateTimePacket();
            //packet.Unknown = 0;
            packet.Year = now.Year - 1900;
            packet.Month = now.Month - 1;
            packet.DayOfYear = now.DayOfYear - 1;
            packet.Day = now.Day;
            packet.Hour = now.Hour;
            packet.Minute = now.Minute;
            packet.Second = now.Second;
            return packet;
        }

        // Pinned receiver 0x7B6816 / 0x7B6898: command byte at +8,
        // time fields at +12..+36, fixed body 40. Command 0 is the time. The steed's vigour is the
        // same message with command 2 and its value at +12; as command 0 it changed the client's clock.
        internal static byte[] EncodeNativeTime(byte[] legacy)
        {
            if (legacy == null || legacy.Length != 44 ||
                BitConverter.ToUInt16(legacy, 0) != 36 ||
                BitConverter.ToUInt16(legacy, 2) != 1033 ||
                (legacy[4] != 0 && legacy[4] != 2)) return null;
            var frame = new byte[48];
            frame[0] = 40;
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(Environment.TickCount), 0, frame, 4, 4);
            frame[8] = legacy[4];
            Buffer.BlockCopy(legacy, 8, frame, 12, 28);
            return frame;
        }

        public static implicit operator byte[](DateTimePacket packet)
        {
            var buffer = new byte[36 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1033);
                *((int*) (ptr + 4)) = packet.Unknown;
                *((int*) (ptr + 8)) = packet.Year;
                *((int*) (ptr + 12)) = packet.Month;
                *((int*) (ptr + 16)) = packet.DayOfYear;
                *((int*) (ptr + 20)) = packet.Day;
                *((int*) (ptr + 24)) = packet.Hour;
                *((int*) (ptr + 28)) = packet.Minute;
                *((int*) (ptr + 32)) = packet.Second;
            }
            return buffer;
        }
    }
}
