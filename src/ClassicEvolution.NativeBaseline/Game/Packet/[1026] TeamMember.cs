using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct TeamMember
    {
        public uint unknown1;
        public string Name;
        public uint PlayerID;
        public uint PlayerMesh;
        public ushort MaxHealth;
        public ushort CurrentHealth;

        public static TeamMember Create(Player user)
        {
            TeamMember ret = new TeamMember();

            ret.unknown1 = 0x100;
            ret.Name = user.Name;
            ret.PlayerID = user.UID;
            ret.PlayerMesh = user.Mesh;
            ret.MaxHealth = (ushort)user.MaxHealth;
            ret.CurrentHealth = (ushort)user.Health;
            return ret;
        }
        public static implicit operator byte[](TeamMember packet)
        {
            var buffer = new byte[160];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1026);
                Packets.WriteByte(1,5, buffer);
                Packets.WriteString(packet.Name, 8, buffer);
                Packets.WriteUInt32(packet.PlayerID, 24, buffer);
                Packets.WriteUInt32(packet.PlayerMesh, 28, buffer);
                Packets.WriteUInt16(packet.MaxHealth, 32, buffer);
                Packets.WriteUInt16(packet.CurrentHealth, 34, buffer);
            }
            return buffer;
        }
    }
}
