using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Albetros.Core.Database;
using Albetros.Core.Enum;
using Albetros.Core.Network;
using Albetros.Core.Packets;
using Albetros.Core.Packets.Login;
using Albetros.Game;

namespace Albetros.Login
{
    public unsafe sealed class LoginServer : AsyncServer
    {
        public static uint NextLoginKey = 0; private static readonly bool Native5987LiveEnabled = String.Equals(Environment.GetEnvironmentVariable("ALBETROS_NATIVE5987_ENABLED"), "1", StringComparison.Ordinal);
        public LoginServer(int p)
            : base(p, Albetros.Game.Kernel.ListenAddress((string)Kernel.Config["Game.IP"]))
        {
            // init events
        }
        public LoginServer(int p, string address)
            : base(p, address)
        {
        }
        public override bool OnClientConnect(ref IClientWrapper client)
        {
            try
            {
                client = new Player(client.Client);
                //TODO: Add ipban/connection limit/ddos protection 
                Player user = client as Player;
                user.PasswordSeed = new Random().Next(100000, 90000000);
                PasswordSeedPacket seed = new PasswordSeedPacket(user.PasswordSeed);
                user.TraceLogin("connect", 0, 0);
                user.Send(&seed, seed.Size);
                user.TraceLogin("seed_sent", 1059, seed.Size);
                return true;
            }
            catch (Exception error)
            {
                // Let AsyncServer close the accepted socket; never receive after failed seed setup.
                Console.WriteLine("LOGIN_CONNECT_ERROR " + Albetros.Game.Kernel.Failure(error));
                return false;
            }
        }
        public override void OnPacketReceive(IClientWrapper client, byte[] buffer)
        {
            var user = client as Player;
            if (user == null) return;
            try
            {
                if (!user.ReceiveLoginFrames(buffer, frame =>
                {
                    ProcessLoginFrame(user, frame);
                    return user.Client.Connected;
                }))
                    user.Disconnect();
            }
            catch (Exception error)
            {
                Console.WriteLine("LOGIN_RECEIVE_ERROR " + Albetros.Game.Kernel.Failure(error));
                user.Disconnect();
            }
        }

        private void ProcessLoginFrame(Player user, byte[] buffer)
        {
                switch (BitConverter.ToUInt16(buffer, 2))
                {
                    // Observed native 5987 request: 1542 / 312 bytes. Challenge and redirect are not qualified.
                    // Fail closed explicitly instead of silently waiting; never fall back to legacy password parsing.
                    case Native5987Frames.AccountRequestId:
                        if (!Native5987LiveEnabled) { user.TraceLogin(buffer.Length == 312 ? "native_gate_closed" : "native_invalid_length",1542,buffer.Length); user.Disconnect(); return; }
                        StartNative(user, buffer); return;
                    case Native5987Frames.ProofId:
                        if (!Native5987LiveEnabled) { user.Disconnect(); return; }
                        FinishNative(user, buffer); return;
                    case 1060:
                    case 1086://auth request
                        if (user.NativeAttempt) { user.Disconnect(); return; }
                        if (buffer.Length < 148)
                        {
                            user.Disconnect();
                            return;
                        }
                        //TODO: Convert to using a struct like your other packets.
                        //I would really like to be reading this packet in a more efficient way but again... wasn't sure on how to read strings with junkdata seperating them using the way you were..
                        //if you have time at some point I'd love a proper rundown of how to use them. I'm slowly understanding them though.
                        user.Username = Encoding.ASCII.GetString(Kernel.ReadByteArray(buffer, 4, 16)).TrimEnd('\0');
                        var passwordArray = Kernel.ReadByteArray(buffer, 132, 16);
                        var legacyRandom = new Encryption.LegacyRandom(user.PasswordSeed);
                        var rc5Key = new byte[16];
                        for (var i = 0; i < 16; i++) rc5Key[i] = (byte)legacyRandom.Next();
                        var password = Encoding.ASCII.GetString((new Encryption.ConquerPasswordCryptographer(user.Username).Decrypt(new Encryption.RC5(rc5Key).Decrypt(passwordArray), 16))).TrimEnd('\0');
                        //password decryption working. NOTE: Numpad chars need shifting. I put in a temporary fix here but it can be changed later easily enough.

                        var account = ServerDatabase.Context.Accounts.GetByName(user.Username);
                        //Database.PullPlayerLogin(user);//simple way to pull DATABASE password to check vs this one and permission settings/uid incase of login                    

                        //If you have time at some point a basic example would REALLY help. 

                        //simple example posted a while ago by impulse on how to handle numpad characters which do not decrypt correctly. I'm assuming it's due to the C#/C++ differences in how this stuff is handled?
                        var noNumPadNumbers = string.Empty;
                        foreach (var c in password)
                        {
                            switch (c)
                            {
                                case '-': noNumPadNumbers += '0'; break;
                                case '#': noNumPadNumbers += '1'; break;
                                case '(': noNumPadNumbers += '2'; break;
                                case '"': noNumPadNumbers += '3'; break;
                                case '%': noNumPadNumbers += '4'; break;
                                case '\f': noNumPadNumbers += '5'; break;
                                case '\'': noNumPadNumbers += '6'; break;
                                case '$': noNumPadNumbers += '7'; break;
                                case '&': noNumPadNumbers += '8'; break;
                                case '!': noNumPadNumbers += '9'; break;
                                default: noNumPadNumbers += c; break;
                            }
                        }
                        password = noNumPadNumbers;
                        // Do not log credentials.
                        var response = AuthResponsePacket.Create();//set up blank/invalid info response

                        if (account == null)
                        {
                            response.Key = AuthResponsePacket.RESPONSE_INVALID_ACCOUNT;
                            SendAuthResponse(user, response);
                            user.Disconnect();
                            return;
                        }
                        if (account.Permission == PlayerPermission.Banned)
                        {
                            response.Key = AuthResponsePacket.RESPONSE_BANNED; //banned
                        }
                        else if (CanAuthenticate(account, password))
                        {
                            uint token;
                            if (!Game.Kernel.Clients.ContainsKey(account.UID) &&
                                ServerDatabase.Context.Accounts.TryIssueHandoff(account, out token))
                            {
                                response.Key = account.UID;
                                response.UID = token;
                                response.Port = Core.Common.GamePort;
                                response.IPAddress = Albetros.Game.Kernel.ListenAddress((string)Kernel.Config["Game.IP"]);
                                user.Account = new Account(account);
                            }
                        }
                        SendAuthResponse(user, response);
                        break;
                    default:
                        //client always sends a packet after auth response. Does not need handling though.
                        user.TraceLogin("unhandled_frame", BitConverter.ToUInt16(buffer, 2), buffer.Length);
                        break;
                }
        }
        internal static bool CanAuthenticate(Albetros.Core.Database.Domain.DbAccount account, string password)
        {
            return account != null && account.UID != 0 && BotTestLogin.Allows(account.Username) && !Cp03LocalGameCredential.IsTestAccount(account.Username) && !Cp03LocalGameCredential.IsMarker(account.Password) &&
                Albetros.Core.Database.Repositories.AccountRepository.IsLoginPermission(account.Permission) &&
                !String.IsNullOrEmpty(password) && password.Length <= 16 &&
                !String.IsNullOrEmpty(account.Password) &&
                String.Equals(password, account.Password, StringComparison.Ordinal);
        }
        private static byte[] GetAsciiPassword(string password)
        {
            if (String.IsNullOrEmpty(password) || password.Length > 128) return null;
            foreach (char c in password) if (c < 32 || c > 126) return null;
            return Encoding.ASCII.GetBytes(password);
        }

        private static void RejectNative(Player user, string phase)
        {
            user.TraceLogin(phase, 0, 0);
            user.NativeSession = null;
            SendAuthResponse(user, AuthResponsePacket.Create());
            user.Disconnect();
        }

        private static string SafeRealmDiagnostic(string value, int maxLength)
        {
            if (value == null) return "<unset>";
            var result = new StringBuilder();
            foreach (char c in value.Take(maxLength))
            {
                if (c >= 33 && c <= 126 && c != '\\' && c != '"') result.Append(c);
                else result.Append("\\u").Append(((int)c).ToString("X4"));
            }
            if (value.Length > maxLength) result.Append("...[truncated]");
            return "\"" + result.ToString() + "\"";
        }

        private static void StartNative(Player user, byte[] buffer)
        {
            if (user.NativeAttempt || user.Account != null) { RejectNative(user, "native_duplicate_request"); return; }
            user.NativeAttempt = true;
            string name, realm; byte[] identity;
            if (!Native5987Session.TryReadRequest(buffer, out name, out realm, out identity)) { RejectNative(user, "native_request_rejected"); return; }
            Array.Clear(identity, 0, identity.Length);
            // Explicitly configured candidate realm and length; never select an unverified default.
            int challengeSize;
            var expectedRealm = Environment.GetEnvironmentVariable("ALBETROS_NATIVE5987_REALM");
            var configuredSize = Environment.GetEnvironmentVariable("ALBETROS_NATIVE5987_CHALLENGE_SIZE");
            var settingsValid = Native5987Settings.TryValidate(realm, expectedRealm, configuredSize, out challengeSize);
            Console.WriteLine("NATIVE_REALM_DIAG requestedRealm={0} expectedRealm={1} challengeSize={2} settingsValid={3}", SafeRealmDiagnostic(realm, 16), SafeRealmDiagnostic(expectedRealm, 16), SafeRealmDiagnostic(configuredSize, 3), settingsValid);
            if (!settingsValid) { RejectNative(user, "native_settings_rejected"); return; }
            var account = ServerDatabase.Context.Accounts.GetByName(name);
            if (account == null || account.UID == 0 || !BotTestLogin.Allows(account.Username) || !Albetros.Core.Database.Repositories.AccountRepository.IsLoginPermission(account.Permission)) { RejectNative(user, "native_account_ineligible"); return; }
            var password = GetAsciiPassword(Cp03LocalGameCredential.ResolveNative(account.Username, account.Password, account.UID, (uint)account.Permission, AppDomain.CurrentDomain.BaseDirectory, Environment.GetEnvironmentVariable("ALBETROS_LOCAL_DB_CONNECTION")));
            if (password == null) { RejectNative(user, "native_password_format_rejected"); return; }
            try { user.NativeSession = Native5987Session.Create(buffer, password); }
            finally { Array.Clear(password, 0, password.Length); }
            if (user.NativeSession == null) { RejectNative(user, "native_session_creation_failed"); return; }
            user.NativeAccountId = account.UID;
            var challenge = user.NativeSession.EncodeCandidateChallenge(challengeSize);
            user.Send(challenge, challenge.Length);
            user.TraceLogin("native_challenge", 1213, challenge.Length);
        }

        private static void FinishNative(Player user, byte[] buffer)
        {
            var session = user.NativeSession;
            user.NativeSession = null;
            if (!user.NativeAttempt || session == null || !session.ConsumeProof(buffer)) { RejectNative(user, "native_proof_rejected"); return; }
            var account = ServerDatabase.Context.Accounts.GetByName(session.AccountName);
            if (account == null || account.UID != user.NativeAccountId) { RejectNative(user, "native_account_changed"); return; }
            var password = GetAsciiPassword(Cp03LocalGameCredential.ResolveNative(account.Username, account.Password, account.UID, (uint)account.Permission, AppDomain.CurrentDomain.BaseDirectory, Environment.GetEnvironmentVariable("ALBETROS_LOCAL_DB_CONNECTION")));
            bool unchanged = false;
            if (password != null)
            {
                try { unchanged = session.MatchesCurrentPassword(password); }
                finally { Array.Clear(password, 0, password.Length); }
            }
            if (!unchanged || account.UID == 0) { RejectNative(user, "native_account_changed"); return; }
            if (account.Permission == PlayerPermission.Banned)
            {
                var banned = AuthResponsePacket.Create();
                banned.Key = AuthResponsePacket.RESPONSE_BANNED;
                SendAuthResponse(user, banned);
                user.Disconnect();
                return;
            }
            if (!Albetros.Core.Database.Repositories.AccountRepository.IsLoginPermission(account.Permission) || Game.Kernel.Clients.ContainsKey(account.UID)) { RejectNative(user, "native_account_ineligible"); return; }

            uint token;
            if (!ServerDatabase.Context.Accounts.TryIssueHandoff(account, out token))
            { RejectNative(user, "native_handoff_rejected"); return; }
            user.Account = new Account(account);
            user.Username = session.AccountName;
            var response = AuthResponsePacket.Create();
            response.UID = token;
            response.Key = account.UID;
            response.Port = Core.Common.GamePort;
            response.IPAddress = Albetros.Game.Kernel.ListenAddress((string)Kernel.Config["Game.IP"]);
            user.TraceLogin("native_proof_verified", 1214, buffer.Length);
            SendAuthResponse(user, response);
        }

        internal static byte[] EncodeAuthResponse(AuthResponsePacket response)
        {
            const int DefinedSize = 36;
            const int WireSize = 54;
            if (sizeof(AuthResponsePacket) != DefinedSize || response.Size != WireSize || response.Type != 1055)
                throw new InvalidOperationException("Unexpected auth response layout");
            var packet = new byte[WireSize];
            System.Runtime.InteropServices.Marshal.Copy((IntPtr)(&response), packet, 0, DefinedSize);
            return packet;
        }

        private static void SendAuthResponse(Player user, AuthResponsePacket response)
        {
            byte[] packet = EncodeAuthResponse(response);
            user.Send(packet, packet.Length);
            user.TraceLogin(response.Port == Core.Common.GamePort ? "redirect_sent" : "auth_reject_sent", 1055, packet.Length);
        }

        public override void OnError(IClientWrapper client, Exception e)
        {
            var user = client as Player;
            if (user != null) { user.CloseLoginState(); user.TraceLogin("socket_closed", 0, 0); }
        }
    }
}
