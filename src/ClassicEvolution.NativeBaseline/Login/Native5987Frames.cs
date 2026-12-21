using System;

namespace Albetros.Login
{
    // 5987 reference executable observations and actual 1542 frame metadata.
    // Only envelope validation. No cryptographic compatibility or auth claim.
    internal static class Native5987Frames
    {
        internal const ushort AccountRequestId = 1542;
        internal const int AccountRequestSize = 312;
        internal const int AccountNameOffset = 8;
        internal const int RealmNameOffset = 136;
        internal const ushort ChallengeId = 1213;
        internal const int ChallengePublicLengthOffset = 4;
        internal const int ChallengePublicOffset = 5;
        internal const int ChallengeSaltLengthOffset = 391;
        internal const int ChallengeSaltOffset = 392;
        internal const ushort ProofId = 1214;
        internal const int ProofSize = 262;
        internal const int ClientPublicLengthOffset = 4;
        internal const int ClientPublicOffset = 5;
        internal const int ClientProofLengthOffset = 133;
        internal const int ClientProofOffset = 134;
        private const int PublicCapacity = ClientProofLengthOffset - ClientPublicOffset;
        private const int ProofCapacity = ProofSize - ClientProofOffset;

        private static bool HeaderMatches(byte[] packet, ushort id, int size)
        {
            return packet != null && packet.Length == size &&
                   (packet[0] | (packet[1] << 8)) == size &&
                   (packet[2] | (packet[3] << 8)) == id;
        }

        internal static bool IsAccountRequest(byte[] packet)
        {
            return HeaderMatches(packet, AccountRequestId, AccountRequestSize);
        }

        private static bool NonZero(byte[] bytes, int offset, int count)
        {
            int result = 0;
            for (int i = 0; i < count; i++)
                result |= bytes[offset + i];
            return result != 0;
        }

        // A successful parse is not proof verification. Integer endianness,
        // expected proof length, modulus, salt and hash remain provider-specific.
        internal static bool TryReadProof(byte[] packet, out byte[] clientPublic, out byte[] clientProof)
        {
            clientPublic = null;
            clientProof = null;
            if (!HeaderMatches(packet, ProofId, ProofSize)) return false;
            int publicLength = packet[ClientPublicLengthOffset];
            int proofLength = packet[ClientProofLengthOffset];
            if (publicLength == 0 || publicLength > PublicCapacity ||
                proofLength == 0 || proofLength > ProofCapacity) return false;
            if (!NonZero(packet, ClientPublicOffset, publicLength) ||
                !NonZero(packet, ClientProofOffset, proofLength)) return false;
            clientPublic = new byte[publicLength];
            clientProof = new byte[proofLength];
            Buffer.BlockCopy(packet, ClientPublicOffset, clientPublic, 0, publicLength);
            Buffer.BlockCopy(packet, ClientProofOffset, clientProof, 0, proofLength);
            return true;
        }
    }
}