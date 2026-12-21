using System;
namespace Albetros.Login
{
    // Local qualification parameters only. No implicit realm or packet-size fallback.
    internal static class Native5987Settings
    {
        internal static bool TryValidate(string requestedRealm, string expectedRealm, string length, out int size)
        {
            size = 0;
            if (String.IsNullOrEmpty(expectedRealm) || expectedRealm.Length > 16 ||
                !String.Equals(requestedRealm, expectedRealm, StringComparison.Ordinal)) return false;
            foreach (char ch in expectedRealm) if (ch < 33 || ch > 126) return false;
            if (length == "520") size = 520;
            else if (length == "653") size = 653;
            else return false;
            return true;
        }
    }
}