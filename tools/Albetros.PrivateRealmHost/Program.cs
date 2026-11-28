using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Globalization;

// Local evaluation only. Private keys stay in Windows key stores.
if (!OperatingSystem.IsWindows() || args.Length is < 1 or > 2) return 2;
string accountHost = "127.0.0.1";
if (args.Length == 2) {
    if (!IPAddress.TryParse(args[1], out var address) || address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return 2;
    byte[] octets = address.GetAddressBytes();
    if (octets[0] != 169 || octets[1] != 254) return 2;
    bool assigned = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
        .Any(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up
            && n.GetIPProperties().UnicastAddresses.Any(u => u.Address.Equals(address)));
    if (!assigned) return 2;
    accountHost = address.ToString();
}
string output = Path.GetFullPath(args[0]);
Directory.CreateDirectory(output);
using var owner = new FileStream(Path.Combine(output,"host.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
string authorityPath = Path.Combine(output,"authority.json");
const string keyName = "CCE.LocalRealm.Recovery.20261128";
bool exists = CngKey.Exists(keyName);
if (!exists && File.Exists(authorityPath)) return 3;
using var key = exists ? CngKey.Open(keyName) : CngKey.Create(CngAlgorithm.ECDsaP256,keyName,new CngKeyCreationParameters { ExportPolicy = CngExportPolicies.None, KeyUsage = CngKeyUsages.Signing });
using var signer = new ECDsaCng(key);
if (key.ExportPolicy != CngExportPolicies.None) return 3;
string certDirectory = Path.Combine(Path.GetDirectoryName(output)!, "RealmTlsPublic");
using var ca = X509CertificateLoader.LoadCertificateFromFile(Path.Combine(certDirectory,"local-root.cer"));
string thumbprint = File.ReadAllText(Path.Combine(certDirectory,"leaf-id.txt")).Trim();
using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
store.Open(OpenFlags.ReadOnly);
var matches = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, false);
if(matches.Count != 1 || !matches[0].HasPrivateKey) return 4;
using var tls = matches[0];
using var chain = new X509Chain();
chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
chain.ChainPolicy.CustomTrustStore.Add(ca);
chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck; // private local CA, no CRL
chain.ChainPolicy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.1"));
if (!chain.Build(tls)) return 4;
byte[] authority=JsonSerializer.SerializeToUtf8Bytes(new {
    catalogUri="https://localhost/realms.json",signatureUri="https://localhost/realms.sig",publicKeySpki=Convert.ToBase64String(signer.ExportSubjectPublicKeyInfo())
});
void WriteStable(string path,byte[] bytes) {
    if (File.Exists(path)) { if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) throw new InvalidDataException("Existing public authority does not match."); return; }
    using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None); f.Write(bytes); f.Flush(true);
}
WriteStable(authorityPath,authority);
WriteStable(Path.Combine(output,"local-root.cer"),ca.Export(X509ContentType.Cert));
string sequencePath=Path.Combine(output,"sequence.txt");
long last=File.Exists(sequencePath)?long.Parse(File.ReadAllText(sequencePath),CultureInfo.InvariantCulture):0;
string Format(DateTimeOffset t)=>t.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture);
Snapshot Publish() {
    var now=DateTimeOffset.UtcNow;
    long sequence=Math.Max(checked(last+1),now.ToUnixTimeSeconds());
    byte[] catalog=JsonSerializer.SerializeToUtf8Bytes(new {
        schemaVersion=2,productId="OpenConquer",sequence,issuedAt=Format(now),expiresAt=Format(now.AddHours(8)),
        regions=new[]{new {id="local",name="Local",servers=new[]{new {
            id="albetros",name="Classic Evolution",protocolServerName="Albetros",accountHost,accountPort=9959,iconId="g01s01"
        }}}}
    });
    byte[] signature=signer.SignData(catalog,HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
    if(signature.Length!=64 || !signer.VerifyData(catalog,signature,HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation)) throw new CryptographicException("Catalog signing failed.");
    string temp=sequencePath+".tmp";
    using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)) { f.Write(System.Text.Encoding.ASCII.GetBytes(sequence.ToString(CultureInfo.InvariantCulture))); f.Flush(true); }
    File.Move(temp,sequencePath,true);last=sequence;
    Console.WriteLine("CATALOG_SIGNED sequence="+sequence);
    return new Snapshot(catalog,signature);
}
Snapshot current=Publish();
var builder=WebApplication.CreateBuilder(new WebApplicationOptions { Args=Array.Empty<string>() });
builder.WebHost.ConfigureKestrel(o=>o.Listen(IPAddress.Loopback,443,l=>l.UseHttps(tls)));
var app=builder.Build();
app.MapGet("/realms.json",()=>Results.Bytes(Volatile.Read(ref current).Catalog,"application/json"));
app.MapGet("/realms.sig",()=>Results.Bytes(Volatile.Read(ref current).Signature,"application/octet-stream"));
await app.StartAsync();
Console.WriteLine("PRIVATE_REALM_READY");
using var timer=new PeriodicTimer(TimeSpan.FromHours(4));
try {
    while(await timer.WaitForNextTickAsync(app.Lifetime.ApplicationStopping)) Volatile.Write(ref current,Publish());
} catch(OperationCanceledException) when(app.Lifetime.ApplicationStopping.IsCancellationRequested) {}
finally { await app.StopAsync(); await app.DisposeAsync(); }
return 0;
sealed record Snapshot(byte[] Catalog,byte[] Signature);
