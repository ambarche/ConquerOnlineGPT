using System.Net;
using ClassicEvolution.GMTest;
using Xunit;

namespace ClassicEvolution.Protocol5517.Tests;

public sealed class InternalGmTestBindPolicy5517Tests
{
    [Fact]
    public void DefaultProbeRemainsLoopbackOnly() =>
        Assert.Equal(IPAddress.Loopback, InternalGmTestBindPolicy5517.Resolve(null));

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("127.0.0.1")]
    [InlineData("8.8.8.8")]
    [InlineData("192.168.1.20")]
    [InlineData("10.1.1.1")]
    [InlineData("::1")]
    [InlineData("169.254.0.23")]
    [InlineData("169.254.255.23")]
    [InlineData("garbage")]
    public void PublicLoopbackAndUnverifiedAddressFormsAreRejected(string address) =>
        Assert.Throws<ArgumentException>(() => InternalGmTestBindPolicy5517.Resolve(address));

    [Fact]
    public void UnassignedLinkLocalIpCannotCreateAnyListener()
    {
        // The policy checks for an actual active Hyper-V vEthernet adapter.
        // Linux CI has no such Windows adapter, so it must fail closed.
        if (!OperatingSystem.IsWindows())
            Assert.Throws<InvalidOperationException>(() =>
                InternalGmTestBindPolicy5517.Resolve("169.254.42.17"));
    }
}
