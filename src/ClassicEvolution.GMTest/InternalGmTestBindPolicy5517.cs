using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ClassicEvolution.GMTest;

/// <summary>
/// GMTest-only, opt-in binding for a non-routed Windows Hyper-V internal
/// link-local interface. Default remains loopback. This is not a redirect,
/// authentication adapter, firewall rule or a client-launch authorization.
/// </summary>
public static class InternalGmTestBindPolicy5517
{
    public static IPAddress Resolve(string? requestedAddress)
    {
        if (requestedAddress is null)
            return IPAddress.Loopback;

        if (!IPAddress.TryParse(requestedAddress, out IPAddress? address)
            || address.AddressFamily != AddressFamily.InterNetwork)
            throw new ArgumentException("GMTest private bind requires an IPv4 address.");

        byte[] octets = address.GetAddressBytes();
        if (octets[0] != 169 || octets[1] != 254 ||
            octets[2] is 0 or 255)
            throw new ArgumentException(
                "GMTest private bind accepts only a verified 169.254/16 link-local address.");

        if (!OperatingSystem.IsWindows())
            throw new InvalidOperationException(
                "Physical Hyper-V internal binding is Windows GMTest only.");

        bool eligible = NetworkInterface.GetAllNetworkInterfaces().Any(adapter =>
        {
            if (adapter.OperationalStatus != OperationalStatus.Up ||
                !adapter.Name.StartsWith("vEthernet (", StringComparison.OrdinalIgnoreCase) ||
                adapter.Name.Contains("Default Switch", StringComparison.OrdinalIgnoreCase) ||
                !adapter.Description.Contains("Hyper-V Virtual Ethernet Adapter",
                    StringComparison.OrdinalIgnoreCase))
                return false;

            IPInterfaceProperties properties = adapter.GetIPProperties();
            bool hasIpv4Gateway = properties.GatewayAddresses.Any(g =>
                g.Address.AddressFamily == AddressFamily.InterNetwork);
            if (hasIpv4Gateway) return false;

            return properties.UnicastAddresses.Any(u =>
                u.Address.Equals(address) &&
                u.IPv4Mask?.Equals(IPAddress.Parse("255.255.0.0")) == true);
        });

        if (!eligible)
            throw new InvalidOperationException(
                "Requested bind IP is not assigned to an active, gateway-free Hyper-V internal adapter.");
        return address;
    }
}
