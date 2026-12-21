using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;
namespace Albetros.Game.Packet
{
   
    public unsafe struct PokerScreen
    {
        public PlayerPokerStatus PlayerStatus;
        public TableState TableState;
        public uint TableID;
        public uint SeatID;
        public uint characteruid;
        public static PokerScreen Create(Table table, Player user)
        {
            var packet = new PokerScreen();
            packet.PlayerStatus = PlayerPokerStatus.Normal;
            packet.TableState = table.State;
            packet.TableID = table.ID;
            packet.SeatID = user.PokerSeat;
            packet.characteruid = user.UID;
            return packet;
        }
        public static PokerScreen Create(ushort one, ushort two, uint three, uint four, uint five)
        {
            var packet = new PokerScreen();
            packet.PlayerStatus = (PlayerPokerStatus)one;
            packet.TableState = (TableState)two;
            packet.TableID = three;
            packet.SeatID = four;
            packet.characteruid = five;
            return packet;
        }
        public static implicit operator PokerScreen(byte* ptr)
        {
            var packet = new PokerScreen();
            packet.PlayerStatus = (PlayerPokerStatus)(*((ushort*)(ptr + 4)));
            packet.TableState = (TableState)(*((ushort*)(ptr + 6)));
            packet.SeatID = *((uint*)(ptr + 8));
            packet.TableID = *((uint*)(ptr + 12));
            packet.characteruid = *((uint*)(ptr + 16));
            return packet;
        }
        public static implicit operator byte[](PokerScreen packet)
        {
            var buffer = new byte[20 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2090);
                *((ushort*)(ptr + 4)) = (ushort)packet.PlayerStatus;
                *((ushort*)(ptr + 6)) = (ushort)packet.TableState;
                *((uint*)(ptr + 8)) = packet.SeatID;//Guessing this is Table ID
                *((uint*)(ptr + 12)) = packet.TableID;//Guessing this is Seat ID
                *((uint*)(ptr + 16)) = packet.characteruid;
            }
            return buffer;
        }

    }
}
