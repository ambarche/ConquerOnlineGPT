using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe class SendProf
    {
        public uint ID;
        public uint Level;
        public uint Exp;
        public static SendProf Create(uint id, uint level, uint exp)
        {
            var packet = new SendProf();
            packet.ID = id;
            packet.Level = level; 
            packet.Exp = exp;
            return packet;
        }
        public static SendProf Create(Structures.ProficiencySpellStructure spell)
        {
            var packet = new SendProf();
            packet.ID = spell.ID;
            packet.Level = spell.Level;
            packet.Exp = spell.Exp;
            return packet;
        }
        public static implicit operator byte[](SendProf packet)
        {
            var buffer = new byte[20 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1025);
                *((uint*)(ptr + 4)) = packet.ID;
                *((uint*)(ptr + 8)) = packet.Level;
                *((uint*)(ptr + 12)) = packet.Exp;
                *((uint*)(ptr + 16)) = Calculations.Experience.ProficiencyLevelExperience((byte)packet.Level);
            }
            return buffer;
        }

    }
}
