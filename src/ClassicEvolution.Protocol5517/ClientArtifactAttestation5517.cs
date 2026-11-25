using System.Security.Cryptography;
using System.Text;

namespace ClassicEvolution.Protocol5517;

/// <summary>
/// Read-only fingerprint evidence for the single audited 5517 EXE/DAT/version
/// pair. This does not run the executable, verify the publisher's signature,
/// configure an endpoint or establish game-client compatibility.
/// </summary>
public static class ClientArtifactAttestation5517
{
    public const string ExpectedExecutableSha256 =
        "b6ba5ab8573ec073ea271f57b16fa14de1c67bfb44efd5aa7cfbfc0d3b488a62";
    public const string ExpectedServerDatSha256 =
        "0b4d366786aa4498c7e470f10fd8bca716bc1d6cbda1eb3894666183f8327a90";
    public const string ExpectedVersionDatSha256 =
        "5078bca8d0b0f7f9d30f3c1883e2b42f6d616761d312331a6ca7dd5776d590a8";

    private static readonly (string FileName, long Length, string Hash)[] RequiredFiles =
    [
        ("Conquer.exe", 5_880_840, ExpectedExecutableSha256),
        ("Server.dat", 2_816, ExpectedServerDatSha256),
        ("version.dat", 4, ExpectedVersionDatSha256)
    ];

    public static Client5517ArtifactEvidence Inspect(string clientDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientDirectory);
        string root = Path.GetFullPath(clientDirectory);
        foreach ((string name, long length, string expected) in RequiredFiles)
        {
            string file = Path.Combine(root, name);
            if (!File.Exists(file))
                return new(false, "missing_" + name, 0);
            using FileStream source = File.OpenRead(file);
            if (source.Length != length)
                return new(false, "incorrect_length_" + name, 0);
            string actual = Convert.ToHexStringLower(SHA256.HashData(source));
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
                return new(false, "incorrect_sha256_" + name, 0);
        }

        byte[] versionBytes = File.ReadAllBytes(Path.Combine(root, "version.dat"));
        string version = Encoding.ASCII.GetString(versionBytes);
        if (version != "5517")
            return new(false, "incorrect_client_version", 0);
        return new(true, "exact_audited_5517_artifacts", 5517);
    }
}

public sealed record Client5517ArtifactEvidence(
    bool ExactAuditedFiles,
    string Status,
    int ClientVersion);
