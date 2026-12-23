using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Enum;

namespace Albetros.Game.Packet
{
    public unsafe struct NpcReply
    {
        private uint _data1;
        public ushort Data;
        public byte TaskIndex;
        public DialogAction Action;
        public NetStringPacker Strings;

        #region Data1

        public uint TaskId
        {
            get { return _data1; }
            set { _data1 = value; }
        }

        public ushort PositionX
        {
            get { return (ushort)TaskId; }
            set { TaskId = (uint)((PositionY << 16) | value); }
        }

        public ushort PositionY
        {
            get { return (ushort)(TaskId >> 16); }
            set { TaskId = (uint)((value << 16) | PositionX); }
        }

        #endregion


        public static NpcReply Create(byte linkback, DialogAction subtype, string text)
        {
            var packet = new NpcReply();
            packet.Data = 0;
            packet.TaskIndex = linkback;
            packet.Action = subtype;
            packet.Strings = new NetStringPacker();
            packet.Strings.AddString(text);
            return packet;
        }

        // 5987 MsgTaskDialog has a four-byte tick before the legacy dialog fields.
        // Body is 19 + string packer length; footer is owned by transport.
        private static bool TryReadDialogStrings(byte[] frame, int offset, out int stringsEnd)
        {
            stringsEnd = 0;
            if (frame == null || frame.Length < offset + 12 || frame.Length > 1024 ||
                BitConverter.ToUInt16(frame, 0) != frame.Length - 8 ||
                BitConverter.ToUInt16(frame, 2) != 2032 || frame[offset] > 1) return false;
            int end = frame.Length - 8, pos = offset + 1;
            if (frame[offset] == 1)
            {
                if (pos >= end) return false;
                int length = frame[pos++];
                if (length > end - pos) return false;
                for (int i = 0; i < length; i++) if (frame[pos + i] == 0) return false;
                pos += length;
            }
            if (end - pos != 3 || frame[pos] != 0 || frame[pos+1] != 0 || frame[pos+2] != 0)
                return false;
            stringsEnd = pos;
            return true;
        }

        internal static bool TryDecodeNativeAnswer(byte[] frame, out byte option, out string input)
        {
            option = 255;
            input = string.Empty;
            int end;
            if (!TryReadDialogStrings(frame, 16, out end) || frame[15] != (byte)DialogAction.Answer)
                return false;
            option = frame[14];
            if (frame[16] == 1) input = Encoding.Default.GetString(frame, 18, frame[17]);
            return true;
        }

        // A button of the client with its own task number and a name.
        internal static bool TryDecodeNativeTask(byte[] frame, out uint task, out string input)
        {
            task = 0; input = string.Empty; int end;
            if (!TryReadDialogStrings(frame, 16, out end) || frame[15] != (byte)DialogAction.TaskId || frame[16] != 1) return false;
            task = BitConverter.ToUInt32(frame, 8);
            input = Encoding.Default.GetString(frame, 18, frame[17]);
            return true;
        }

        // The answer to a question of the server with OK and Cancel (Popup). The original takes it like the answer to an NPC.
        internal static bool TryDecodeNativeInvitation(byte[] frame, out byte option)
        {
            option = 255;
            int end;
            if (!TryReadDialogStrings(frame, 16, out end) || frame[15] != (byte)DialogAction.Popup) return false;
            option = frame[14];
            return true;
        }

        internal static byte[] EncodeNativeDialog(byte[] legacy, uint tick)
        {
            int end;
            if (!TryReadDialogStrings(legacy, 12, out end) || legacy.Length > 1020) return null;
            var action = (DialogAction)legacy[11];
            if (action != DialogAction.Text && action != DialogAction.Link && action != DialogAction.Edit &&
                action != DialogAction.Pic && action != DialogAction.ListLine && action != DialogAction.Popup &&
                action != DialogAction.Create && action != DialogAction.PatchNotes) return null;
            var frame = new byte[legacy.Length + 4];
            Buffer.BlockCopy(BitConverter.GetBytes((ushort)(frame.Length - 8)), 0, frame, 0, 2);
            Buffer.BlockCopy(legacy, 2, frame, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(tick), 0, frame, 4, 4);
            Buffer.BlockCopy(legacy, 4, frame, 8, end - 4);
            return frame;
        }


        public static implicit operator NpcReply(byte* ptr)
        {
            var packet = new NpcReply();
            packet.TaskId = *((uint*)(ptr + 4));
            packet.Data = *((ushort*)(ptr + 8));
            packet.TaskIndex = *(ptr + 10);
            packet.Action = *((DialogAction*)(ptr + 11));
            packet.Strings = new NetStringPacker(ptr + 12);
            return packet;
        }

        public static implicit operator byte[](NpcReply packet)
        {
            var buffer = new byte[12 + 3 + packet.Strings.Length + 8];
            fixed (byte* ptr = buffer)
            {
                PacketBuilder.AppendHeader(ptr, buffer.Length, 2032);
                *((uint*)(ptr + 4)) = packet.TaskId;
                *((ushort*)(ptr + 8)) = packet.Data;
                *(ptr + 10) = packet.TaskIndex;
                *((DialogAction*)(ptr + 11)) = packet.Action;
                PacketBuilder.AppendNetStringPacker(ptr + 12, packet.Strings);
            }
            return buffer;
        }
    }
}
