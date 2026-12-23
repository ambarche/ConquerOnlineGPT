using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

internal static class PrivateEndpoint
{
    internal static string Resolve()
    {
        return Resolve(Environment.GetEnvironmentVariable("ALBETROS_PRIVATE_BIND_IP"));
    }

    // Windows lets a socket bind only to an address of this PC. Nothing is sent.
    internal static bool IsAddressOfThisPc(string address)
    {
        try
        {
            using (var probe = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                probe.Bind(new IPEndPoint(IPAddress.Parse(address), 0));
            return true;
        }
        catch (SocketException) { return false; }
    }

    internal static string Resolve(string requested)
    {
        if (String.IsNullOrEmpty(requested)) return "127.0.0.1";
        IPAddress address;
        if (!IPAddress.TryParse(requested, out address) || address.AddressFamily != AddressFamily.InterNetwork)
            throw new InvalidOperationException("Invalid private game endpoint.");
        byte[] bytes = address.GetAddressBytes();
        if (bytes[0] != 169 || bytes[1] != 254 || address.ToString() != requested)
            throw new InvalidOperationException("Only an isolated link-local IPv4 endpoint is allowed.");
        foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || !nic.Name.StartsWith("vEthernet (", StringComparison.OrdinalIgnoreCase) ||
                nic.Name.Equals("vEthernet (Default Switch)", StringComparison.OrdinalIgnoreCase)) continue;
            IPInterfaceProperties properties = nic.GetIPProperties();
            if (properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))) continue;
            if (properties.UnicastAddresses.Any(u => u.Address.Equals(address) && u.IPv4Mask.Equals(IPAddress.Parse("255.255.0.0"))))
                return address.ToString();
        }
        throw new InvalidOperationException("Private endpoint is not assigned to an isolated Hyper-V adapter.");
    }
}