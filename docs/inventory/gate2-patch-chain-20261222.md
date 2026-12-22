# Gate 2: client files found in the original patch chain (2026-12-22)
Read-only check on the owner's PC. Archive members were streamed to memory with UnRAR and hashed; no patch or client file was run. Reproduce: `py -3.13 -I scripts\Gate2-PatchChainProof.py`.

Source: `conqer clients\enzf_5000_5999`, 730 patches, all listed. `enzf_5000_5999 (1).rar` has SHA-1 631029a0be809fe06ff6093c74ad496eb1e3a2dd, the value archive.org publishes (docs/audit/CLIENT_DOWNLOAD_RESEARCH.md).

| NewGeneration file | SHA256 | Identical in patch | Signature |
|---|---|---|---|
| Chat.dll | ED9444535165D421FF8FBD036408ED58C4931FC7DDA5D0CBE969553F842BDD91 | 5986 | NetDragon, intact, expired only (0x800B0101) |
| GameData.dll | CB105401D6D3DFEEE28733962E523E54D7846D5CC3518DB98A432FC6FC6402A8 | 5986 | same |
| RoleView.dll | CEE518B8A74FCF05868BC504A16A1A80F0D6A5700732BE13A88D19AA0B7BC84F | 5986 | same |
| Assist.dll | 11971E6310290490... | 5728, 5761; also client 6090 | unsigned |
| Microsoft.VC90.MFC\mfcm90.dll | 57B6FF7F254EF62B... | 5587; also clients 5615, 6090 | unsigned |
| C3_CORE_DLL, graphic, GraphicData, TqPackage | | 5532 | see earlier pins |
| NdSafeDll.dll | 0D3E94337C1802B3... | 5670; also client 6090 | intact, expired only |
| ndist / NDSound / msvcp60 | | 5201 / 5351, 5509 / 5016, 5022 | ndist, NDSound revoked; stay removed |
| Server.dat | 8F25D1D72874EEFC... | 5986 | data |
| Conquer.exe | 2108607E86735C49... | none; patch 5986 has 79065DABFE9160D3... | HashMismatch; keep the pinned 5986 file |
| Net.dll, GameInput.dll, GameRole.dll | | none | no patch provenance |

- Chat, GameData, RoleView and the already pinned Conquer.exe carry the same NetDragon certificate, thumbprint CC8A5A9D530771D6E137A064EE571535338D9F9C. 5986 is the last patch up to 5987 that contains them.
- This corrects "independentOfficial5987Evidence: NOT_ESTABLISHED" in gate2-partA-step4-provenance-20261222.json: only patches 5983-5987 had been searched for Assist, and patch 5986 had not been compared for the three signed DLLs.
- Codex repeated the check for the five missing files on its own: all SAME.
- Limits: the patch packages are unsigned and come from a community archive. For the three signed DLLs the NetDragon signature stands by itself. For Assist.dll and mfcm90.dll the proof is only that the same bytes shipped in several separate patches and clients. Provenance says nothing about what Assist.dll does, so it stays Windows Sandbox only.
- Later the same day, after the owner confirmed these are the files he always used, the launcher was allowed to accept the three signed DLLs by exact hash (OriginalBaseline.cs).
