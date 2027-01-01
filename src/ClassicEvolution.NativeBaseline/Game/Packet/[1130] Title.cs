using System.Collections.Generic;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct TitlePacket
    {
        public uint Id;
        public PlayerTitle Title;
        public TitleAction Action;
        public byte Amount;
        private IList<PlayerTitle> _titles;

        public static bool Create(out TitlePacket packet)
        {
            packet = new TitlePacket();
            packet._titles = new List<PlayerTitle>();
            return true;
        }

        public static bool Create(TitleAction action, uint userId, out TitlePacket packet)
        {
            packet = new TitlePacket();
            packet._titles = new List<PlayerTitle>();

            packet.Id = userId;
            packet.Action = action;

            return true;
        }

        // 5987 Conquer.exe file offsets 35B0A8 (builder), 35B151 (reader).
        // Action 3 at 35B1D1 resolves other players by UID as well as self.
        internal static byte[] Selection(uint uid, PlayerTitle title)
        {
            TitlePacket packet;
            Create(TitleAction.SelectTitle, uid, out packet);
            packet.Title = title;
            return packet;
        }

        public bool AddTitle(PlayerTitle title)
        {
            if (Action != TitleAction.QueryTitle) return false;
            if (title == PlayerTitle.None) return false;
            if (_titles.Contains(title)) _titles.Remove(title);

            _titles.Add(title);
            Amount = (byte)_titles.Count;

            return true;
        }

        public static implicit operator TitlePacket(byte* ptr)
        {
            var packet = new TitlePacket();
            packet._titles = new List<PlayerTitle>();

            packet.Id = *((uint*)(ptr + 4));
            packet.Title = *((PlayerTitle*)(ptr + 8));
            packet.Action = *((TitleAction*)(ptr + 9));
            packet.Amount = *(ptr + 10);
            for (var i = 0; i < packet.Amount; i++)
            {
                packet._titles.Add(*((PlayerTitle*)(ptr + 11 + i)));
            }

            return packet;
        }

        public static implicit operator byte[](TitlePacket packet)
        {
            var buffer = new byte[12 + packet.Amount + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1130);
                *((uint*)(ptr + 4)) = packet.Id;
                *((PlayerTitle*)(ptr + 8)) = packet.Title;
                *((TitleAction*)(ptr + 9)) = packet.Action;
                *(ptr + 10) = packet.Amount;
                for (var i = 0; i < packet.Amount; i++)
                {
                    *((PlayerTitle*)(ptr + 11 + i)) = packet._titles[i];
                }
            }
            return buffer;
        }
    }
}
