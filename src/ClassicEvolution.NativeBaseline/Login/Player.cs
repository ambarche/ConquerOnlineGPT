using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Albetros.Core;
using Albetros.Core.Network;
using Albetros.Encryption;

namespace Albetros.Login
{
    public sealed class Player : ISecureClient, IClientWrapper
    {
        public const int BaseReceiveBufferSize = 512;
        public const int BaseSendBufferSize = 4096;

        public Socket Client { get; private set; }
        public byte[] ReceiveBuffer { get; private set; }
        public IConquerCipher Cryptographer { get; private set; }
        public int PasswordSeed = 0;
        public string Username, Password = "";
        public uint UID = 0;
        public uint Hash = 0;
        public byte Permission = 0;
        private byte[] SendBuffer;
        public Account Account;
        internal Native5987Session NativeSession;
        internal uint NativeAccountId;
        internal bool NativeAttempt;

        public bool UseThreading { get; set; }

        public Player(Socket client)

        {
            Client = client;
            Cryptographer = new LoginCipher();
            ReceiveBuffer = new byte[BaseReceiveBufferSize];
            SendBuffer = new byte[BaseSendBufferSize];
        }

        private static int nextTraceId;
        private static int traceTotal;
        private readonly int traceId = System.Threading.Interlocked.Increment(ref nextTraceId);
        private int traceCount;
        // Numeric metadata only; no packet bodies, seed values, accounts or passwords.
        internal void TraceLogin(string phase, int first, int second)
        {
            if (System.Threading.Interlocked.Increment(ref traceCount) > 16) return;
            if (System.Threading.Interlocked.Increment(ref traceTotal) > 256) return;
            try { Console.WriteLine("LOGIN_TRACE id={0} phase={1} a={2} b={3}", traceId, phase, first, second); }
            catch (System.IO.IOException) { }
            catch (ObjectDisposedException) { }
        }

        private readonly object receiveGate = new object();
        private readonly byte[] pendingLoginFrame = new byte[BaseReceiveBufferSize];
        private int pendingLoginBytes;
        private bool receiveClosed;

        // Decrypt each TCP byte once, then dispatch only complete bounded frames.
        internal bool ReceiveLoginFrames(byte[] chunk, Func<byte[], bool> dispatch)
        {
            if (chunk == null) throw new ArgumentNullException("chunk");
            if (dispatch == null) throw new ArgumentNullException("dispatch");
            lock (receiveGate)
            {
                if (receiveClosed)
                {
                    Array.Clear(chunk, 0, chunk.Length);
                    return false;
                }
                if (chunk.Length > 0) TraceLogin("rx_bytes", chunk.Length, pendingLoginBytes);
                try
                {
                    lock (Cryptographer)
                        Cryptographer.Decrypt(chunk, chunk.Length);
                    int offset = 0;
                    while (offset < chunk.Length)
                    {
                        int target = 4;
                        if (pendingLoginBytes >= 4)
                        {
                            target = pendingLoginFrame[0] | (pendingLoginFrame[1] << 8);
                            if (target < 4 || target > BaseReceiveBufferSize)
                                return CloseReceive();
                        }
                        int take = Math.Min(target - pendingLoginBytes, chunk.Length - offset);
                        Buffer.BlockCopy(chunk, offset, pendingLoginFrame, pendingLoginBytes, take);
                        pendingLoginBytes += take;
                        offset += take;
                        if (pendingLoginBytes < 4) continue;
                        int length = pendingLoginFrame[0] | (pendingLoginFrame[1] << 8);
                        if (length < 4 || length > BaseReceiveBufferSize)
                        {
                            TraceLogin("invalid_length", length, pendingLoginBytes);
                            return CloseReceive();
                        }
                        if (pendingLoginBytes != length) continue;
                        var frame = new byte[length];
                        Buffer.BlockCopy(pendingLoginFrame, 0, frame, 0, length);
                        Array.Clear(pendingLoginFrame, 0, length);
                        pendingLoginBytes = 0;
                        try
                        {
                            TraceLogin("rx_frame", BitConverter.ToUInt16(frame, 2), frame.Length);
                            if (!dispatch(frame) || receiveClosed) return CloseReceive();
                        }
                        finally { Array.Clear(frame, 0, frame.Length); }
                    }
                    return true;
                }
                catch
                {
                    CloseReceive();
                    throw;
                }
                finally { Array.Clear(chunk, 0, chunk.Length); }
            }
        }

        private bool CloseReceive()
        {
            receiveClosed = true;
            pendingLoginBytes = 0;
            Array.Clear(pendingLoginFrame, 0, pendingLoginFrame.Length);
            NativeSession = null;
            NativeAccountId = 0;
            return false;
        }

        // Local transport bound, not a claim about the 5987 wire layout.
        private static void ValidateSendLength(int length)
        {
            if (length <= 0 || length > BaseSendBufferSize)
                throw new ArgumentOutOfRangeException("length");
        }

        public void Send(byte[] packet, int length)
        {
            if (packet == null) throw new ArgumentNullException("packet");
            ValidateSendLength(length);
            if (length > packet.Length) throw new ArgumentException("Packet shorter than length");
            lock (SendBuffer)
            {
                try
                {
                    Buffer.BlockCopy(packet, 0, SendBuffer, 0, length);
                    EncryptAndSend(length);
                }
                finally { Array.Clear(SendBuffer, 0, length); }
            }
        }

        public unsafe void Send(void* packet, int length)
        {
            if (packet == null) throw new ArgumentNullException("packet");
            ValidateSendLength(length);
            lock (SendBuffer)
            {
                try
                {
                    Marshal.Copy(new IntPtr(packet), SendBuffer, 0, length);
                    EncryptAndSend(length);
                }
                finally { Array.Clear(SendBuffer, 0, length); }
            }
        }

        private void EncryptAndSend(int length)
        {
            lock (Cryptographer)
            {
                Cryptographer.Encrypt(SendBuffer, length);
                int total = 0;
                while (total < length)
                {
                    int sent = Client.Send(SendBuffer, total, length - total, SocketFlags.None);
                    if (sent <= 0) throw new SocketException((int)SocketError.ConnectionReset);
                    total += sent;
                }
                TraceLogin("tx_bytes", length, total);
            }
        }

        // EOF, socket errors and explicit rejection share the terminal receive state.
        internal void CloseLoginState()
        {
            lock (receiveGate)
                CloseReceive();
        }

        public void Disconnect()
        {
            try { CloseLoginState(); }
            finally { Client.Close(); }
        }
    }
}
