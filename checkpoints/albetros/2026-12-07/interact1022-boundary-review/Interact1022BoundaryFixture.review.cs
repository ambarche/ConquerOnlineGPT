using System;

namespace ClassicEvolution.Review.Interact1022
{
    // Offline predicate-only fixture. No game assemblies, sockets, parser or runtime.
    internal static class BoundaryFixture
    {
        private static int count, failures;

        private static byte[] Frame(ushort opcode, ushort declared, int actual)
        {
            if (actual < 4 || actual > 65543) throw new ArgumentOutOfRangeException("actual");
            var bytes = new byte[actual];
            bytes[0] = (byte)(declared & 255);
            bytes[1] = (byte)(declared >> 8);
            bytes[2] = (byte)(opcode & 255);
            bytes[3] = (byte)(opcode >> 8);
            return bytes;
        }

        private static byte[] Complete(ushort opcode, ushort declared)
        {
            return Frame(opcode, declared, declared + 8);
        }

        private static void Check(string id, uint uid, bool exchanging, byte[] input, bool expected)
        {
            count++;
            var before = input == null ? null : (byte[])input.Clone();
            try
            {
                bool actual = FrameGateExtract.CanDispatchGameFrame(uid, exchanging, input);
                bool unchanged = true;
                if (before != null)
                    for (int i = 0; i < before.Length; i++)
                        if (before[i] != input[i]) { unchanged = false; break; }
                if (actual != expected || !unchanged)
                {
                    failures++;
                    Console.Error.WriteLine("FAIL " + id + " expected=" + expected +
                        " actual=" + actual + " unchanged=" + unchanged);
                }
            }
            catch (Exception ex)
            {
                failures++;
                Console.Error.WriteLine("FAIL " + id + " exception=" + ex.GetType().Name);
            }
        }

        public static int Main()
        {
            if (!BitConverter.IsLittleEndian)
            {
                Console.Error.WriteLine("UNSUPPORTED_ENDIANNESS");
                return 2;
            }

            // 6 input preconditions.
            Check("I1022-INPUT-NULL", 1, false, null, false);
            foreach (int size in new[] { 0, 1, 3, 4, 11 })
                Check("I1022-INPUT-" + size, 1, false, new byte[size], false);

            // 5 envelope errors; actual array is long enough to reach the length check.
            Check("I1022-ENV-DECL0", 1, false, Frame(1022, 0, 12), false);
            Check("I1022-ENV-DECL3", 1, false, Frame(1022, 3, 12), false);
            Check("I1022-ENV-TRUNCATED", 1, false, Frame(1022, 40, 47), false);
            Check("I1022-ENV-EXTRA", 1, false, Frame(1022, 40, 49), false);
            Check("I1022-ENV-SHORT-EXTRA", 1, false, Frame(1022, 39, 48), false);

            // 36 structurally complete but undersized interaction bodies.
            for (ushort length = 4; length <= 39; length++)
                Check("I1022-SHORT-" + length, 1, false, Complete(1022, length), false);

            // 4 permitted-by-predicate lengths, not native protocol acceptance.
            foreach (ushort length in new ushort[] { 40, 41, 64, 65535 })
                Check("I1022-BOUND-" + length, 1, false, Complete(1022, length), true);

            // 5 pre-handoff regressions, 3 post-handoff duplicate-connect regressions.
            Check("I1022-PRE-CONNECT28", 0, false, Complete(1052, 28), true);
            Check("I1022-PRE-CONNECT27", 0, false, Complete(1052, 27), false);
            Check("I1022-PRE-CONNECT29", 0, false, Complete(1052, 29), false);
            Check("I1022-PRE-INTERACT", 0, false, Complete(1022, 40), false);
            Check("I1022-PRE-OTHER", 0, false, Complete(1004, 4), false);
            foreach (ushort length in new ushort[] { 27, 28, 29 })
                Check("I1022-POST-CONNECT-" + length, 1, false, Complete(1052, length), false);

            // 6 noninteraction cases: gate behavior only, not opcode support.
            foreach (ushort length in new ushort[] { 4, 39, 40, 65535 })
                Check("I1022-OTHER-" + length, 1, false, Complete(1004, length), true);
            Check("I1022-OTHER-ZERO", 1, false, Complete(0, 4), true);
            Check("I1022-OTHER-MAX", 1, false, Complete(65535, 4), true);

            // 3 exchange gate regressions.
            Check("I1022-EXCHANGE-INTERACT", 1, true, Complete(1022, 40), false);
            Check("I1022-EXCHANGE-CONNECT", 0, true, Complete(1052, 28), false);
            Check("I1022-EXCHANGE-OTHER", 1, true, Complete(1004, 4), false);

            if (count != 68)
            {
                Console.Error.WriteLine("CASE_COUNT_MISMATCH " + count);
                return 2;
            }
            Console.WriteLine("INTERACT1022_BOUNDARY cases=" + count + " failures=" + failures);
            return failures == 0 ? 0 : 1;
        }
    }
}
