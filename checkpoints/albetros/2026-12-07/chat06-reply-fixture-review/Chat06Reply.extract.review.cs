using System;

namespace ClassicEvolution.Review.Chat06
{
    internal partial class PacketHandler
    {
        internal static string NativeWhisperReply(bool delivered, bool away, bool? exists)
        {
            if (delivered) return away ? "This player is currently away." : null;
            if (!exists.HasValue) return "Player status is temporarily unavailable.";
            return exists.Value ? "This player is offline." : "This character does not exist.";
        }

        private void SendNativeWhisperReply(string message)
        {
            if (message == null) return;
            // The lookup may finish after session shutdown has begun. Never fall back to legacy chat.
            bool sent = false;
            if (NativeRegistered() && user.FinishedLogin && user.CanAcceptSessionInput() &&
                user.Client != null && user.Client.Connected)
                sent = user.TrySendNativeWhisperSystemReply(new TalkPacket("SYSTEM", user.Name, message,
                    String.Empty, 0x00ff0000u, ChatType.System));
            if (System.Threading.Interlocked.Increment(ref nativeWhisperReplyTraceCount) <= 32)
                Console.WriteLine("NATIVE_WHISPER_REPLY result={0}", sent ? "transport_complete" : "not_completed");
        }

        private bool NativeRegistered()
        {
            Player registered;
            return user.UID != 0 && Kernel.Clients.TryGetValue(user.UID, out registered) &&
                object.ReferenceEquals(registered, user);
        }

    }
    internal partial class Player
    {
        private bool OwnsSession()
        { Player registered; return UID != 0 && Kernel.Clients.TryGetValue(UID, out registered) && object.ReferenceEquals(this, registered); }

        internal bool CanAcceptSessionInput()
        {
            return System.Threading.Volatile.Read(ref disconnectStarted) == 0 &&
                System.Threading.Volatile.Read(ref itemPositionUncertain) == 0 &&
                (!FinishedLogin || OwnsSession());
        }

        private bool NativeGameplayChatSendReady(bool requireActiveSession)
        {
            var client = Client;
            return UsesNative5987Game && !Exchanging && FinishedLogin && client != null && client.Connected &&
                (!requireActiveSession || (OwnsSession() && CanAcceptSessionInput()));
        }

        private bool TrySendNativeGameplayChat(byte[] packet, bool requireActiveSession)
        {
            if (!NativeGameplayChatSendReady(requireActiveSession)) return false;
            var now = DateTime.Now;
            var frame = TalkPacket.EncodeNativeGameplayChat(packet, Native.timeGetTime(),
                (uint)(now.Hour * 100 + now.Minute));
            if (frame == null || !NativeGameplayChatSendReady(requireActiveSession)) return false;
            return SendWire(frame);
        }

        internal bool TrySendNativeWhisperSystemReply(TalkPacket reply)
        {
            if (reply.Type != ChatType.System || !NativeGameplayChatSendReady(true)) return false;
            return TrySendNativeGameplayChat(reply, true);
        }

        public override void Send(byte[] packet)
        {
            if (UsesNative5987Game && !Exchanging && packet != null && packet.Length >= 4)
            {
                ushort opcode = BitConverter.ToUInt16(packet, 2);
                if (opcode == 1004 && FinishedLogin && packet.Length >= 12 &&
                    TalkPacket.IsNativeGameplayChatOutput((ChatType)BitConverter.ToUInt32(packet, 8)))
                {
                    TrySendNativeGameplayChat(packet, false);
                    return;
                }
                if (opcode == 1008)
                {
                    packet = ItemInfoPacket.EncodeNativeItem(packet);
                    if (packet == null) return;
                }
                if (opcode == 1009 && packet.Length == 92)
                {
                    packet = ItemPacket.EncodeNativeItemReply(packet, Native.timeGetTime());
                    if (packet == null) return;
                }
                if (opcode == 10017)
                {
                    foreach (var frame in UpdatePacket.EncodeNativeUpdates(packet))
                        SendWire(frame);
                    return;
                }
                if (opcode == 10014 && packet.Length >= 12 &&
                    SpawnPlayerPacket.IsNativeMonsterUid(BitConverter.ToUInt32(packet, 8)))
                {
                    packet = SpawnPlayerPacket.EncodeNativeMonster(packet);
                    if (packet == null) { TraceNativeEntity("encode_rejected", 10014, 0); return; }
                }
                if (opcode == 2032)
                {
                    packet = NpcReply.EncodeNativeDialog(packet, Native.timeGetTime());
                    if (packet != null && SendWire(packet) && Handler != null)
                        Handler.RecordNativeDialogOutput(packet);
                    return;
                }
                if (opcode == 2030)
                {
                    packet = SpawnNpc.EncodeNative(packet);
                    if (packet == null) return;
                }
                if (opcode == 1033)
                {
                    packet = DateTimePacket.EncodeNativeTime(packet);
                    if (packet == null) return;
                }
            }
            SendWire(packet);
        }

    }
    internal partial struct TalkPacket
    {
        internal static bool IsNativeGameplayChatOutput(ChatType type)
        {
            return type == ChatType.Talk || type == ChatType.Whisper ||
                type == ChatType.System || type == ChatType.Ghost;
        }

    }
}
