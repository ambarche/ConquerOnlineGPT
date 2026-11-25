using Xunit;

namespace ClassicEvolution.Protocol5517.Tests;

public sealed class ClientArtifactAttestation5517Tests
{
    [Fact]
    public void MissingClientFilesAreRejectedWithoutRunningOrCreatingAnything()
    {
        string missing = Path.Combine(Path.GetTempPath(),
            "no-client-5517-" + Guid.NewGuid().ToString("N"));
        Client5517ArtifactEvidence result = ClientArtifactAttestation5517.Inspect(missing);
        Assert.False(result.ExactAuditedFiles);
        Assert.Equal("missing_Conquer.exe", result.Status);
        Assert.Equal(0, result.ClientVersion);
        Assert.False(Directory.Exists(missing));
    }

    [Fact]
    public void IncorrectExecutableLengthIsRejected()
    {
        string root = Path.Combine(Path.GetTempPath(),
            "gmtest-5517-gate-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllBytes(Path.Combine(root, "Conquer.exe"), [0, 1, 2]);
            Client5517ArtifactEvidence result = ClientArtifactAttestation5517.Inspect(root);
            Assert.False(result.ExactAuditedFiles);
            Assert.Equal("incorrect_length_Conquer.exe", result.Status);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void MatchingLengthDoesNotOverrideMismatchedSha256()
    {
        string root = Path.Combine(Path.GetTempPath(),
            "gmtest-5517-gate-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            using (FileStream file = File.Create(Path.Combine(root, "Conquer.exe")))
                file.SetLength(5_880_840);
            Client5517ArtifactEvidence result = ClientArtifactAttestation5517.Inspect(root);
            Assert.False(result.ExactAuditedFiles);
            Assert.Equal("incorrect_sha256_Conquer.exe", result.Status);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
