# Client download research

**Current-policy note (2026-11-15):** exact 5165 remains a candidate and useful
historical baseline, not a mandatory final client. Classic 5165 gameplay is fixed;
5165 and 5518 adapters are evaluated through the same evidence gates.

Checked 2026-11-15. Scope: public release/download pages, small public archive
metadata responses, and bounded header checks. No client installer, launcher,
patcher, game EXE, or DLL was executed. No game/account login was performed.

**No clean, complete, exact-5165 client has been independently verified in this
research.** There is an actionable full-client download published as 5165, and a
better-preserved official-file baseline labelled 5156 that would require a verified
patch chain. A link/page claim is not proof of client compatibility.

## 1. Full client published as 5165: Legends Reborn

- [Publisher's complete PC-client download page](https://conqueronline.fizuxc0der.uk/5165/download.html).
- [Full ZIP kit](https://conqueronline.fizuxc0der.uk/downloads/5165/LegendsReborn-5165-Full-Installer.zip).
- [Publisher's SHA-256 checksum file](https://conqueronline.fizuxc0der.uk/downloads/5165/SHA256SUMS.txt).

The publisher labels this a complete Windows 5165 client rather than a patch or
launcher-only download. The ZIP kit includes a setup executable and data archive.
Its page explicitly targets Windows 10/11 and describes server-specific realms,
settings, and updater behavior. Those are publisher claims, not results of a local
Windows test. This is a **modified, server-branded client candidate**; its ability
to connect to Classic Evolution has not been established.

The webpage and checksum text were readable through the web tool. Following the
ZIP link reached a binary `application/zip` response that the web tool could not
render. A separate automated HEAD request returned HTTP 403. Therefore an
interactive download may work, but a complete download was not independently
performed or hashed here.

Published ZIP SHA-256 observed in the checksum file:

```text
10C8388EAF1C7B1C8563D9A6FA9380115F9A3973DE33005F9DA7BFDE379C1C1C
```

This is the **publisher's expected hash**, not a locally measured hash. Recheck
the current checksum file when downloading because the publisher updates its
release. Do not call the client clean/exact5165/reusable solely because its file
or webpage says 5165. Static inspection must identify `version.dat`, the main EXE,
assets, and server modifications; controlled Windows 11 testing must follow.

## 2. Preserved official-file baseline: 5156, not 5165

- [TQ Digital Games Archive index](https://tqarchive.org/).
- [Internet Archive item: Conquer Online v5156](https://archive.org/details/conquer-online-v5156).
- [Full archived installer: Conquer_v5156.exe](https://archive.org/download/conquer-online-v5156/Conquer_v5156.exe).
- [Public metadata for this item](https://archive.org/metadata/conquer-online-v5156).
- [Preserved 5000–5999 patch archive](https://archive.org/details/conquer-patches-5000-5999).
- [Patch bundle: enzf_5000_5999.rar](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar).
- [Public metadata for the patch bundle](https://archive.org/metadata/conquer-patches-5000-5999).
- [Browse individual patch members without downloading the entire bundle](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/).

CptSky's index identifies itself as a preservation catalog of publicly and freely
available official files, acknowledges Spirited's English-client archive, and
links the 5156 client and 5000–5999 patch bundle. It is a community preservation
index, not a current TQ-hosted release. Its English full-client list jumps from
5156 to 5207; **it does not list a full exact5165 installer**.

The Internet Archive metadata API responded and listed:

| Artifact | Listed size | Listed integrity information |
| --- | ---: | --- |
| `Conquer_v5156.exe` | 515,333,361 bytes | SHA-1 `f26373a5c981c8aa127365d0db3b83e74506b900`; MD5 `bf117648d3927f989b8a2822e8a52940` |
| `enzf_5000_5999.rar` | 1,392,709,743 bytes | SHA-1 `631029a0be809fe06ff6093c74ad496eb1e3a2dd`; listed file count 730 |

The full5156 installer also returned **HTTP200 to HEAD**, with Content-Length
515,333,361, on an Archive.org storage host. The individual-patch archive listing
returned **HTTP200**, and exposes these candidate next-patch downloads:

| Listed member | Listed uncompressed size |
| --- | ---: |
| [5157.exe](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/5157.exe) | 296,891 |
| [5158.exe](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/5158.exe) | 1,307,568 |
| [5159.exe](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/5159.exe) | 220,532 |
| [5160.exe](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/5160.exe) | 902,000 |
| [5161.exe](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/5161.exe) | 136,333 |
| [5162.exe](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/5162.exe) | 707,878 |
| [5163.exe](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/5163.exe) | 107,589 |
| [5165.exe](https://archive.org/download/conquer-patches-5000-5999/enzf_5000_5999.rar/5165.exe) | 214,264 |

There is no5164 member listed in this range. This is a list of **published
candidate patch files**, not a confirmed installation recipe. The member payloads,
individual download success, prerequisites, patch order, and finalversion were
not tested. Full1.39GB bundle download is therefore avoidable for acquiring
individual candidates, subject to Archive.org's member extraction availability.

The hashes above are archive metadata, not hashes calculated over downloaded
files. No local SHA-256 is known for either artifact. Neither full installer nor
patch bundle was downloaded or executed. This is an actionable preservation
route to investigate, not a claim that patching to5165 is already solved. Stop
at5165 once the necessary chain is proven; running an updater to the latest patch
would change the target. Do not relabel5156 as5165.

## Other checks and rejected shortcuts

- [Spirited's client download guide](https://cooldown.dev/topic/6-guide-client-downloads/)
  directs readers to preservation downloads and stresses matching client/server
  patch numbers. Its current primary page returned403/verification to automated
  fetches; search-indexed text was available. No antivirus-exclusion or unrelated
  installation instructions from that page were adopted.
- [Valor's full-client download page](https://valorconquer.com/downloads.php)
  labels its server5165 and links a full
  [ValorConquer.rar](https://valorconquer.com/ValorConquer.rar). The web tool reached
  a RAR content-type response; a separate HEAD request returned403. It is another
  server-branded candidate, not a verified clean baseline; no hash/download/test.
- [TrinityConquer](https://trinityconquer.eu/) separates a5165 test-client link from
  its connection patch. Its emulator/source purchase is a paid offering and is
  **not recommended as the next step**. No purchase or account access was made.
- The [current official client download page](https://www.conqueronline.com/downloads/)
  offers a current large client; it is not evidence of an exact5165 full download.
- Historical forum guides often point to unavailable hosts, hidden links, or
  separately modified EXEs. Those were not presented as verified full clients.

## Fit with future quests, garments, skins, and newer content

The uploaded C# sources implement **servers**. A server source, SQL/database
folder, GameMap index, or small Play.exe launcher does not replace a full client.
Keep a strict versioned protocol boundary from the local source audits: related
sources share message IDs while using different lengths/offsets. For example,
Korolos/Rikardo GeneralData is28+8/action16; Albetros is37+8/action20; Conquer9 is
41+8/action24. Copying a later client's EXE or combining all source folders would
not make these formats interchangeable.

Advanced quest rules, NPC dialog, kill/item objectives, progression state, and
rewards can be developed on the server using client-supported messages. That is
an implementation direction, not a declaration that every proposed quest feature
already works. Custom garments/skins additionally require compatible client
assets, IDs/configuration, model/texture/animation handling, and visual tests.
Later UI systems or new client rendering features cannot be obtained merely by
adding server code or importing another source archive. Port specific content
behind an explicit asset/protocol compatibility check while preserving5165.

Recommended immediate candidate for acquisition: the complete Legends Reborn ZIP
with its current published hash, classified as modified/unverified. Preferred
historical baseline investigation: preserved5156 plus a verified patch chain,
explicitly pending. Neither clears the real-client login, handshake, movement,
or5065-style Old Jump validation gates.
