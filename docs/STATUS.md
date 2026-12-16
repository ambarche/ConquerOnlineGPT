NEXT ACTION: Obtain a trusted, authorized Native5987 client/endpoint configuration compatible with the unchanged original-client scope; qualify both executable and endpoint before Play. If unavailable, owner must authorize a scope change rather than bypass integrity.
# Current state
- Prior HEAD 989705f. CP03 v4 Start/Stop, isolated schema migration, and cp03test provisioning remain PASS; no rebuild, DB changes or repeat runtime tests.
- New read-only tools/Audit-Cp03NativeEndpoint.py: fixture 6/6 PASS, all 13 RSA type-1 blocks of exact 5987 Server.dat validated; bounded GZip/XML 48964 bytes/1247 elements; only literal IPv4 184.175.115.24, required 169.254.68.168 absent.
- Four existing 5986/5987 copies share identical Server.dat SHA256; exact original Conquer.exe remains Authenticode HashMismatch. Candidate hash/trust metadata recorded in CP03-NativeEndpointAudit.json.
- No legitimate private endpoint artifact established; local source references to other versions or injected hooks do not qualify. EndpointConfiguration remains empty. No client execution, external game endpoint contact, patch, redirect or Defender changes.
- V4 native authentication and Login/Twin City/persistence UNVERIFIED. Ground escrow deferred; packages 1-15 and 17 UNVERIFIED as whole packages; 16 N/A; 18 parked.
