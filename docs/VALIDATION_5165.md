# Client and adapter validation plan

The gameplay target is Classic 5165; the wire/client version is open. Available
4267, 5517, modified 5987 and 6090 clients must face the same evidence gates.
Exact 5165, 5187 and 5518 clients are not currently present. A filename, nearby
source version, shared packet ID, unit test or legacy claim is not compatibility.

| Gate | Acceptance evidence | Current status |
| --- | --- | --- |
| V0 Client identity | Exact `Conquer.exe` SHA-256, version/provenance, relevant assets, Windows build and updater behavior | PARTIAL: hashes/version labels recorded for available clients; provenance/Windows runtime unresolved |
| V1 Rights and redistribution | Client/source/assets and third-party terms recorded for intended use/distribution | Partial source audit; candidate client unresolved |
| V2 Windows 11 fresh build | Locked restore, Release build, all tests and CLI checks on Windows 11 with saved logs | Linux passed; exact Windows script prepared; Windows not run |
| V3 Transport | Loopback fragmentation/coalescing, partial sends, EOF, limits, cancellation, reconnect and no state leakage | PARTIAL: pump/listener plus 5517 seed observation tested for split bytes, EOF, deadlines, quotas, overload, budgets, 32-client load and graceful drain; physical-client/reconnect soak remain |
| V4 Authentication | Independently specified request/password/redirect vectors, bad-login behavior, expiring one-use handoff token | PARTIAL: protocol-neutral account/verifier/audit boundary and one-use handoff tested; password algorithm/store and client password/redirect vectors absent |
| V5 Handshake/crypto | Bounded DH fields, initial key/IV order, cipher mode/state transition and split-handshake tests | Physical static seed/response/connect offsets plus Albetros candidate; request length, response total size, DH bytes and runtime 5517 trace absent |
| V6 World entry | Real selected client creates/selects a dummy role and enters the expected map; reconnect and invalid-token cases pass | Not implemented |
| V7 Classic gameplay mapping | All six classes, Taoist level-40 choice, Reborn thresholds, +9/-5, VIP and display-only potency map correctly through the adapter | Domain tested; adapter not implemented |
| V8 Movement and Old Jump | Two clients observe authoritative walk/run/jump; measured 5065 reference defines arc, duration, cadence and collision tolerances | Not implemented / no reference measurement |
| V9 Live anti-cheat | Trusted detector, atomic snapshot/effects, restart/reconnect, all action gates and equal rules for staff/VIP pass integration tests | Policy tested; integrations absent |
| V10 Stability | Controlled soak, disconnect storms, persistence failure/recovery and bounded resource behavior with documented thresholds | Not implemented |

## Candidate comparison rules

For each candidate, record message direction, ID, declared/wire length, offsets,
field widths, trailer, crypto stage and provenance. Do not mix Redux 1005/1010,
Impulse/Korolos 10005/10010, Albetros extended layouts or Conquer9 fields based
on familiar names. Keep authentication and game framing separate.

5517 is the owner-approved primary GMTest candidate because it is physically
available, has Ninja asset evidence and is closest to the Albetros 5518 source
reference with less observed later drift than 5987/6090. This does not prove
5517↔5518 wire compatibility. Modified 5987 is the approved reserve candidate;
4267/6090 are comparison references. Final selection remains open until V0–V6
produce runtime evidence.

Static candidate details and contradictions are recorded in
`audit/CLIENT_5517_PROTOCOL_RESEARCH.md`. Only physical-client-confirmed message
shapes may be represented, and static structures still cannot be used for auth
or crypto until a real 5517 capture confirms direction, wire length and state.

## Old Jump evidence

Measure a known 5065 reference before choosing constants. Record start/end
position, distance, timestamps, animation duration, repeat cadence, frame rate,
collision/height outcome, corrections and a second observer. Use a monotonic
server clock and validate identity/map/destination on the server. A legacy source's
cooldown or distance constant alone does not prove the requested feel; some visual
behavior may require compatible client assets.

## Evidence handling

Use dummy local accounts and keep credentials/key material out of shared logs.
Every run records an evidence ID, code/client hashes, OS/SDK, preconditions,
expected result, actual result, artifacts and remaining uncertainty. Mark gates
PASS, FAIL, BLOCKED or NOT RUN explicitly. Promote redacted, independently checked
byte vectors into tests; keep hand-authored fixtures labelled synthetic.

The executable Windows procedure and sanitized evidence meanings are in
`PHASE_6_WINDOWS_GMTEST.md`. A reply-byte count is observation evidence only; it
is never labelled a login, handshake or compatibility PASS.
