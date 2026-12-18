# V10 staged Native5987 NotSigned PE provenance â€” strict policy

Stage: PE status captured by Windows Authenticode; SHA256 recomputed; existing source PE import audit matched byte-for-byte.
Trust status of comparator Conquer.exe: 5087=0x00000000 (VALID, but not requested 0x800B0101); 5517/5615=0x800B010C (revoked); 6090=0x800B0101 (expired, digest intact).
Local patch 5983/5985/5986/5987 archives contain no member name from this NotSigned set; -NewGeneration-.rar has entries, but its official publisher provenance is [UNVERIFIED], therefore not counted as official patch chain.
Requirement: >=2 independent folders returning EXACT 0x800B0101, or hash verified within the official patch chain, AND no hook/injection/process imports. V9 Assist exception explicitly not carried to V10.

| NotSigned PE | SHA256 (12) | Pin status | Why | Same-SHA256 client folders (Conquer trust) |
|---|---|---|---|---|
| Assist.dll | 11971E631029 | V9 ONLY | VT not reported; V10 exception disallowed | 6090(EXPIRED) |
| C3_CORE_DLL.dll | 9730E9F0F526 | BLOCKED | only 1 qualifying 0x800B0101 client; patch chain absent | 5615(REVOKED), 6090(EXPIRED) |
| DataThread.dll | AF2A283415B3 | BLOCKED | hook/injection/process imports | 5087(VALID0), 5517(REVOKED), 5615(REVOKED), 6090(EXPIRED) |
| graphic.dll | 2216C8525509 | BLOCKED | only 1 qualifying 0x800B0101 client; patch chain absent | 5615(REVOKED), 6090(EXPIRED) |
| GraphicData.dll | 4CAFD5D8C959 | BLOCKED | only 1 qualifying 0x800B0101 client; patch chain absent | 5615(REVOKED), 6090(EXPIRED) |
| Microsoft.VC90.MFC\mfcm90.dll | 57B6FF7F254E | BLOCKED | hook/injection/process imports | 5615(REVOKED), 6090(EXPIRED) |
| msvcp60.dll | FED76003F544 | BLOCKED | hook/injection/process imports | 5087(VALID0), 5517(REVOKED), 5615(REVOKED), 6090(EXPIRED) |
| Net.dll | 89FC6BD53353 | BLOCKED | hook/injection/process imports | 5087(VALID0), 5517(REVOKED), 5615(REVOKED), 6090(EXPIRED) |
| Role3D.dll | 6ACD3E5C1FC8 | BLOCKED | only 1 qualifying 0x800B0101 client; patch chain absent | 5615(REVOKED), 6090(EXPIRED) |
| TqPackage.dll | BEA784D2B7F6 | BLOCKED | only 1 qualifying 0x800B0101 client; patch chain absent | 5615(REVOKED), 6090(EXPIRED) |
| TqPackageWdf.dll | 51312489C69C | BLOCKED | only 1 qualifying 0x800B0101 client; patch chain absent | 5517(REVOKED), 5615(REVOKED), 6090(EXPIRED) |

Result: 11 NotSigned staged PE; 0 newly eligible pins; 10 blocked plus Assist V9-only.
Other signed but nonzero WinVerifyTrust files require separate trust handling; never treat an expired/revoked signature as a NotSigned hash-pinned exception.
No client DLL, manifest or original source files modified by the audit.

Direct offline WinVerifyTrust preflight across all 28 staged PE: 17 rejected (11 NotSigned + 6 other nonzero signer results); Conquer.exe 0x800B0101 is the exact preauthorized exception. See checkpoint V10-AllFailures-Offline.txt.
V10 diagnostic launcher source collects multiple failures and writes verify-all-failures.txt, but source-path fixture was not completed within retry cap. Most recently built V10 executable predates final diagnostic-location source adjustment. Compiled launcher Verify files has NOT completed; do NOT promote.
No new hash-pins authorized (zero proven). Assist remains allowed solely in isolated V9 and is not pin-authorized in V10 until owner supplies VirusTotal result.
