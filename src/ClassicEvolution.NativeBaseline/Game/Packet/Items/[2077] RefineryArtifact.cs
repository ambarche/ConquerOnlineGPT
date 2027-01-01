using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public struct RefineryHeaderInfo
    {
        // 5987 receiver 0x7CD043 copies eight DWORDs to EBP-38h, reads
        // duration at EBP-20h for actions 2 and 6, then advances by 20h.
        public const int SIZE = 32;

        public uint ItemId;
        public RefineryInfoAction Action;
        public uint Type;
        public uint Level;
        public int Effect;
        public uint Time;
        public uint Unknown;

        public RefineryHeaderInfo(Structures.ItemRefinery info)
        {
            ItemId = info.ItemId;
            Action = info.Action;
            Type = info.Type;
            Level = info.Level;
            Effect = info.Effect;
            Time = info.Permanent ? 0 : info.Time;
            Unknown = info.Unknown;
        }
    }

    public unsafe struct RefineryInfoPacket
    {
        public int Amount;
        private IList<RefineryHeaderInfo> _info;

        public static RefineryInfoPacket Create()
        {
            return new RefineryInfoPacket { _info = new List<RefineryHeaderInfo>() };
        }

        public static RefineryInfoPacket Create(uint itemId, RefineryInfoAction action, uint type, uint level, int effect, uint time)
        {
            var packet = new RefineryInfoPacket();
            packet._info = new List<RefineryHeaderInfo>();

            var info = new RefineryHeaderInfo
                           {
                               ItemId = itemId,
                               Action = action,
                               Type = type,
                               Level = level,
                               Effect = effect,
                               Time = time == 0 ? 0 : Common.UnixTimestamp + time
                           };
            packet.AppendInfo(info);

            return packet;
        }

        public static RefineryInfoPacket Create(Structures.ItemInfo item)
        {
            var packet = Create();
            packet.AppendEffects(item.RefineryTop);
            packet.AppendEffects(item.ArtifactTop);
            return packet;
        }

        private void AppendEffects(Structures.ItemRefinery top)
        {
            if (top == null) return;
            // The client needs the permanent level to calculate stone credit.
            if (top.Under != null) AppendInfo(new RefineryHeaderInfo(top.Under));
            if (!top.Expired) AppendInfo(new RefineryHeaderInfo(top));
        }

        public bool AppendInfo(RefineryHeaderInfo info)
        {
            if (_info == null) return false;

            _info.Add(info);
            Amount++;

            return true;
        }

        public RefineryHeaderInfo GetInfo(int index)
        {
            if (index < 0 || index >= _info.Count) return default(RefineryHeaderInfo);

            return _info[index];
        }

        public static implicit operator byte[](RefineryInfoPacket packet)
        {
            var buffer = new byte[8 + packet.Amount * RefineryHeaderInfo.SIZE + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2077);
                *((int*)(ptr + 4)) = packet.Amount;
                for (var i = 0; i < packet.Amount; i++)
                {
                    var info = packet._info[i];
                    *((uint*)(ptr + 8 + i * RefineryHeaderInfo.SIZE)) = info.ItemId;
                    *((RefineryInfoAction*)(ptr + 12 + i * RefineryHeaderInfo.SIZE)) = info.Action;
                    *((uint*)(ptr + 16 + i * RefineryHeaderInfo.SIZE)) = info.Type;
                    *((uint*)(ptr + 20 + i * RefineryHeaderInfo.SIZE)) = info.Level;
                    *((int*)(ptr + 24 + i * RefineryHeaderInfo.SIZE)) = info.Effect;
                    // Second percentage at +20 stays zero for single-effect Albetros rows.
                    *((uint*)(ptr + 32 + i * RefineryHeaderInfo.SIZE)) = (uint)Math.Max(0L, (long)info.Time - Common.UnixTimestamp);
                    *((uint*)(ptr + 36 + i * RefineryHeaderInfo.SIZE)) = info.Unknown;
                }
            }
            return buffer;
        }
    }
}
