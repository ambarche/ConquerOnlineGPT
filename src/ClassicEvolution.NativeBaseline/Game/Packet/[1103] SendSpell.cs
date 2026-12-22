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
        // 5987 reader 0x780635: tick u32 at 4, experience u32 at 8, skill u32 at 12, level u16 at 16, action u16 at 18.
        // Action 0 adds or updates the skill and also reads up to 32; those three values are zero for an ordinary skill.
        internal static byte[] EncodeNative(byte[] legacy, uint tick)
        {
            if (legacy == null || legacy.Length != 28 || BitConverter.ToUInt16(legacy, 2) != 1103) return null;
            var frame = new byte[40];
            frame[0] = 32;
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(tick), 0, frame, 4, 4);
            Buffer.BlockCopy(legacy, 4, frame, 8, 4);
            Buffer.BlockCopy(legacy, 8, frame, 12, 2);
            Buffer.BlockCopy(legacy, 10, frame, 16, 2);
            return frame;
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
