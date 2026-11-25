using ClassicEvolution.GMTest;
using Xunit;

namespace ClassicEvolution.Protocol5517.Tests;

public sealed class NativeClientSignerGate5517Tests
{
    [Theory]
    [InlineData("UnknownError", "A certificate was explicitly revoked by its issuer", "certificate_revoked")]
    [InlineData("NotTrusted", "The certificate has been revoked", "certificate_revoked")]
    [InlineData("Valid", "Signature verified", "signature_valid")]
    [InlineData("NotSigned", "No signature", "signature_untrusted")]
    [InlineData("UnknownError", "Unknown trust error", "signature_untrusted")]
    [InlineData("unavailable", "", "signature_not_verified")]
    [InlineData("timeout", "", "signature_not_verified")]
    [InlineData("not_windows", "", "signature_not_verified")]
    public void WindowsSignerDiagnosticNeverMasksRevocation(
        string status, string message, string expected) =>
        Assert.Equal(expected, NativeClientPreflight5517.ClassifyAuthenticodeDiagnostic(
            status, message));
}
