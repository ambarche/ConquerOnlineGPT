using System;
using System.Collections.Generic;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{   
    public struct UpdateData
    {
        public const int SIZE = 20;

        public UpdateType Type;
        public ulong Data1;
        public ulong Data2;
        public ulong Data3; // third field of 64 status bits, 5987 only
        public uint Data1Low
        {
            get { return (uint)Data1; }
            set { Data1 = ((ulong)Data1High << 32) | value; }
        }

        public uint Data1High
        {
            get { return (uint)(Data1 >> 32); }
            set { Data1 = ((ulong)value << 32) | Data1Low; }
        }

        public uint Data2Low
        {
            get { return (uint)Data2; }
            set { Data2 = ((ulong)Data2High << 32) | value; }
        }

        public uint Data2High
        {
            get { return (uint)(Data2 >> 32); }
            set { Data2 = ((ulong)value << 32) | Data2Low; }
        }

        public long SignedData1
        {
            get { return (long)Data1; }
            set { Data1 = (ulong)value; }
        }

        public long SignedData2
        {
            get { return (long)Data2; }
            set { Data2 = (ulong)value; }
        }
    }

    public unsafe struct UpdatePacket
    {
        public uint UserId;
        public uint AttributeCount;
        private List<UpdateData> _values;        
        
        public static UpdatePacket Create(uint userId)
        {
            var packet = new UpdatePacket();
            packet.UserId = userId;
            packet.AttributeCount = 0;
            packet._values = new List<UpdateData>();
            return packet;
        }

        public static UpdatePacket Create(uint userId, UpdateType type, long data)
        {
            var packet = new UpdatePacket();
            if (!(type == UpdateType.None || type >= UpdateType.HP))
                throw new ArgumentException("type must be a valid UpdateType!", "type");

            packet.UserId = userId;
            packet.AttributeCount = 0;

            packet._values = new List<UpdateData>();
            if (type >= UpdateType.HP)
            {
                packet._values.Add(new UpdateData { Type = type, SignedData1 = data });
                packet.AttributeCount++;
            }

            return packet;
        }

        public static UpdatePacket Create(uint userId, UpdateType type, ulong data)
        {
            var packet = new UpdatePacket();
            if (!(type == UpdateType.None || type >= UpdateType.HP))
                throw new ArgumentException("type must be a valid UpdateType!", "type");

            packet.UserId = userId;
            packet.AttributeCount = 0;

            packet._values = new List<UpdateData>();
            if (type >= UpdateType.HP)
            {
                packet._values.Add(new UpdateData { Type = type, Data1 = data });
                packet.AttributeCount++;
            }

            return packet;
        }

        public UpdateData GetUpdate(int index)
        {
            return _values[index];
        }

        public bool AddUpdate(UpdateType type, ulong data1)
        {
            return AddUpdate(type, data1, 0);
        }

        public bool AddUpdate(UpdateType type, ulong data1, ulong data2)
        {
            if (!(type >= UpdateType.HP)) return false;

            _values.Add(new UpdateData { Type = type, Data1 = data1, Data2 = data2 });
            AttributeCount++;

            return true;
        }

        public bool AddUpdate(UpdateType type, ulong data1, ulong data2, ulong data3)
        {
            if (type != UpdateType.StatusEffect) return false;

            _values.Add(new UpdateData { Type = type, Data1 = data1, Data2 = data2, Data3 = data3 });
            AttributeCount++;

            return true;
        }

        public bool AddUpdate(UpdateType type, long data1)
        {
            return AddUpdate(type, data1, 0);
        }

        public bool AddUpdate(UpdateType type, long data1, long data2)
        {
            if (!(type >= UpdateType.HP)) return false;

            _values.Add(new UpdateData { Type = type, SignedData1 = data1, SignedData2 = data2});
            AttributeCount++;

            return true;
        }

        // Pinned 5987 receiver 0x7C6AAD / 0x7C6B8F: identity +8, count +12,
        // 28-byte entries at +16. Type 25 at 0x7C71E9 copies all 24 status bytes from +20.
        // The third values stand behind the old 20-byte entries, and only when one of them is set.
        internal static byte[][] EncodeNativeUpdates(byte[] legacy)
        {
            if (legacy == null || legacy.Length < 20 ||
                BitConverter.ToUInt16(legacy, 2) != 10017 ||
                BitConverter.ToUInt16(legacy, 0) != legacy.Length - 8)
                return new byte[0][];
            uint count = BitConverter.ToUInt32(legacy, 8);
            if (count == 0 || count > (uint)((legacy.Length - 20) / 20) ||
                (legacy.Length != 20 + count * 20 && legacy.Length != 20 + count * 28)) return new byte[0][];
            bool third = legacy.Length == 20 + count * 28;
            if (third)
            {
                bool hasStatusValue = false;
                for (int i = 0; i < (int)count; i++)
                {
                    if (BitConverter.ToUInt64(legacy, 12 + (int)count * 20 + i * 8) == 0) continue;
                    if (BitConverter.ToUInt32(legacy, 12 + i * 20) != (uint)UpdateType.StatusEffect)
                        return new byte[0][];
                    hasStatusValue = true;
                }
                if (!hasStatusValue) return new byte[0][];
            }
            var packets = new List<byte[]>();
            for (int first = 0; first < (int)count; first += 35)
            {
                int n = Math.Min(35, (int)count - first);
                var frame = new byte[24 + n * 28];
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)(frame.Length - 8)), 0, frame, 0, 2);
                Buffer.BlockCopy(legacy, 2, frame, 2, 2);
                Buffer.BlockCopy(BitConverter.GetBytes(Environment.TickCount), 0, frame, 4, 4);
                Buffer.BlockCopy(legacy, 4, frame, 8, 4);
                Buffer.BlockCopy(BitConverter.GetBytes(n), 0, frame, 12, 4);
                for (int i = 0; i < n; i++)
                {
                    Buffer.BlockCopy(legacy, 12 + (first + i) * 20, frame, 16 + i * 28, 20);
                    if (third) Buffer.BlockCopy(legacy, 12 + (int)count * 20 + (first + i) * 8, frame, 36 + i * 28, 8);
                }
                packets.Add(frame);
            }
            return packets.ToArray();
        }

        public static implicit operator UpdatePacket(byte* ptr)
        {
            var packet = new UpdatePacket();
            packet.UserId = *((uint*) (ptr + 4));
            packet.AttributeCount = *((uint*) (ptr + 8));
            // The header length excludes the eight-byte footer.
            bool third = *((ushort*)ptr) == 12 + packet.AttributeCount * (UpdateData.SIZE + 8);
            packet._values = new List<UpdateData>((int) packet.AttributeCount);
            for (byte i = 0; i < packet.AttributeCount; i++)
            {
                var type = *((UpdateType*) (ptr + 12 + i * UpdateData.SIZE));
                var data1 = *((ulong*) (ptr + 16 + i * UpdateData.SIZE));
                var data2 = *((ulong*) (ptr + 24 + i * UpdateData.SIZE));
                ulong data3 = third ? *((ulong*) (ptr + 12 + packet.AttributeCount * UpdateData.SIZE + i * 8)) : 0UL;
                packet._values.Add(new UpdateData { Type = type, Data1 = data1, Data2 = data2, Data3 = data3 });
            }
            return packet;
        }

        public static implicit operator byte[](UpdatePacket packet)
        {
            bool third = packet._values.Exists(v => v.Data3 != 0);
            var buffer = new byte[12 + packet.AttributeCount * (UpdateData.SIZE + (third ? 8 : 0)) + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 10017);
                *((uint*) (ptr + 4)) = packet.UserId;
                *((uint*) (ptr + 8)) = packet.AttributeCount;
                for (byte i = 0; i < packet.AttributeCount; i++)
                {
                    var data = packet._values[i];
                    *((UpdateType*) (ptr + 12 + i * UpdateData.SIZE)) = data.Type;
                    *((ulong*) (ptr + 16 + i * UpdateData.SIZE)) = data.Data1;
                    *((ulong*) (ptr + 24 + i * UpdateData.SIZE)) = data.Data2;
                    if (third) *((ulong*) (ptr + 12 + packet.AttributeCount * UpdateData.SIZE + i * 8)) = data.Data3;
                }
            }
            return buffer;
        }
    }
}
