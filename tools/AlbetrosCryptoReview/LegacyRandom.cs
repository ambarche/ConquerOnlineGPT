namespace Albetros.Encryption
{
    // Instance-scoped adaptation of the reviewed legacy managed wrapper's IL.
    // For legacy compatibility only, never use for security randomness.
    public sealed class LegacyRandom
    {
        private int state;
        public LegacyRandom(int seed) { state = seed; }
        public short Next()
        {
            state = unchecked(state * 214013 + 2531011);
            return (short)((state >> 16) & 0x7fff);
        }
    }
}
