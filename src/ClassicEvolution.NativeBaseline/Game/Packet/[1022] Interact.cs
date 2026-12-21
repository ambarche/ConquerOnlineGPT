using System;
using System.Text;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct InteractPacket
    {
        public uint Timestamp;
        public uint SenderId;
        public uint TargetId;
        public ushort PositionX;
        public ushort PositionY;
        public InteractAction Action;
        public uint Effect;
        public uint Unknown2;
        public uint ActivationType;//Displays things like Block/Crit/Elemental Resist
        public uint ActivationValue;//Displays damage reduced or from elemental resists and such

        public ushort Damage
        {
            get { return (ushort)Effect; }
            set { Effect = (uint)((KoCount << 16) | value); }
        }
        public ushort KoCount
        {
            get { return (ushort)(Effect >> 16); }
            set { Effect = (uint)((value << 16) | Damage); }
        }
        public ushort MagicType
        {
            get { return (ushort)Effect; }
            set { Effect = (uint)((MagicLevel << 16) | value); }
        }

        public ushort MagicLevel
        {
            get { return (ushort)(Effect >> 16); }
            set { Effect = (uint)((value << 16) | MagicType); }
        }

        public void Dump()
        {
            var builder = new StringBuilder();
            builder.AppendFormat(
                "SenderId: {0}\r\nTargetId: {1}\r\nPosition: {2:000},{3:000}\r\nAction: {4}\r\nDamage: {5}\r\nUnknown2: {6}\r\n",
                SenderId, TargetId, PositionX, PositionY, Action, Damage, Unknown2);
            Kernel.WriteLine(builder.ToString());
        }

        public static InteractPacket Create(InteractAction action, uint senderId, uint targetId, ushort posX, ushort posY, uint data)
        {
            var packet = new InteractPacket();
            packet.Timestamp = (uint)Environment.TickCount;

            packet.Action = action;
            packet.SenderId = senderId;
            packet.TargetId = targetId;
            packet.PositionX = posX;
            packet.PositionY = posY;
            packet.Effect = data;
            //if (packet.Action == InteractAction.MagicAttack)
            //    EncodeMagicAttack(&packet);
            //packet.MagicLevel = (ushort) ((data1 + 0x100 * (packet.Timestamp.Time % 0x100)) ^ 0x3721);
            return packet;
        }

        public static InteractPacket Create(InteractAction action, uint senderId, uint targetId, ushort posX, ushort posY, ushort data0, ushort data1)
        {
            var packet = new InteractPacket();
            packet.Timestamp = (uint)Environment.TickCount;

            packet.Action = action;
            packet.SenderId = senderId;
            packet.TargetId = targetId;
            packet.PositionX = posX;
            packet.PositionY = posY;
            packet.MagicType = data0;
            packet.MagicLevel = data1;
            if (packet.Action == InteractAction.MagicAttack) EncodeMagicAttack(&packet);
            return packet;
        }

        public static implicit operator InteractPacket(byte* ptr)
        {
            var packet = new InteractPacket();
            packet.Timestamp = *((SystemTime*)(ptr + 4));
            packet.SenderId = *((uint*)(ptr + 8));
            packet.TargetId = *((uint*)(ptr + 12));
            packet.PositionX = *((ushort*)(ptr + 16));
            packet.PositionY = *((ushort*)(ptr + 18));
            packet.Action = *((InteractAction*)(ptr + 20));
            packet.Effect = *((uint*)(ptr + 24));
            packet.Unknown2 = *((uint*)(ptr + 28));
            packet.ActivationType = *((uint*)(ptr + 32));
            packet.ActivationValue = *((uint*)(ptr + 36));
            /*
            Action<uint, ushort, uint, ushort, ushort> decode = (userId, magicType, targetId, posX, posY) =>
                                                                    {
                                                                        packet.MagicType = (ushort)(Kernel.ExchangeShortBits(magicType - (uint)0x14be, 3) ^ userId ^ 0x915d);
                                                                        packet.TargetId = Kernel.ExchangeLongBits(((targetId - 0x8b90b51a) ^ userId ^ 0x5f2d2463), 32 - 13);
                                                                        packet.PositionX = (ushort)(Kernel.ExchangeShortBits(posX - (uint)0xdd12, 1) ^ userId ^ 0x2ed6);
                                                                        packet.PositionY = (ushort)(Kernel.ExchangeShortBits((posY - (uint)0x76de), 5) ^ userId ^ 0xb99b);
                                                                    };

            decode(packet.SenderId, packet.MagicType, packet.TargetId, packet.PositionX, packet.PositionY);
            */
            if (packet.Action == InteractAction.MagicAttack) DecodeMagicAttack(&packet);
            return packet;
        }

        public static implicit operator byte[](InteractPacket packet)
        {
            var buffer = new byte[40 + 8];
            //if (packet.Action == InteractAction.MagicAttack) EncodeMagicAttack(&packet);
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 1022);
                *((uint*)(ptr + 4)) = packet.Timestamp;
                *((uint*)(ptr + 8)) = packet.SenderId;
                *((uint*)(ptr + 12)) = packet.TargetId;
                *((ushort*)(ptr + 16)) = packet.PositionX;
                *((ushort*)(ptr + 18)) = packet.PositionY;
                *((InteractAction*)(ptr + 20)) = packet.Action;
                *((uint*)(ptr + 24)) = packet.Effect;
                *((uint*)(ptr + 28)) = packet.Unknown2;
                *((uint*)(ptr + 32)) = packet.ActivationType;
                *((uint*)(ptr + 36)) = packet.ActivationValue;
            }
            return buffer;
        }       
        public static void EncodeMagicAttack(InteractPacket* packet)
        {
            packet->MagicType = (ushort)(Common.ExchangeShortBits(packet->MagicType - (uint)0x14be, 3) ^ packet->SenderId ^ 0x915d);
            packet->TargetId = Common.ExchangeLongBits(((packet->TargetId - 0x8b90b51a) ^ packet->SenderId ^ 0x5f2d2463), 32 - 13);
            packet->PositionX = (ushort)(Common.ExchangeShortBits(packet->PositionX - (uint)0xdd12, 1) ^ packet->SenderId ^ 0x2ed6);
            packet->PositionY = (ushort)(Common.ExchangeShortBits((packet->PositionY - (uint)0x76de), 5) ^ packet->SenderId ^ 0xb99b);
            packet->MagicLevel = (ushort)((packet->MagicLevel + 0x100 * (packet->Timestamp % 0x100)) ^ 0x3721);
        }

        public static void DecodeMagicAttack(InteractPacket* packet)
        {
            packet->MagicType = (ushort)(0xFFFF & (Common.ExchangeShortBits((packet->MagicType ^ packet->SenderId ^ 0x915d), 16 - 3) + 0x14be));
            packet->MagicLevel = (ushort)(((byte)packet->MagicLevel) ^ 0x21);
            packet->TargetId = (Common.ExchangeLongBits(packet->TargetId, 13) ^ packet->SenderId ^ 0x5f2d2463) + 0x8b90b51a;
            packet->PositionX = (ushort)(0xFFFF & (Common.ExchangeShortBits((packet->PositionX ^ packet->SenderId ^ 0x2ed6), 16 - 1) + 0xdd12));
            packet->PositionY = (ushort)(0xFFFF & (Common.ExchangeShortBits((packet->PositionY ^ packet->SenderId ^ 0xb99b), 16 - 5) + 0x76de));
        }
    }
}
