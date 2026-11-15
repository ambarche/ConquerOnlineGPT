> Historical snapshot. Superseded by current PROJECT_SPEC.md and STATUS.md.

# Fresh architecture and evidence boundaries

Generated 2026-11-15 from the direct user request and accessible source archives.
Original project AGENTS/spec/task documents are unavailable and must be reconciled
before claiming conformance to their first phase.

```text
ClassicEvolution.Server (offline composition and diagnostics)
  ├── ClassicEvolution.Core (target constraints, strict configuration)
  └── ClassicEvolution.Protocol5165 (candidate decrypted game envelopes)

ClassicEvolution.Core.Tests         -> Core
ClassicEvolution.Protocol5165.Tests -> Protocol5165
```

There is no dependency on an archived project, assembly, native library, database,
launcher, or Windows Forms. The SDK is pinned; NuGet versions and transitive
resolutions are recorded in package lock files. Release builds treat warnings as
errors. Runtime state and captures are excluded from version control.

Albetros1.1 motivates host/library boundaries, repository interfaces, and explicit
scheduled work. Its global Kernel, Login-to-Game coupling, native DLL dependencies,
and machine-specific configuration are not reproduced. Empty projects and guessed
persistence abstractions are deferred until a concrete feature needs them.

## Implemented contracts

`ProjectSettings` fixes the protocol target at 5165, labels Old Jump as pending,
and refuses a configuration flag that claims verified client compatibility.
`SettingsLoader` rejects missing, duplicate, unknown, malformed, null, or unsupported
configuration. All three documented fields are required.

`CandidateGameFrameReader` implements only the Korolos-observed decrypted,
post-handshake game envelope: little-endian uint16 declared length, uint16 type,
payload, eight trailer bytes. The declared length includes the four-byte header
and excludes the trailer. The inbound trailer contents are **unknown**; no invented
`TQClient` check is used. Type-specific fields and packet IDs are not validated.

The default declared-length cap of 4096 is a **local diagnostic resource limit**,
not a proven 5165 maximum. The library allows an explicit cap up to 65535. It
copies each complete frame into owned storage. A decoder buffers at most cap+8
bytes, retains partial data, emits every complete frame in order, rejects malformed
lengths before buffering bodies, and fails at truncated EOF. Consumer exceptions
fault the stream; callbacks cannot reenter it. Successful EOF seals it.

Authentication, redirect, handshake, encryption, and gameplay decoding must have
separate contracts. Korolos authentication redirect declares all 32 bytes; applying
the game length+8 rule there would be wrong. Encrypted bytes must not enter this
game decoder before a verified handshake and per-connection cipher transition.

## Next boundaries, when supported by evidence

Implement a transport with per-connection buffers, cancellation, partial-send
handling, limits and deadlines. Keep crypto state per connection. Define auth/game
handoff contracts independently of hosts; use cryptographic randomness and expiring,
single-use tokens. Account persistence and map loaders need validated formats before
implementation; competing legacy database backups are not interchangeable.

Movement policy belongs outside protocol serialization. Validate actor identity,
map, destination collision, distance and a monotonic timing policy on the server.
5065 animation/timing requirements need a measured reference before choosing values;
no Korolos cooldown is relabeled as a validated 5065 profile.
