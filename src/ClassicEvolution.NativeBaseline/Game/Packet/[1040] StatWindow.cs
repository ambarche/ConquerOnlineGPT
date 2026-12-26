using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Albetros.Game.Packet
{
   public unsafe struct StatWindow
    {
        public uint TargetID;
        public uint Health;
        public uint Mana;
        public uint MinAtk;
        public uint MaxAtk;
        public uint Pdef;
        public uint Matk;
        public uint MDef;
        public uint Dodge;
        public uint Agility;
        public uint Accuracy;
        public uint AttackBoost;
        public uint MAtkBoost;
        public uint MDefPercent;
        public uint Tortoise;
        public uint Bless;
        public uint FinalPdmg;
        public uint FinalMdmg;
        public uint FinalPdmgResist;
        public uint FinalMdmgResist;
        public uint CriticalStrike;
        public uint Block;
        public uint Breakthrough;
        public uint Counteraction;
        public uint SkillCriticalStrike;
        public uint Immunity;
        public uint Penetration;
        public uint Detoxication;
        public uint MetalResist;
        public uint WoodResist;
        public uint WaterResist;
        public uint FireResist;
        public uint EarthResist;


        public unsafe static StatWindow Create (Player user)
        {
            var packet = new StatWindow();
            packet.TargetID = user.UID;
            packet.Health = user.MaxHealth;
            packet.Mana = user.MaxMana;
            double minAtk = user.MinimumAttack;
            double maxAtk = user.MaximumAttack;
            minAtk *= 1 + user.DragonPercentage;
            maxAtk *= 1 + user.DragonPercentage;
            packet.MinAtk = (uint)(minAtk);
            packet.MaxAtk = (uint)(maxAtk);
            packet.Pdef = (uint)user.PhysicalDefense;
            packet.MDef = (uint)user.MagicDefense;
            packet.Matk = (uint)user.MagicAttack; // the original forgets it, so a Taoist saw 0
            packet.Bless = (uint)(user.BlessedPercentage*100);
            packet.Dodge = user.Dodge;
            packet.Agility = user.Agility;
            packet.Accuracy = (uint)user.EquipmentAccuracy;
            packet.Tortoise = (uint)Math.Round(user.TortisePercentage * 100);
            // MsgPlayerAttribInfo sends flat points at native 104/108/112/116.
            packet.FinalPdmg = (uint)user.FinalDmgPlus;
            packet.FinalMdmg = (uint)user.FinalMagicDmgPlus;
            packet.FinalPdmgResist = (uint)user.FinalDmgReduct;
            packet.FinalMdmgResist = (uint)user.FinalMagicDmgReduct;
            packet.AttackBoost = (uint)(user.DragonPercentage * 100);
            packet.MAtkBoost = (uint)(user.PhoenixPercentage * 100);
            int amt = 0;
            Structures.StatusInfo inf;
            if(user.HasStatus(Core.Enum.StatusType.TyrantAura))
            if (user.QueryStatus(Core.Enum.StatusType.TyrantAura).GetInfo(out inf))
                amt += inf.Power;
            packet.CriticalStrike = (uint)(user.CriticalStrike + amt * 100);
            packet.Block = (uint)user.Block;
            packet.Breakthrough = (uint)user.Breaktrough;
            packet.Counteraction = (uint)user.Counteraction;
            packet.SkillCriticalStrike = (uint)(user.SkillCStrike + amt * 100);
            packet.Immunity = (uint)user.Immunity;
            packet.Penetration = (uint)user.Penetration;
            packet.Detoxication = (uint)user.Detoxication;            
            packet.MDefPercent = (uint)(user.MagicDefencePercentage * 100);
            return packet;
        }

        // 5987 layout (request 0x79A8B0, receiver 0x79A930): 140 bytes both ways, a 4-byte tick at 4, the player at 8 and
        // the same 32 values from 12 to 136, in the same order.
        internal static bool TryDecodeNativeRequest(byte[] frame, out uint uid)
        {
            uid = 0;
            if (frame == null || frame.Length != 148 || BitConverter.ToUInt16(frame, 0) != 140 ||
                BitConverter.ToUInt16(frame, 2) != 1040) return false;
            uid = BitConverter.ToUInt32(frame, 8);
            return true;
        }
        internal static byte[] EncodeNative(byte[] legacy, uint tick)
        {
            if (legacy == null || legacy.Length != 144 || BitConverter.ToUInt16(legacy, 2) != 1040) return null;
            var frame = new byte[148];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)140), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(tick), 0, frame, 4, 4);
            Buffer.BlockCopy(legacy, 4, frame, 8, 132);
            return frame;
        }

        public unsafe static implicit operator byte[](StatWindow packet)
        {
            var buffer = new byte[144];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1040);
                *((uint*)(ptr + 4)) = packet.TargetID;
                *((uint*)(ptr + 8)) = packet.Health;
                *((uint*)(ptr + 12)) = packet.Mana;
                *((uint*)(ptr + 16)) = packet.MaxAtk;
                *((uint*)(ptr + 20)) = packet.MinAtk;
                *((uint*)(ptr + 24)) = packet.Pdef;
                *((uint*)(ptr + 28)) = packet.Matk;
                *((uint*)(ptr + 32)) = packet.MDef;
                *((uint*)(ptr + 36)) = packet.Dodge;
                *((uint*)(ptr + 40)) = packet.Agility;
                *((uint*)(ptr + 44)) = packet.Accuracy;
                *((uint*)(ptr + 48)) = packet.AttackBoost;
                *((uint*)(ptr + 52)) = packet.MAtkBoost;
                *((uint*)(ptr + 56)) = packet.MDefPercent;
                *((uint*)(ptr + 60)) = packet.Tortoise;
                *((uint*)(ptr + 64)) = packet.Bless;
                *((uint*)(ptr + 68)) = packet.CriticalStrike;
                *((uint*)(ptr + 72)) = packet.SkillCriticalStrike;
                *((uint*)(ptr + 76)) = packet.Immunity;
                *((uint*)(ptr + 80)) = packet.Penetration;
                *((uint*)(ptr + 84)) = packet.Block;
                *((uint*)(ptr + 88)) = packet.Breakthrough;
                *((uint*)(ptr + 92)) = packet.Counteraction;
                *((uint*)(ptr + 96)) = packet.Detoxication;
                *((uint*)(ptr + 100)) = packet.FinalPdmg;
                *((uint*)(ptr + 104)) = packet.FinalMdmg;
                *((uint*)(ptr + 108)) = packet.FinalPdmgResist;
                *((uint*)(ptr + 112)) = packet.FinalMdmgResist;
                *((uint*)(ptr + 116)) = packet.MetalResist;
                *((uint*)(ptr + 120)) = packet.WoodResist;
                *((uint*)(ptr + 124)) = packet.WaterResist;
                *((uint*)(ptr + 128)) = packet.FireResist;
                *((uint*)(ptr + 132)) = packet.EarthResist;
            }
            return buffer;
        }
    }
}
