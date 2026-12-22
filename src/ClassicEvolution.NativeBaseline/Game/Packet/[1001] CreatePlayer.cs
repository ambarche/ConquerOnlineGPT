using System.Text;
using Albetros.Core;

namespace Albetros.Game.Packet
{
    public unsafe struct CreatePlayerPacket
    {
        public uint Unknown1, Unknown2, Unknown3, Unknown4, Unknown5;
        private fixed sbyte _firstName [16];
        private fixed sbyte _lastName [16];
        private fixed sbyte _thirdName [16]; // who knows
        public ushort Model;
        public ushort Job;
        public uint AccountId;
        private fixed sbyte _macAddress [12]; // probably not
        // more junk

        public string FirstName
        {
            get
            {
                fixed (sbyte* ptr = _firstName)
                {
                    return new string(ptr, 0, 16, Encoding.Default).TrimEnd('\0');
                }
            }
            set
            {
                fixed (sbyte* ptr = _firstName)
                {
                    Native.memset(ptr, 0, 16);
                    value.CopyTo(ptr);
                }
            }
        }

        public string LastName
        {
            get
            {
                fixed (sbyte* ptr = _lastName)
                {
                    return new string(ptr, 0, 16, Encoding.Default).TrimEnd('\0');
                }
            }
            set
            {
                fixed (sbyte* ptr = _lastName)
                {
                    Native.memset(ptr, 0, 16);
                    value.CopyTo(ptr);
                }
            }
        }

        public string ThirdName
        {
            get
            {
                fixed (sbyte* ptr = _thirdName)
                {
                    return new string(ptr, 0, 16, Encoding.Default).TrimEnd('\0');
                }
            }
            set
            {
                fixed (sbyte* ptr = _thirdName)
                {
                    Native.memset(ptr, 0, 16);
                    value.CopyTo(ptr);
                }
            }
        }

        public string MacAddress
        {
            get
            {
                fixed (sbyte* ptr = _macAddress)
                {
                    return new string(ptr, 0, 12, Encoding.Default).TrimEnd('\0');
                }
            }
            set
            {
                fixed (sbyte* ptr = _macAddress)
                {
                    Native.memset(ptr, 0, 12);
                    value.CopyTo(ptr);
                }
            }
        }

        // The 5987 client sends the place in its own list, a male and a female one for each class
        // (ini\selectCharacter.ini: vocation0 Male Taoist to vocation15 Dragon-Warrior). 0: not on this server.
        public static ushort NativeClass(ushort place)
        {
            ushort[] classes = { 100, 10, 40, 20, 50, 60 }; // Taoist, Trojan, Archer, Warrior, Ninja, Monk
            return place / 2 < classes.Length ? classes[place / 2] : (ushort)0;
        }

        public static implicit operator CreatePlayerPacket(byte* ptr)
        {
            var packet = new CreatePlayerPacket();
            packet.Unknown1 = *((uint*)(ptr + 4));
            packet.Unknown2 = *((uint*)(ptr + 8));
            packet.Unknown3 = *((uint*)(ptr + 12));
            packet.Unknown4 = *((uint*)(ptr + 16));
            packet.Unknown5 = *((uint*)(ptr + 20));
            Native.memcpy(packet._firstName, ptr + 24, 16);
            Native.memcpy(packet._lastName, ptr + 40, 16);
            Native.memcpy(packet._thirdName, ptr + 56, 16);
            packet.Model = *((ushort*) (ptr + 72));
            packet.Job = *((ushort*) (ptr + 74));
            packet.AccountId = *((uint*) (ptr + 76));
            Native.memcpy(packet._macAddress, ptr + 80, 12);
            return packet;
        }

        //public static implicit operator byte[](CreatePlayerPacket packet)
        //{
        //    var buffer = new byte[124 + 8];
        //    fixed (byte* ptr = buffer)
        //    {
        //        PacketBuilder.AppendHeader(ptr, buffer.Length, 1001);
        //        *((uint*)(ptr + 4)) = packet.Unknown1;
        //        *((uint*)(ptr + 8)) = packet.Unknown2;
        //        *((uint*)(ptr + 12)) = packet.Unknown3;
        //        *((uint*)(ptr + 16)) = packet.Unknown4;
        //        *((uint*)(ptr + 20)) = packet.Unknown5;
        //        packet.FirstName.CopyTo(ptr + 24);
        //        packet.LastName.CopyTo(ptr + 40);
        //        packet.ThirdName.CopyTo(ptr + 56);
        //        *((ushort*) (ptr + 72)) = packet.Model;
        //        *((ushort*) (ptr + 74)) = packet.Job;
        //        *((uint*) (ptr + 76)) = packet.AccountId;
        //        packet.MacAddress.CopyTo(ptr + 80);
        //    }
        //    return buffer;
        //}
    }
}
