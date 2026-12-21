using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe class SkillExperience
    {
        public uint Exp;
        public ushort ID;
        public ushort ExpType;
        public static SendSpell Create(ushort id, ushort level, uint exp)
        {
            var packet = new SendSpell();
            packet.ID = id;
            packet.Level = level;
            packet.Exp = exp;
            return packet;
        }
        public static SkillExperience Create(Structures.ProficiencySpellStructure spell)
        {
            var packet = new SkillExperience();
            packet.Exp = spell.Exp;
            packet.ID = spell.ID;
            return packet;
        }
        public static implicit operator byte[](SkillExperience packet)
        {
            var buffer = new byte[12 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1104);
                *((uint*)(ptr + 4)) = packet.Exp;
                *((ushort*)(ptr + 8)) = packet.ID;
                *((ushort*)(ptr + 10)) = packet.ExpType;
            }
            return buffer;
        }

    }
}
