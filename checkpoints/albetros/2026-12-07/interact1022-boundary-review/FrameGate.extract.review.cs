using System;

namespace ClassicEvolution.Review.Interact1022
{
    // Verbatim method from the hash-pinned combined review source.
    internal static class FrameGateExtract
    {
        internal static bool CanDispatchGameFrame(uint uid, bool exchanging, byte[] packet)
        {
            if (exchanging || packet == null || packet.Length < 12) return false;
            int length = BitConverter.ToUInt16(packet, 0);
            if (length < 4 || length + 8 != packet.Length) return false;
            ushort type = BitConverter.ToUInt16(packet, 2);
            // Existing InteractPacket reader consumes bytes 0..39 of the declared body.
            // Reject truncated bodies before unsafe dispatch or interaction side effects.
            if (type == 1022 && length < 40) return false;
            return uid == 0 ? type == 1052 && length == 28 : type != 1052;
        }
    }
}
