# Phase 6 — Windows 11 private 5517 GMTest

Updated 2026-11-17. This is the exact local procedure for the first physical
client observation. It does not claim a successful login. The current probe
sends the confirmed `1059` seed and records only whether/how many bytes the
client returns. It cannot authenticate, redirect or enter the game server.

**Current project status:** controlled compatibility validation was authorized,
but the physical procedure is `BLOCKED` at Step 2. Do not run the client from
this document alone; first obtain separate approval of a reviewed, reversible
endpoint method. The 2026-11-17 Linux validation did not execute Windows scripts
or the client and did not establish physical TCP.

## Safety boundary

- Use a Windows 11 VM or dedicated local test account as a standard user. Keep
  the VM NIC disconnected or host-only; do not bridge it to a public network.
- Do not open/forward a router or Windows Firewall port. The fresh host has no
  bind-address option and binds only `127.0.0.1`.
- Use a copy of the 5517 client. Do not run its launcher, patcher, archived
  server, DLL or any third-party `Server.dat` editor.
- The scripts never launch `Conquer.exe`. Launching the audited client remains
  an explicit manual Windows step after Defender scanning and endpoint setup.
- Use only disposable GMTest input. Never reuse an email, real username or real
  password. The probe log contains no payload, username, password, token, seed,
  hash or key. Do not commit PCAP/ETL files.

## Prerequisites

1. Windows 11 build 22000 or later with current Windows Security definitions.
2. Microsoft .NET SDK `10.0.404` x64 (`dotnet --version` must print `10.0.404`).
3. This repository at, for example, `C:\ClassicEvolution`.
4. A complete extracted copy of the audited 5517 client at, for example,
   `C:\GMTest\Client5517`. The preparation script checks these exact SHA-256s:

| File | SHA-256 |
| --- | --- |
| `Conquer.exe` | `b6ba5ab8573ec073ea271f57b16fa14de1c67bfb44efd5aa7cfbfc0d3b488a62` |
| `Server.dat` | `0b4d366786aa4498c7e470f10fd8bca716bc1d6cbda1eb3894666183f8327a90` |
| `version.dat` | `5078bca8d0b0f7f9d30f3c1883e2b42f6d616761d312331a6ca7dd5776d590a8` |

## Step 1 — verify without executing the client

Open PowerShell as the standard test user:

```powershell
Set-ExecutionPolicy -Scope Process RemoteSigned
Set-Location C:\ClassicEvolution
.\scripts\phase6\Prepare-GMTest.ps1 -ClientDirectory 'C:\GMTest\Client5517'
```

The script verifies Windows, SDK, the three physical client files, performs a
locked restore and Release build of fresh code, and runs only the new Phase 6
tests. Expected final JSON contains:

```json
{"Ready":true,"ClientVersion":5517,"ExecutedClient":false,"PublicListenerCreated":false,"Compatibility":"UNVERIFIED"}
```

Any hash/version/build/test error is a stop condition. Do not bypass the hash
check and do not replace a mismatched file.

## Step 2 — endpoint prerequisite (currently BLOCKED)

The physical client must be configured to use account endpoint
`127.0.0.1:9958`. The present `Server.dat` is binary/encrypted and its safe write
format has not been verified. `AutoPatch.dat` contains a patch endpoint, not a
confirmed account endpoint. Therefore:

1. Do not hex-edit `Server.dat`.
2. Do not download/use an unknown server editor or launcher.
3. Do not change `hosts` based on an unverified hostname.
4. Keep the original audited client copy unchanged.

Until a reviewed endpoint writer or a runtime-observed account hostname is
available, the real client step stops here. The observation server can still be
tested by automated loopback tests, but that is not a physical-client result.

## Step 3 — start the local observation host

After endpoint configuration is independently verified, open a second standard
PowerShell window:

```powershell
Set-Location C:\ClassicEvolution
.\scripts\phase6\Start-LoginObservation.ps1 -LoginPort 9958
```

Expected first JSON line contains `gmtest_5517_probe_started`,
`bindAddress=127.0.0.1`, `mode=seed-and-count-only` and
`compatibility=unverified`. The sanitized log is stored below ignored local path
`artifacts\gmtest\phase6`. Press `Ctrl+C` for graceful shutdown.

## Step 4 — manual physical-client observation

Only after Step 2 is resolved:

1. Confirm the VM has no public route and scan `C:\GMTest\Client5517` with
   Windows Security.
2. Manually start only the hash-verified `Conquer.exe` as the standard user. Do
   not use **Run as administrator** and do not run `play.exe`. The physical binary
   contains `blacknull`, and the independent CSV3 launcher source invokes
   `Conquer.exe blacknull`; this remains a runtime candidate, not proof. Run it
   manually from the client folder:

   ```powershell
   Set-Location C:\GMTest\Client5517
   .\Conquer.exe blacknull
   ```
3. If the login UI opens, enter deliberately non-secret dummy text created only
   for this observation. Do not use any real credential.
4. Observe the probe console, stop it with `Ctrl+C`, and do not retry repeatedly.

Expected evidence levels:

| Safe log result | Meaning | Not proof of |
| --- | --- | --- |
| No `transport_session/Started` | Client never reached `127.0.0.1:9958`; endpoint/bootstrap is still wrong | Any protocol failure |
| `SeedSent`, then `NoClientResponse` | TCP reached the probe and received the exact seed; client did not answer before EOF/timeout | Request layout, password crypto or login |
| `ClientBytesObserved` with count | Physical client answered the seed; request length/timing can be researched next | Authentication, redirect or compatibility |
| `ObservationLimitReached` | More than the 4096-byte evidence cap arrived; session was closed safely | Valid input |

## Evidence to return

Return only:

- the sanitized `.jsonl` file;
- Windows build and `dotnet --info` output;
- exact client file hashes and the visible client error text/screenshot;
- the endpoint/bootstrap method used and whether the UI opened.

Do not send a real username/password, raw process dump, TLS/crypto key, full
client, or public-server address. A narrowly scoped loopback PCAP is useful only
after we define deliberately non-secret test input and a secure evidence handling
procedure; it is not part of this first run.

## Current stop point and next gate

The first physical connection has **NOT RUN**. Even if client bytes are observed,
the next work is static/runtime confirmation of the request declared/wire length,
field offsets and login cipher. Only then may the adapter decode the dummy request,
invoke the existing authentication contract and encode a confirmed `1055`
response. Game redirect/DH and type `1052` follow as separate gates.
