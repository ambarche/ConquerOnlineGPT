# Phase 6 — Windows 11 private 5517 GMTest
**2026-11-25 physical host preflight update:** The owner-authorized Windows PC has the exact SHA-256-matching 5517 `Conquer.exe`, `Server.dat` and `version.dat`. The original Windows signing certificate is reported revoked (`Get-AuthenticodeSignature`: `UnknownError`). The host has an active IPv4 default gateway, the existing isolated Hyper-V VM cannot be managed by the current Desktop Commander user, and the remote executor forbids the required `netsh` command. The new compiled GMTest `--preflight-5517-client <client-root>` performs a read-only gate and returned `BLOCKED` (exit 3) on Windows. **Do not start the client or work around a blocked command/security policy.** No native-client TCP/handshake has happened. Evidence: `docs/verification/5517-native-client-readonly-preflight-2026-11-25.json`.


Updated 2026-11-17. This is the exact local procedure for the first physical
client observation. It does not claim a successful login. The current probe
sends the confirmed `1059` seed and records only whether/how many bytes the
client returns. It cannot authenticate, redirect or enter the game server.

**Current project status:** the RSA/GZip/XML `Server.dat` format is now verified
read-only, but a custom file cannot be produced for the untouched client without
the unavailable official private key. The physical procedure remains `BLOCKED`
at the Windows network-redirection dry run below. Do not run the client from this
document alone. The 2026-11-17 Linux validation did not execute Windows scripts
or the client and did not establish physical TCP.

## Safety boundary

- Use a Windows 11 VM or dedicated local test account as a standard user. Keep
  the VM NIC disconnected or host-only; do not bridge it to a public network.
- Do not open/forward a router or Windows Firewall port. The fresh host has no
  default bind is still `127.0.0.1`. The explicitly selected,
  verified `--private-bind-ip <169.254.x.y>` option now supports only a
  gateway-free non-Default Hyper-V internal adapter. It is not an endpoint
  redirect for the unchanged original client.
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
# Run only if the account's existing Windows policy allows reviewed scripts.
# Do not change ExecutionPolicy to bypass a restriction.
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

## 2026-11-25 Hyper-V access gate — authorized management required

An authorized read-only host check found the `Conquer5517_test` VM config and disk/checkpoint files, but not management authorization. The current Desktop Commander token is **medium-integrity**, with built-in Administrators **deny-only**; the local `Hyper-V Administrators` group currently lists no members. `Get-VM` rejects the session with **required permission** denied. The `vmms` and `vmcompute` services are running, but guest power state and network isolation remain **UNKNOWN**.

Stop before Step 2 or any client launch. Only a user already authorized to manage the Windows host can approve standard UAC elevation or narrowly grant Hyper-V management permissions and provide a refreshed authorized connection. This document does **not** authorize changing security policy, manually editing Hyper-V VM configuration files, running unknown binaries, bypassing `netsh` policy, disabling certificate checks or substituting a physical network adapter. Retest VM management and guest isolation read-only after the authorization is legitimately resolved. Evidence: `docs/verification/5517-native-client-readonly-preflight-2026-11-25.json`.

## 2026-11-25 private Hyper-V switch/TCP proof and GMTest binding

With owner-controlled Hyper-V UI, the existing VM `Conquer5517_test` was
connected to an **Internal** switch (`New Virtual Switch`, its current
persisted name; the attempted rename failed). Guest `169.254.11.86` had no
shown default gateway or default IPv4 route. Host `169.254.68.168/16` has
forwarding disabled and no IPv4 default gateway on that internal interface.
A temporary host TCP listener accepted a connection from the VM
`169.254.11.86:49680` and was stopped, proving private TCP connectivity.
The existing GMTest seed observer was independently rebuilt on Windows and
verified bound to `169.254.68.168:15117`, sending an 8-byte seed to a
**host-origin** probe connection; a public bind request was rejected.

The existing observer now supports:
`ClassicEvolution.GMTest --realm-config <gmtest.json> --login-port <port> --private-bind-ip 169.254.68.168`

Do **not** infer original-client TCP or login success: no genuine 5517 client
was launched, and the original encrypted `Server.dat` still names an external
endpoint. The revoked signing certificate is also still unresolved. No route,
portproxy, NAT, firewall or binary changes were made. Evidence:
`docs/verification/5517-internal-vm-tcp-2026-11-25.json`.

## Step 2 — endpoint prerequisite (`PROPOSED / NOT TESTED` on Windows)

Read-only verification established that this exact `Server.dat` contains eleven
RSA-2048/PKCS#1 type-1 blocks wrapping GZip XML. All 94 selectable rows use the
literal address `208.96.34.46`; the first row, `GardenOfEden`, uses port `9964`.
The official private key is unavailable, so editing/re-encrypting the file for the
untouched executable is blocked. A `hosts` entry cannot redirect a literal IP.

The only candidate that preserves every client byte is an isolated Windows
network redirect. It uses only built-in Windows networking, but it has **not**
been executed in this project. Perform it first as a no-client dry run in a
disposable Windows 11 VM snapshot with the NIC disconnected or host-only.

Before any change, open an elevated PowerShell only for network setup and capture:

```powershell
$TestAddress = '208.96.34.46'
$ClientPort = 9964
$ProbePort = 9958
$Loopback = 'Loopback Pseudo-Interface 1'

Get-NetAdapter
Get-NetIPAddress -AddressFamily IPv4
Get-NetRoute -DestinationPrefix "$TestAddress/32" -ErrorAction SilentlyContinue
Get-Service iphlpsvc
netsh interface portproxy show all
Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue |
    Where-Object { $_.LocalPort -in $ClientPort,$ProbePort }
```

Stop if the literal address or `/32` route is already present, either port is
unexpectedly in use, the loopback alias is absent, the built-in IP Helper service
is not already running, or any non-loopback/public route could receive the
listener. Do not change service state, substitute a physical adapter or add a
firewall rule.

Start the fresh observation host from Step 3 in a second standard-user window so
it listens at `127.0.0.1:9958`. Then, in the elevated network-setup window, apply
the candidate setup:

```powershell
netsh interface ipv4 add address `
    name="$Loopback" address=$TestAddress mask=255.255.255.255 store=active
netsh interface portproxy add v4tov4 `
    listenaddress=$TestAddress listenport=$ClientPort `
    connectaddress=127.0.0.1 connectport=$ProbePort

netsh interface portproxy show all
Get-NetIPAddress -InterfaceAlias $Loopback -AddressFamily IPv4
Get-NetRoute -DestinationPrefix "$TestAddress/32" -ErrorAction SilentlyContinue
Test-NetConnection $TestAddress -Port $ClientPort -InformationLevel Detailed
```

`Test-NetConnection` is only a transport dry run. It may create a sanitized probe
session, but it is not a physical-client TCP result or handshake. If the dry run
fails, stop and roll back; do not add NAT, executable patches, DLL hooks or broad
firewall exceptions.

Mandatory rollback, successful or not:

```powershell
netsh interface portproxy delete v4tov4 `
    listenaddress=$TestAddress listenport=$ClientPort
netsh interface ipv4 delete address `
    name="$Loopback" address=$TestAddress

netsh interface portproxy show all
Get-NetIPAddress -AddressFamily IPv4
Get-NetRoute -DestinationPrefix "$TestAddress/32" -ErrorAction SilentlyContinue
```

Take before/after command output and confirm that the proxy and address are gone.
Only after one separately approved apply/test/rollback cycle succeeds may the same
narrow rule be re-applied for Step 4. Original `Conquer.exe`, `Server.dat`, DLLs
and every other client file remain hash-identical throughout.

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
