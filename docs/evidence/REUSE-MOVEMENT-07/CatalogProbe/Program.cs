using OpenConquer.Client.Startup.Catalog;
var authority=LoginCatalogAuthority.LoadEmbedded() ?? throw new Exception("Authority missing");
Console.WriteLine("AUTHORITY_LOAD_PASS");
using var client=new LoginCatalogClient(TimeProvider.System);
var catalog=await client.FetchAsync(authority,DateTimeOffset.UtcNow,CancellationToken.None);
if(catalog is null || !catalog.IsCurrent(DateTimeOffset.UtcNow))throw new Exception("Signed catalog unavailable or expired");
Console.WriteLine("SIGNED_CATALOG_TLS_SIGNATURE_FRESHNESS_PASS");
