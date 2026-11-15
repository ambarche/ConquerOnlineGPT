# Archived patches 5157–5165: downloaded and statically inspected

Date: 2026-11-15. Eight individual candidate patch files were fetched from the
[preserved official-patch bundle's member links](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/).
All eight returned HTTP200 and matched the previously listed sizes. Downloaded
total: **3,893,055 bytes** (about3.71MiB). The500MB5156 installer was not downloaded.
No patch program, game EXE, DLL, or loader was executed. These files were read as
data only, without Windows/Wine, CLR loading, reflection, or process launch.

Local quarantine/reference location:
`work/reference-inputs/official-patches/`. Do not place these files in the clean
C# build or imply that they have been installed.

## Measured downloads

| Member | Bytes | Locally measured SHA-256 |
| --- | ---: | --- |
| 5157.exe | 296,891 | `05484ac446e960bab961d3e91354b7b23662a441288b964a72ccb5de549bfc16` |
| 5158.exe | 1,307,568 | `1dc5e70d037785e6ab991ed94e6f7334596a2669e48f88c52949067a7cbd3798` |
| 5159.exe | 220,532 | `be1b21b79c30aab977bc2c6599b1b412fcaace73fd715b48dbcf6b0c10a39c5d` |
| 5160.exe | 902,000 | `609b872da2fc663f10616926a5521f218afb8fd6274611233ff6b966a1f42907` |
| 5161.exe | 136,333 | `d4a6a3101a1aa6f385bcc51a226ea84de99952d166441459e2d190bd0ea8689c` |
| 5162.exe | 707,878 | `1b743719290ea4e424896501fd845ad84aa886e7b9624a2e546b292380ae3eee` |
| 5163.exe | 107,589 | `adc991a22a76b0544f743864f70557fc4403fe0651bbfc47f0934de4a7a83c0c` |
| 5165.exe | 214,264 | `32c2acdc8c8c07f85a48212693583495113da2dd211c7a1e8eb4e660d5091f2c` |

Each direct URL follows this verified member-link pattern, with its patch number:
`https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/5165.exe`.
Full request/final URLs, status, size and hash: `official-patch-downloads.json`.

## Container and member-header results

All eight begin with `MZ` and contain a RAR4 signature at file offset
**103,424 (0x19400)**. They are self-extracting archive containers, not standalone
full clients. A bounded header-only parser walked their RAR4 blocks without
decompressing or executing them. Header CRC checks passed, every parsed archive
ended exactly at EOF, and no trailing bytes remained.

| Patch | RAR member records, including directory records | Selected contents |
| --- | ---: | --- |
| 5157 | 7 | AutoPatch configuration/executable, npc.ini, mounttype.dat, version.dat |
| 5158 | 147 | GameMap/item/monster data, effects/icons, version.dat |
| 5159 | 9 | StrRes.ini, merchant interface textures, version.dat |
| 5160 | 49 | Chat.dll, GameData.dll, RoleView.dll, item/magic data, icons, version.dat |
| 5161 | 4 | ChatTips.ini, MapDestination.dat, version.dat |
| 5162 | 34 | GameMap/item/monster data, map2009-7x and assets, version.dat |
| 5163 | 5 | AutoPatch configurations, Server.dat, version.dat |
| 5165 | 6 | StrRes.ini, version.dat, woods.DMap, three directory records |

**None of the eight lists a Conquer.exe member.** Their patches therefore do not
by themselves provide the main client executable. Patch5165 alone contains only:

- `ini/StrRes.ini`, declared uncompressed size52,070 bytes.
- `version.dat`, declared size4 bytes.
- `map/map/woods.DMap`, declared size6,938,392 bytes.
- Directory records `map/map`, `ini`, and `map`.

All `version.dat` payloads are compressed and depend on the preceding solid stream.
Their member-header declared CRC32 matches the ASCII patch number in each file's
name. This is a useful consistency check on the headers, **not decompressed-value
or payload-integrity verification**.

The installed libarchive backend reports
`RAR solid archive support unavailable` while advancing through these solid
archives. It therefore could not fully decompress them in this bounded step.
The separate header parser establishes names/sizes/declared checksums only;
compressed payload CRCs, actual version.dat contents, and inner files remain
unverified. Full header records: `official-patch-rar-headers.json`.
The libarchive partial-listing/error record: `official-patch-structure.json`.

## What this establishes about the patch chain

The eight small artifacts really can be downloaded now, contain plausible
incremental patch payloads, and consistently declare their named version numbers
in their version-file headers. The listing has5157,5158,5159,5160,5161,5162,5163,
5165; it has no5164 entry. No explicit prerequisite installer manifest was decoded
in this step. Do not invent5164 or assert that numeric sorting alone proves all
prerequisites.

The expected5156-to5165 sequence is now a **concrete candidate set**, with hashes
and member lists, rather than an unverified web suggestion. It is **not yet a
proven patching recipe**: the full base client has not been inspected, complete
decompression/overlay has not been verified, and no Windows11 launch/login was
tested. No cleanexact5165 runtime compatibility gate has passed.

Next technical work can safely decompress these archives with a trusted solid-RAR
reader into a separate staging directory, verify payload CRCs and version text,
compare all overwritten paths against the5156 base, and record the resulting
client manifest. This can be owned by the assistant; it does not require the user
to understand C# or patch source code. A real Windows11 launch/session still needs
an attached Windows execution environment or user-side runtime observations.
