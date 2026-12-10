using OpenConquer.Client.Startup.Catalog;
var authority = LoginCatalogAuthority.LoadEmbedded() ?? throw new Exception("Realm authority missing");
using var client = new LoginCatalogClient(TimeProvider.System);
var catalog = await client.FetchAsync(authority, DateTimeOffset.UtcNow, CancellationToken.None);
if (catalog is null || !catalog.IsCurrent(DateTimeOffset.UtcNow)) throw new Exception("Signed realm catalog unavailable or expired");
var region = catalog.View.Regions.Single(r => r.Id == "local");
var server = region.Servers.Single(s => s.Id == "albetros");
if (!catalog.TryGetAccountEndpoint(region, server, out var endpoint) || endpoint is null) throw new Exception("Local account endpoint missing");
Console.WriteLine($"SIGNED_REALM_READY sequence={catalog.Sequence} expires={catalog.ExpiresAt:O}");
