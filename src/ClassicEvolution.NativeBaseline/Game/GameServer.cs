using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Network;
using Albetros.Core.Packets;
using Albetros.Encryption;
using System.Net;
using System.Net.Sockets;
using MySqlHandler;

namespace Albetros.Game
{
    public unsafe sealed class GameServer : AsyncServer
    {
        #region Remove this when we have a simpler method for writing the seal. I was feeling lazy <_<
        public static void WriteString(string arg, int offset, byte[] buffer)
        {
            try
            {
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
                Kernel.WriteLine(e);

            }
        }
        #endregion
        public GameServer()
            : base(Core.Common.GamePort, Kernel.ListenAddress((string)Kernel.Config["Game.IP"]))
        {
            // init events
        }
        public override bool OnClientConnect(ref IClientWrapper client)
        {
            if (!Kernel.TryEnterWorldActivity()) return false;
            try { return ConnectCore(ref client); }
            finally { Kernel.ExitWorldActivity(); }
        }
        private bool ConnectCore(ref IClientWrapper client)
        {
            try
            {               
                client = new Player(client.Client);
                Player user = client as Player;
                user.TraceHandshake("tcp_accept");
                var keyPacket = user.DHKeySequence.CreateServerKeyPacket();
                user.TraceHandshake("dh_generated", keyPacket.Length);
                user.Send(keyPacket);
            }
            catch (Exception E) { Console.WriteLine("GAME_HANDSHAKE phase=connect_error type=" + Albetros.Game.Kernel.Failure(E)); }
            return true;
        }
        public override void OnPacketReceive(IClientWrapper client, byte[] buffer)
        {
            var player = client as Player;
            if (player != null && player.UsesNative5987Game)
                Kernel.RunNativeReceive(() => ReceiveCore(client, buffer));
            else
                Kernel.RunWorldActivity(() => ReceiveCore(client, buffer));
        }
        private void ReceiveCore(IClientWrapper client, byte[] buffer)
        {
            try
            {
                Player user = client as Player;
                if (user.Client.Connected)
                    user.Receive(buffer);
                else
                    OnError(client, new Exception("Client is not connected"));
            }
            catch (Exception P)
            {
                var failed = client as Player; if (failed != null) failed.TraceHandshake("receive_error"); Console.WriteLine("GAME_HANDSHAKE phase=receive_exception type=" + Albetros.Game.Kernel.Failure(P));
            }
        }
        public override void OnError(IClientWrapper client, Exception e)
        {
            Kernel.RunWorldActivity(() => ErrorCore(client, e));
        }
        private void ErrorCore(IClientWrapper client, Exception e)
        {
            if (!(client is Player))
                return;
            Player user = client as Player;
            user.StopPasswordWatch();
            Kernel.SessionLifecycle.EndCreation(user.UID, user);
            if (!user.FinishedLogin) user.TraceHandshake("socket_closed", user.Exchanging ? 1 : 0, user.UID == 0 ? 0 : 1); Player registered;
            if (user.UID == 0 || !Kernel.Clients.TryGetValue(user.UID, out registered) || !object.ReferenceEquals(user, registered))
                return; // Unregistered creation/rejected sockets do not own world state.
            user.Disconnect(user.FinishedLogin);
            //perform cleanup actions/db save
            Kernel.WriteLine("Client disconnection");
        }
    }
}
