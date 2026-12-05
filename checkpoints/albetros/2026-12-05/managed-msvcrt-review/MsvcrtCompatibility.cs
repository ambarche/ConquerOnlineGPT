// Classic Evolution: independently authored legacy compatibility implementation.
// Mathematical behavior corroborated by the local MIT-licensed Seed Generator.cs.
// No native calls, I/O or external dependencies. Not a cryptographic RNG.
using System;
using System.Reflection;
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
namespace msvcrt
{
    public class msvcrt
    {
        [ThreadStatic] private static uint state;
        public static void srand(int seed) { state = unchecked((uint)seed); }
        public static short rand()
        {
            state = unchecked(state * 214013u + 2531011u);
            return (short)((state >> 16) & 32767u);
        }
    }
}
