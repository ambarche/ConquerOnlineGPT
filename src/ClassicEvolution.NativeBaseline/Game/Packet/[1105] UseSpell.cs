using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{   
    public unsafe struct UseSpell
    {
        struct Target
        {
            public uint TargetID, Damage;
            public bool Hit;
            public uint ActivationType, ActivationValue;
            public int X, Y;
        }
        public void AddTarget(uint id, uint dmg, bool hit = true, uint actType = 0, uint actValue = 0, int x = 0, int y = 0)
        {
            if (Targets == null)            
                Targets = new List<Target>();
            if (TargetCount > 28)
                return;
            Targets.Add(new Target { TargetID = id, Damage = dmg, Hit = hit, ActivationType = actType, ActivationValue = actValue, X = x, Y = y});
        }
        public uint AttackerID;
        public ushort TargetX;
        public ushort TargetY;
        public ushort SpellID;
        public ushort SpellLevel;
        List<Target> Targets;
        public int TargetCount
        {
            get
            {
                if (Targets == null)
                    return 0;
                return Targets.Count();
            }
        }
        // The 5987 client reads the number of targets as one byte at 19 (0x7D3E45); the rest is the original layout.
        internal static byte[] EncodeNative(byte[] legacy)
        {
            if (legacy == null || legacy.Length < 60 || BitConverter.ToUInt16(legacy, 2) != 1105 ||
                BitConverter.ToUInt32(legacy, 16) * 32 + 60 != legacy.Length) return null;
            var frame = (byte[])legacy.Clone();
            frame[16] = 0;
            frame[19] = legacy[16];
            return frame;
        }
        public static implicit operator byte[](UseSpell spell)
        {
            if (spell.Targets == null)
                spell.Targets = new List<Target>();
            var buffer = new byte[60 + (spell.Targets.Count * 32)];
            fixed (byte* ptr = buffer)
            {               
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1105);
                *((uint*)(ptr + 4)) = spell.AttackerID;
                *((ushort*)(ptr + 8)) = spell.TargetX;
                *((ushort*)(ptr + 10)) = spell.TargetY;
                * ((ushort*)(ptr + 12)) = spell.SpellID;
                *((ushort*)(ptr + 14)) = spell.SpellLevel;
                *((uint*)(ptr + 16)) = (uint)spell.Targets.Count;
                int Offset = 20;
                foreach (Target t in spell.Targets)
                {
                    *((uint*)(ptr + Offset)) = t.TargetID; Offset += 4;
                    *((uint*)(ptr + Offset)) = t.Damage; Offset += 4;
                    if(t.Hit)
                        *((uint*)(ptr + Offset)) = 1;
                    Offset += 4;
                    *((uint*)(ptr + Offset)) = t.ActivationType; Offset += 4;
                    *((uint*)(ptr + Offset)) = t.ActivationValue; 
                    // Canyon writes X/Y here. 5987 0x7D3D9C reads the low words conditionally. Display UNVERIFIED.
                    // Its extra int Unknown after Count is absent from the Albetros/5987 header.
                    *((int*)(ptr + Offset + 4)) = t.X;
                    *((int*)(ptr + Offset + 8)) = t.Y;
                    Offset += 16;
                }
            }
            return buffer;
        }
    }
}
