using System.Security.Cryptography;
using System.Text;

// Private release tool. The current-user Windows CNG key is never exported.
// The bootstrap pins only its public key; no Windows trust store modification.
internal static class Program
{
    private const string KeyName = "ClassicEvolution.PrivateLauncher.Release.v1";
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    private static void Ordinary(string path) =>
        Require((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, "Unexpected file link.");
    private static int Main(string[] args)
    {
        try
        {
            Require(args.Length is >= 4 and <= 6, "Usage: ReleaseSigner release-directory sequence signing-ledger public-key-source [--initialize] [--original-profile|--new-generation-profile]");
            bool initialize = false;
            string releaseFormat = "CCE-private-launcher-v1";
            bool profileSelected = false;
            foreach(string option in args.Skip(4)){
                if(option=="--initialize"&&!initialize)initialize=true;
                else if(!profileSelected&&option is "--original-profile" or "--new-generation-profile"){
                    releaseFormat=option=="--original-profile"?"CCE-private-original-launcher-v1":"CCE-private-new-generation-launcher-v1";
                    profileSelected=true;
                }
                else throw new InvalidOperationException("Invalid argument.");
            }
            int sequence = int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture);
            Require(sequence > 0, "Invalid release sequence.");
            string release = Path.GetFullPath(args[0]);
            string ledger = Path.GetFullPath(args[2]);
            string publicSource = Path.GetFullPath(args[3]);
            Ordinary(release);
            Directory.CreateDirectory(ledger);
            Ordinary(ledger);
            using var gate = new FileStream(Path.Combine(ledger, "signer.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var provider = CngProvider.MicrosoftSoftwareKeyStorageProvider;
            bool exists = CngKey.Exists(KeyName, provider);
            Require(initialize != exists, exists ? "Signing identity already exists; do not initialize again." : "Explicit initialization required.");
            using CngKey key = exists ? CngKey.Open(KeyName, provider) : CreateKey(provider);
            Require(key.ExportPolicy == CngExportPolicies.None && key.KeyUsage == CngKeyUsages.Signing, "Unexpected signing key policy.");
            using var rsa = new RSACng(key);
            string exe = Path.Combine(release, "launcher-next.exe");
            Ordinary(exe);
            var info = new FileInfo(exe);
            Require(info.Length is > 0 and <= 16777216, "Invalid launcher length.");
            string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(exe)));
            int highest = 0;
            foreach (string path in Directory.EnumerateFiles(ledger, "sequence-*.txt"))
            {
                Ordinary(path);
                if (int.TryParse(Path.GetFileNameWithoutExtension(path).AsSpan(9), out int n))
                    highest = Math.Max(n, highest);
            }
            Require(sequence >= highest, "Release sequence below signing ledger.");
            string entry = Path.Combine(ledger, $"sequence-{sequence}.txt");
            if (File.Exists(entry)) { Ordinary(entry); Require(File.ReadAllText(entry).Trim() == hash, "Sequence assigned to different bytes."); }
            RSAParameters pub = rsa.ExportParameters(false);
            string source = "internal static class ReleasePublicKey { public const string Modulus=\"" +
                Convert.ToBase64String(pub.Modulus!) + "\"; public const string Exponent=\"" +
                Convert.ToBase64String(pub.Exponent!) + "\"; }";
            if (File.Exists(publicSource)) { Ordinary(publicSource); Require(File.ReadAllText(publicSource).Trim() == source, "Existing bootstrap trust key mismatch."); }
            byte[] payload = Encoding.ASCII.GetBytes($"{releaseFormat}\nsequence={sequence}\nlength={info.Length}\nsha256={hash}");
            byte[] signature = rsa.SignData(payload, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            Require(rsa.VerifyData(payload, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), "Signature verification failed.");
            // The ledger reserves the sequence before publication. Retry the same bytes if interrupted.
            File.WriteAllText(entry, hash, Encoding.ASCII);
            File.WriteAllText(publicSource, source, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(release, "launcher-release.signed"),
                Convert.ToBase64String(payload) + "\n" + Convert.ToBase64String(signature) + "\n", Encoding.ASCII);
            Console.WriteLine($"SIGNED RELEASE {sequence} SHA256={hash}; NONEXPORTABLE KEY");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.GetType().Name + ": " + ex.Message); return 1; }
    }
    private static CngKey CreateKey(CngProvider provider)
    {
        var parameters = new CngKeyCreationParameters
        {
            Provider = provider,
            KeyUsage = CngKeyUsages.Signing,
            ExportPolicy = CngExportPolicies.None,
            KeyCreationOptions = CngKeyCreationOptions.None
        };
        parameters.Parameters.Add(new CngProperty("Length", BitConverter.GetBytes(3072), CngPropertyOptions.None));
        return CngKey.Create(CngAlgorithm.Rsa, KeyName, parameters);
    }
}
