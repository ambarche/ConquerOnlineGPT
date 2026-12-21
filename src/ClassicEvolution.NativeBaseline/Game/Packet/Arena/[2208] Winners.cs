using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe class ArenaWiners
    {
        List<ArenaPlayer> Players;
        public static ArenaWiners Create()
        {
            var packet = new ArenaWiners();
            packet.Players = Database.PullTop10();
            return packet;
        }     
        public static implicit operator byte[](ArenaWiners packet)
        {
            var buffer = new byte[8 + packet.Players.Count * 52 + 8];
            Packets.WriteUInt16((ushort)(buffer.Length - 8), 0, buffer);
            Packets.WriteUInt16(2208, 2, buffer);
            Packets.WriteUInt32((uint)packet.Players.Count, 4, buffer);
            int offset = 8;
            for (int I = 0; I < packet.Players.Count; I++)
            {
                ArenaPlayer role = packet.Players[I];
                Packets.WriteUInt32(role.UID, offset, buffer);
                offset += 4;
                Packets.WriteString(role.Name, offset, buffer);
                offset += 16;
                Packets.WriteUInt32(role.Mesh, offset, buffer);
                offset += 4;
                Packets.WriteUInt32(role.Level, offset, buffer);
                offset += 4;
                Packets.WriteUInt32(role.Job, offset, buffer);
                offset += 4;
                Packets.WriteUInt32((uint)I +1, offset, buffer);
                offset += 4;
                Packets.WriteUInt32((uint)I + 1, offset, buffer);
                offset += 4;
                Packets.WriteUInt32(role.Score, offset, buffer);
                offset += 4;
                Packets.WriteUInt32((uint)I + 1, offset, buffer);
                offset += 4;
                Packets.WriteUInt32((uint)I + 1, offset, buffer);
                offset += 4;
            }
            return buffer;
        }

    }
}
