using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
    public unsafe class SendSpell
    {
        public ushort ID;
        public ushort Level;
        public uint Exp;
        public static SendSpell Create(ushort id, ushort level, uint exp)
        {
            var packet = new SendSpell();
            packet.ID = id;
            packet.Level = level;
            packet.Exp = exp;
            return packet;
        }
        public static SendSpell Create(Structures.ProficiencySpellStructure spell)
        {
            var packet = new SendSpell();
            packet.ID = spell.ID;
            packet.Level = spell.Level;
            packet.Exp = spell.Exp;
            return packet;
        }
        public static implicit operator byte[](SendSpell packet)
        {
            var buffer = new byte[20 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1103);
                *((uint*)(ptr + 4)) = packet.Exp;
                *((ushort*)(ptr + 8)) = packet.ID;
                *((ushort*)(ptr + 10)) = packet.Level;
            }
            return buffer;
        }

    }
}
