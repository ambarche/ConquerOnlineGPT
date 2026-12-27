using System;
using Albetros.Core;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct DataPacket
    {
        public uint Id;
        public uint Data1;
        public uint Data2;
        public uint Timestamp;
        public DataAction Action;
        public ushort Direction;
        public uint Data3;
        public uint Data4;
        public uint Data5;
        public byte Data6;

        #region Data1

        /// <summary>
        /// Offset [8/0x08]
        /// </summary>
        public ushort Data1Low
        {
            get { return (ushort)Data1; }
            set { Data1 = (uint)((Data1High << 16) | value); }
        }

        /// <summary>
        /// Offset [10/0x0a]
        /// </summary>
        public ushort Data1High
        {
            get { return (ushort)(Data1 >> 16); }
            set { Data1 = (uint)((value << 16) | Data1Low); }
        }

        #endregion

        #region Data2

        /// <summary>
        /// Offset [12/0x0c]
        /// </summary>
        public ushort Data2Low
        {
            get { return (ushort)Data2; }
            set { Data2 = (uint)((Data2High << 16) | value); }
        }

        /// <summary>
        /// Offset [14/0x0e]
        /// </summary>
        public ushort Data2High
        {
            get { return (ushort)(Data2 >> 16); }
            set { Data2 = (uint)((value << 16) | Data2Low); }
        }

        #endregion

        #region Data3

        /// <summary>
        /// Offset [24/0x18]
        /// </summary>
        public ushort Data3Low
        {
            get { return (ushort)Data3; }
            set { Data3 = (uint)((Data3High << 16) | value); }
        }

        /// <summary>
        /// Offset [26/0x1a]
        /// </summary>
        public ushort Data3High
        {
            get { return (ushort)(Data3 >> 16); }
            set { Data3 = (uint)((value << 16) | Data3Low); }
        }

        #endregion

        #region Data4

        /// <summary>
        /// Offset [28/0x1c]
        /// </summary>
        public ushort Data4Low
        {
            get { return (ushort)Data4; }
            set { Data4 = (uint)((Data4High << 16) | value); }
        }

        /// <summary>
        /// Offset [30/0x1e]
        /// </summary>
        public ushort Data4High
        {
            get { return (ushort)(Data4 >> 16); }
            set { Data4 = (uint)((value << 16) | Data4Low); }
        }

        #endregion

        #region Data5

        /// <summary>
        /// Offset [32/0x20]
        /// </summary>
        public ushort Data5Low
        {
            get { return (ushort)Data5; }
            set { Data5 = (uint)((Data5High << 16) | value); }
        }

        /// <summary>
        /// Offset [34/0x32]
        /// </summary>
        public ushort Data5High
        {
            get { return (ushort)(Data5 >> 16); }
            set { Data5 = (uint)((value << 16) | Data5Low); }
        }

        #endregion
        public static byte[] GeneralDataA(uint UID, uint A, uint B, uint C, ushort Type, ushort E, ushort X, ushort Y)
        {
            byte[] Packet = new byte[8 + 45];
            Packets.WriteUInt16(45, 0, Packet);
            Packets.WriteUInt16(10010, 2, Packet);
            Packets.WriteUInt32(UID, 4, Packet);
            Packets.WriteUInt32(A, 8, Packet);
            Packets.WriteUInt32(B, 12, Packet);
            Packets.WriteUInt32(C, 16, Packet);
            Packets.WriteUInt16(Type, 20, Packet);
            Packets.WriteUInt16(E, 22, Packet);
            Packets.WriteUInt16(X, 24, Packet);
            Packets.WriteUInt16(Y, 26, Packet);
            Packets.WriteUInt32(0, 28, Packet);
            Packets.WriteUInt32(0, 32, Packet);
            Packets.WriteByte(0, 36, Packet);
            return Packet;
        }
        public DataPacket (DataAction action)
        {
            Id = 0;
            Data1 = 0;
            Data2 = 0;
            Timestamp = (uint)Environment.TickCount;
            Action = action;
            Data3 = 0;
            Data4 = 0;
            Data5 = 0;
            Data6 = 0;
            Direction = 0;
        }

        public static DataPacket Create(uint id, DataAction action, uint data1, uint data2, uint data3, ushort data4, ushort data5, uint data6, byte data7)
        {
            return new DataPacket
                       {
                           Id = id,
                           Data1 = data1,
                           Data2 = data2,
                           Timestamp = (uint)Environment.TickCount,//SystemTime.Now,
                           Action = action,
                           Data3 = data3,
                           Data4Low = data4,
                           Data4High = data5,
                           Data5 = data6,
                           Data6 = data7
                       };
        }

        public static DataPacket Create(uint id, DataAction action, uint data1, uint data2, uint data3, uint data4, uint data5, byte data6)
        {
            return new DataPacket
                       {
                           Id = id,
                           Data1 = data1,
                           Data2 = data2,
                           Timestamp =  (uint)Environment.TickCount, //SystemTime.Now,
                           Action = action,
                           Data3 = data3,
                           Data4 = data4,
                           Data5 = data5,
                           Data6 = data6
                       };
        }

        // Pinned 5987 MsgAction constructor and Canyon reference: fixed body 42,
        // extra tick at +4, action at +24; string-count byte at +41.
        internal static bool TryDecodeNativeLogin(byte[] frame, uint authenticatedUid, out DataPacket result)
        {
            result = new DataPacket();
            if (authenticatedUid == 0 || frame == null || frame.Length != 50 ||
                BitConverter.ToUInt16(frame, 0) != 42 || BitConverter.ToUInt16(frame, 2) != 10010 ||
                frame[41] != 0) return false;
            ushort action = BitConverter.ToUInt16(frame, 24);
            if ((action < 74 || action > 78) && action != 96) return false;
            // 5987 0x529AFD..0x529BBE builds the list with IDs 0..9. The key
            // (0x5298C6) and menu (0x529854) both send via 0x5297DB.
            if (action == 96 && BitConverter.ToUInt32(frame, 12) > 9) return false;
            result.Id = authenticatedUid;
            result.Data1 = BitConverter.ToUInt32(frame, 12);
            result.Data2 = BitConverter.ToUInt32(frame, 16);
            result.Timestamp = BitConverter.ToUInt32(frame, 20);
            result.Action = (DataAction)action;
            result.Direction = BitConverter.ToUInt16(frame, 26);
            result.Data3 = BitConverter.ToUInt32(frame, 28);
            result.Data4 = BitConverter.ToUInt32(frame, 32);
            result.Data5 = BitConverter.ToUInt32(frame, 36);
            result.Data6 = frame[40];
            return true;
        }

        // Native 5987 jump constructor 0x750C27, callers 0x693846/0x7A12E0.
        // Native 78 reply triggers 97 (0x75156B); 97 reply triggers 251
        // (0x751A3B / 0x750A97); 251 request constructor has no UID.
        internal static bool TryDecodeNativeCompletion(byte[] frame, uint uid, out ushort action)
        {
            action = 0;
            if (uid == 0 || frame == null || frame.Length != 50 ||
                BitConverter.ToUInt16(frame, 0) != 42 ||
                BitConverter.ToUInt16(frame, 2) != 10010 || frame[41] != 0) return false;
            ushort candidate = BitConverter.ToUInt16(frame, 24);
            uint wireUid = BitConverter.ToUInt32(frame, 8);
            if (candidate == 97 || candidate == 132)
            {
                if (wireUid != uid) return false;
            }
            else if (candidate == 251)
            {
                if (wireUid != 0 && wireUid != uid) return false;
            }
            else return false;
            action = candidate;
            return true;
        }

        internal static bool TryDecodeNativeJump(byte[] frame, uint uid, out DataPacket result)
        {
            result = new DataPacket();
            if (uid == 0 || frame == null || frame.Length != 50 ||
                BitConverter.ToUInt16(frame, 0) != 42 || BitConverter.ToUInt16(frame, 2) != 10010 ||
                BitConverter.ToUInt32(frame, 8) != uid || BitConverter.ToUInt16(frame, 24) != 137 ||
                BitConverter.ToUInt16(frame, 26) > 7 || frame[41] != 0) return false;
            result = new DataPacket(DataAction.Jump) { Id = uid,
                Data1 = BitConverter.ToUInt32(frame, 12), Timestamp = BitConverter.ToUInt32(frame, 20),
                Direction = BitConverter.ToUInt16(frame, 26), Data3 = BitConverter.ToUInt32(frame, 28) };
            return true;
        }

        // Native receiver 0x751E33 -> 0x751EFF reads correction X/Y at +28/+30.
        internal static DataPacket CreateNativePositionCorrection(uint uid, uint map, ushort x, ushort y, ushort direction)
        {
            return new DataPacket(DataAction.Kickback) { Id = uid, Data4 = map,
                Data3Low = x, Data3High = y, Direction = direction };
        }

        // Native caller 0x694296 -> 0x750910 supplies action 161 and bool command.
        // Pinned 5987 revive caller 0x682F76..0x682F8B -> 0x750910.
        // Data1 contains mode; only ordinary city revival (0) is enabled.
        internal static bool TryDecodeNativeCityRevive(byte[] frame, uint uid)
        {
            return uid != 0 && frame != null && frame.Length == 50 &&
                BitConverter.ToUInt16(frame, 0) == 42 && BitConverter.ToUInt16(frame, 2) == 10010 &&
                BitConverter.ToUInt32(frame, 8) == uid && BitConverter.ToUInt16(frame, 24) == 94 &&
                BitConverter.ToUInt32(frame, 12) == 0 && BitConverter.ToUInt16(frame, 26) == 0 &&
                BitConverter.ToUInt32(frame, 28) == 0 && frame[41] == 0;
        }

        // Ordinary requests in the world, builders 0x750910 and 0x750C27. The rest of the handler is the original one.
        internal static bool TryDecodeNativeWorldAction(byte[] frame, uint uid, out DataPacket result)
        {
            result = new DataPacket();
            if (uid == 0 || frame == null || frame.Length != 50 ||
                BitConverter.ToUInt16(frame, 0) != 42 || BitConverter.ToUInt16(frame, 2) != 10010 ||
                BitConverter.ToUInt32(frame, 8) != uid || BitConverter.ToUInt16(frame, 26) > 7) return false;
            var action = (DataAction)BitConverter.ToUInt16(frame, 24);
            switch (action)
            {
                case DataAction.ChangeFace:
                    // CDlgVipFace 0x5BA2C0 -> 0x750910, unlike ordinary portraits (0x683041).
                    if(BitConverter.ToUInt16(frame,26)!=1 || BitConverter.ToUInt32(frame,28)!=0 ||
                        BitConverter.ToUInt32(frame,12)>ushort.MaxValue) return false;
                    break;
                case DataAction.ChangeDirection: case DataAction.ChangeAction: case DataAction.ChangeMap:
                case DataAction.QueryEquipment: case DataAction.QueryFriendEquip:
                case DataAction.AbortTransform: case DataAction.EndFly:
                case DataAction.CreateBooth: case DataAction.GetSurroundings: break; // the second only when the own booth is closed (0x777676)
                default: return false;
            }
            result = new DataPacket(action) { Id = uid, Data1 = BitConverter.ToUInt32(frame, 12),
                Timestamp = BitConverter.ToUInt32(frame, 20), Direction = BitConverter.ToUInt16(frame, 26),
                Data3 = BitConverter.ToUInt32(frame, 28) };
            return true;
        }

        internal static bool TryDecodeNativeAway(byte[] frame, uint uid, out bool away)
        {
            away = false;
            if (uid == 0 || frame == null || frame.Length != 50 ||
                BitConverter.ToUInt16(frame, 0) != 42 || BitConverter.ToUInt16(frame, 2) != 10010 ||
                BitConverter.ToUInt32(frame, 8) != uid || BitConverter.ToUInt16(frame, 24) != 161 ||
                frame[41] != 0 || BitConverter.ToUInt32(frame, 12) > 1) return false;
            away = BitConverter.ToUInt32(frame, 12) == 1;
            return true;
        }

        internal static byte[] EncodeNativeFixedAction(byte[] legacy)
        {
            // GeneralDataA of the original writes the same fields into 45 bytes instead of 37; a monster that comes back
            // is announced with it (action 134), and unconverted the client read its X as the action.
            if (legacy == null || !(legacy.Length == 45 && BitConverter.ToUInt16(legacy, 0) == 37 ||
                legacy.Length == 53 && BitConverter.ToUInt16(legacy, 0) == 45) || BitConverter.ToUInt16(legacy, 2) != 10010)
                return legacy;
            var frame = new byte[50];
            frame[0] = 42;
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(legacy, 16, frame, 4, 4);
            Buffer.BlockCopy(legacy, 4, frame, 8, 33);
            // Player.Send writes the server footer after conversion.
            return frame;
        }

        public static implicit operator DataPacket(byte* ptr)
        {
            var packet = new DataPacket();
            packet.Id = *((uint*) (ptr + 4));
            packet.Data1 = *((uint*) (ptr + 8));
            packet.Data2 = *((uint*) (ptr + 12));
            packet.Timestamp = *((SystemTime*) (ptr + 16));
            packet.Action = *((DataAction*)(ptr + 20));
            packet.Direction = *((ushort*)(ptr + 22));
            packet.Data3 = *((uint*) (ptr + 24));
            packet.Data4 = *((uint*) (ptr + 28));
            packet.Data5 = *((uint*) (ptr + 32));
            packet.Data6 = *(ptr + 36);
            return packet;
        }

        public static implicit operator byte[](DataPacket packet)
        {
            var buffer = new byte[37 + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 10010);
                *((uint*) (ptr + 4)) = packet.Id;
                *((uint*) (ptr + 8)) = packet.Data1;
                *((uint*) (ptr + 12)) = packet.Data2;
                *((uint*)(ptr + 16)) = packet.Timestamp;
                *((DataAction*) (ptr + 20)) = packet.Action;
                *((ushort*)(ptr + 22)) = packet.Direction;
                *((uint*)(ptr + 24)) = packet.Data3;
                *((uint*) (ptr + 28)) = packet.Data4;
                *((uint*) (ptr + 32)) = packet.Data5;
                *(ptr + 36) = packet.Data6;
            }
            return buffer;
        }
    }
}
