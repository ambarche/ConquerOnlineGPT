using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal static class OfflineCandidateManifest
{
    public sealed class Entry { public string name {get;set;} public string sha256 {get;set;} }
    public sealed class Manifest
    {
        public string state {get;set;}
        public bool? runtimeAllowed {get;set;}
        public bool? native5987LiveEnabled {get;set;}
        public bool? hostContainmentQualified {get;set;}
        public bool? configCopied {get;set;}
        public Entry[] artifacts {get;set;}
    }
    static void Require(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
    static bool ValidHash(string hash) { return hash != null && Regex.IsMatch(hash, @"\A[A-Fa-f0-9]{64}\z"); }
    public static string Hash(byte[] bytes)
    {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
    }
    static string FileHash(string file)
    {
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
    }
    static void Ordinary(string path)
    {
        var current = Path.GetFullPath(path);
        while (current != null)
        {
            Require((File.GetAttributes(current) & FileAttributes.ReparsePoint) == 0, "Reparse point rejected.");
            current = Path.GetDirectoryName(current);
        }
    }
    public static int Verify(string manifestFile, string artifactRoot, string expectedPin, int expectedCount)
    {
        return VerifyCore(manifestFile, artifactRoot, expectedPin, expectedCount, false);
    }
    public static int VerifyCrypto262(string manifestFile, string artifactRoot)
    {
        return VerifyCore(manifestFile, artifactRoot, "0582E7AE47AE3D7A5A3D7FCB9F47D70AF70A360F4D01ECE350F73CD08D78C5DC", 29, true);
    }
    static int VerifyCore(string manifestFile, string artifactRoot, string expectedPin, int expectedCount, bool crypto262)
    {
        Require(ValidHash(expectedPin) && expectedCount > 0, "Invalid trusted pin.");
        Ordinary(manifestFile); Ordinary(artifactRoot);
        Require(new FileInfo(manifestFile).Length <= 1024 * 1024, "Manifest too large.");
        byte[] bytes = File.ReadAllBytes(manifestFile);
        Require(String.Equals(Hash(bytes), expectedPin, StringComparison.OrdinalIgnoreCase), "Manifest hash mismatch.");
        var json = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
        var manifest = new JavaScriptSerializer().Deserialize<Manifest>(json);
        Require(manifest != null && manifest.runtimeAllowed == false && manifest.native5987LiveEnabled == false, "Review-only flags missing.");
        if (crypto262)
            Require(manifest.state == "REVIEW_ONLY_NOT_ACTIVATED" && manifest.hostContainmentQualified == false && manifest.configCopied == false, "Crypto262 review-only flags missing.");
        else
            Require(manifest.state == "COMPILE_ONLY_ARTIFACT_SET_NOT_ACTIVATED", "Review-only flags missing.");
        Require(manifest.artifacts != null && manifest.artifacts.Length == expectedCount, "Artifact count mismatch.");
        var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in manifest.artifacts)
        {
            Require(entry != null && entry.name != null && Regex.IsMatch(entry.name, @"\A[A-Za-z0-9][A-Za-z0-9._-]*\.(dll|exe)\z", RegexOptions.IgnoreCase) && ValidHash(entry.sha256), "Invalid artifact entry.");
            Require(expected.Add(entry.name), "Duplicate artifact.");
            var path = Path.Combine(artifactRoot, entry.name);
            Ordinary(path);
            Require(String.Equals(FileHash(path), entry.sha256, StringComparison.OrdinalIgnoreCase), "Artifact hash mismatch.");
        }
        Require(expected.Contains("Albetros.Game.exe") && expected.Contains("Albetros.Login.exe") && expected.Contains("Albetros.Core.dll"), "Required role artifact missing.");
        var actual = Directory.GetFileSystemEntries(artifactRoot);
        Require(actual.Length == expected.Count, "Unexpected artifact entries.");
        foreach (var path in actual) Require(expected.Contains(Path.GetFileName(path)) && File.Exists(path), "Unexpected artifact.");
        return expected.Count;
    }
}