using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Globalization;

namespace Albetros.Game
{
    public partial class Packets
    { public static ulong ReadUInt64(byte[] Data, int Pos)
        {
            if (Data.Length < Pos + 7)
                return 0;
            return (ulong)BitConverter.ToInt64(Data, Pos);
        }
        public static uint ReadUInt32(byte[] Data, int Pos)
        {
            if (Data.Length < Pos + 3)
                return 0;
            return (uint)BitConverter.ToInt32(Data, Pos);
        }
        public static ushort ReadUInt16(byte[] Data, int Pos)
        {
            if (Data.Length < Pos + 1)
                return 0;
            return (ushort)BitConverter.ToInt16(Data, Pos);
        }
        public static byte ReadByte(byte[] Data, int Pos)
        {
            if (Data.Length < Pos)
                return 0;
            return Data[Pos];
        }
        public static byte[] ReadBytes(byte[] Data, int Pos, int Length)
        {
            byte[] value = new byte[Length];
            if (Data.Length >= Pos + Length) 
                Buffer.BlockCopy(Data, Pos, value, 0, Length);
            return value;
        }
        public static string ReadString(byte[] data, int startloc, int length)
        {
            return Encoding.ASCII.GetString(ReadBytes(data, startloc, length));
        }
        private static string StrHexToAnsi(string StrHex)
        {
            string[] Data = StrHex.Split(new char[] { ' ' });
            string Ansi = "";
            foreach (string tmpHex in Data)
            {
                if (tmpHex != "")
                {
                    byte ByteData = byte.Parse(tmpHex, NumberStyles.HexNumber);
                    if ((ByteData >= 32) & (ByteData <= 126))
                    {
                        Ansi = Ansi + ((char)(ByteData)).ToString();
                    }
                    else
                    {
                        Ansi = Ansi + ".";
                    }
                }
            }
            return Ansi;
        }
        static public object Dump(byte[] Bytes)
        {
            string Hex = "";
            foreach (byte b in Bytes)
            {
                Hex = Hex + b.ToString("X2") + " ";
            }
            string Out = "";
            while (Hex.Length != 0)
            {
                int SubLength = 0;
                if (Hex.Length >= 48)
                {
                    SubLength = 48;
                }
                else
                {
                    SubLength = Hex.Length;
                }
                string SubString = Hex.Substring(0, SubLength);
                int Remove = SubString.Length;
                SubString = SubString.PadRight(60, ' ') + StrHexToAnsi(SubString);
                Hex = Hex.Remove(0, Remove);
                Out = Out + SubString + "\r\n";
            }
            return Out;
        }
        public static void WriteStringWithLength(string arg, int offset, byte[] buffer)
        {
            try
            {
                buffer[offset] = (byte)arg.Length;
                offset++;
                ushort i = 0;
                while (i < arg.Length)
                {
                    buffer[(ushort)(i + offset)] = (byte)arg[i];
                    i = (ushort)(i + 1);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
        public static void WriteString(string arg, int offset, byte[] buffer)
        {
            try
            {
                if (buffer != null)
                    if (buffer.Length >= offset + arg.Length)
                    {
                        unsafe
                        {
#if UNSAFE
                    fixed (byte* Buffer = buffer)
                    {
                        ushort i = 0;
                        while (i < arg.Length)
                        {
                            *((byte*)(Buffer + offset + i)) = (byte)arg[i];
                            i++;
                        }
                    }
#else
                            ushort i = 0;
                            while (i < arg.Length)
                            {
                                buffer[(ushort)(i + offset)] = (byte)arg[i];
                                i = (ushort)(i + 1);
                            }
#endif
                        }
                    }
            }
            catch (Exception e)
            {
                Console.WriteLine(e.ToString());
            }
        }
        public static void WriteBool(bool Value, int offset, byte[] buffer)
        {
            try
            {
                if (Value)
                    buffer[offset] = (byte)(1);
                else
                    buffer[offset] = (byte)(0);
            }
            catch (Exception e)
            {
                Console.WriteLine("offset: " + offset + " value " + Value);
                Console.WriteLine(e);
            }

        }
        public static void WriteByte(byte arg, int offset, byte[] buffer)
        {
            try
            {
                buffer[offset] = (byte)(arg);
            }
            catch (Exception e)
            {
                Console.WriteLine("offset: " + offset + " value " + arg);
                Console.WriteLine(e);
            }
        }
        public static void WriteUInt16(ushort arg, int offset, byte[] buffer)
        {
            try
            {
                if (buffer.Length >= offset + sizeof(ushort))
                {
                    unsafe
                    {
#if UNSAFE
                    fixed (byte* Buffer = buffer)
                    {
                        *((ushort*)(Buffer + offset)) = arg;
                    }
#else
                        buffer[offset] = (byte)(arg);
                        buffer[offset + 1] = (byte)(arg >> 8);
#endif
                    }
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
        public static void WriteUInt32(uint arg, int offset, byte[] buffer)
        {
            try
            {
                if (buffer.Length >= offset + sizeof(uint))
                {
                    unsafe
                    {
#if UNSAFE
                    fixed (byte* Buffer = buffer)
                    {
                        *((uint*)(Buffer + offset)) = arg;
                    }
#else
                        buffer[offset] = (byte)(arg);
                        buffer[offset + 1] = (byte)(arg >> 8);
                        buffer[offset + 2] = (byte)(arg >> 16);
                        buffer[offset + 3] = (byte)(arg >> 24);
#endif
                    }
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
        public static void WriteUInt64(ulong arg, int offset, byte[] buffer)
        {
            try
            {
                if (buffer.Length >= offset + sizeof(ulong))
                {
                    unsafe
                    {
#if UNSAFE
                    fixed (byte* Buffer = buffer)
                    {
                        *((ulong*)(Buffer + offset)) = arg;
                    }
#else
                        buffer[offset] = (byte)(arg);
                        buffer[offset + 1] = (byte)(arg >> 8);
                        buffer[offset + 2] = (byte)(arg >> 16);
                        buffer[offset + 3] = (byte)(arg >> 24);
                        buffer[offset + 4] = (byte)(arg >> 32);
                        buffer[offset + 5] = (byte)(arg >> 40);
                        buffer[offset + 6] = (byte)(arg >> 48);
                        buffer[offset + 7] = (byte)(arg >> 56);
#endif
                    }
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
        public static void WriteStringList(List<string> arg, int offset, byte[] buffer)
        {
            try
            {
                buffer[offset] = (byte)arg.Count;
                offset++;
                foreach (string str in arg)
                {
                    buffer[offset] = (byte)str.Length;
                    WriteString(str, offset + 1, buffer);
                    offset += str.Length + 1;
                }
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
            }
        }
    }
}
