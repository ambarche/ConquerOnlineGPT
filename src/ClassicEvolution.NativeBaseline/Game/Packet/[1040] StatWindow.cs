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
            packet.Bless = (uint)(user.BlessedPercentage*100);
            packet.Dodge = user.Dodge;
            packet.Agility = user.Agility;
            //ACCURACY CALC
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
                // At 48 we have Attack: X% AND 60 Damage: X%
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
