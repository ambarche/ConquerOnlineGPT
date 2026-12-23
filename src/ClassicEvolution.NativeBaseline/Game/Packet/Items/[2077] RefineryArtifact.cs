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
        public const int SIZE = 28;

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
            Time = info.Time;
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
                               Time = Common.UnixTimestamp + time
                           };
            packet.AppendInfo(info);

            return packet;
        }

        public static RefineryInfoPacket Create(Structures.ItemInfo item)
        {
            var packet = new RefineryInfoPacket();
            if (item.RefineryData == null && item.ArtifactData == null) return packet;

            packet._info = new List<RefineryHeaderInfo>();

            if (item.RefineryData != null && !item.RefineryData.Expired)
            {
                packet.AppendInfo(new RefineryHeaderInfo(item.RefineryData));
            }

            if (item.ArtifactData != null && !item.ArtifactData.Expired)
            {
                packet.AppendInfo(new RefineryHeaderInfo(item.ArtifactData));
            }

            return packet;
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
                    *((uint*)(ptr + 28 + i * RefineryHeaderInfo.SIZE)) = info.Time - Common.UnixTimestamp;
                    *((uint*)(ptr + 32 + i * RefineryHeaderInfo.SIZE)) = info.Unknown;
                }
            }
            return buffer;
        }
    }
}
