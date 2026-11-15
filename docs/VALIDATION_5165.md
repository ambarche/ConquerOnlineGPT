# Client and adapter validation plan

The gameplay target is Classic 5165; the wire/client version is open. Candidate
5165 and 5518 adapters must be evaluated by the same evidence gates. A filename,
shared packet ID, successful unit test or legacy author claim does not establish
client compatibility.

| Gate | Acceptance evidence | Current status |
| --- | --- | --- |
| V0 Client identity | Exact `Conquer.exe` SHA-256, version/provenance, relevant assets, Windows build and updater behavior | Not run; no client selected |
| V1 Rights and redistribution | Client/source/assets and third-party terms recorded for intended use/distribution | Partial source audit; candidate client unresolved |
| V2 Windows 11 fresh build | Locked restore, Release build, all tests and CLI checks on Windows 11 with saved logs | Linux passed; Windows not run |
| V3 Transport | Loopback fragmentation/coalescing, partial sends, EOF, limits, cancellation, reconnect and no state leakage | PARTIAL: bounded protocol-neutral pump has synthetic chunk/partial-send/EOF/limit/fault tests; real socket, deadlines, cancellation/reconnect and loopback still not run |
| V4 Authentication | Independently specified request/password/redirect vectors, bad-login behavior, expiring one-use handoff token | PARTIAL: bounded 30-second single-process one-use ticket store tested; authentication, password/redirect vectors and persistence not implemented |
| V5 Handshake/crypto | Bounded DH fields, initial key/IV order, cipher mode/state transition and split-handshake tests | Static candidate evidence only |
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

Candidate 5165 currently has the strongest direct packet-family evidence from
Impulse/Korolos and preserved client/patch material, but no real successful login.
Candidate 5518 has broader Albetros system coverage, yet its archive label is not
runtime proof and its layouts contain later fields. The client decision remains
open until gates V0–V6 produce comparable results.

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
