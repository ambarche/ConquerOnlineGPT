# CHAT-5517-01 Emotion and HUD controls

Base checkpoint `f8602e9d4b7d0b91e4214c503638e663dd18f3e9`.

## Qualified contract

- Local original `Conquer.exe` SHA-256 `B6BA5AB8573EC073EA271F57B16FA14DE1C67BFB44EFD5AA7CFBFC0D3B488A62`, PE image base `0x400000`. At virtual addresses `0x46AF8B–0x46AFEC` and `0x4A15C4–0x4A1625`, the edit paths select `#0%d` for IDs below 10 and `#%d` for larger IDs. The formats are at `0x922508` and `0x922504`. The paths insert the token and advance the selection by three.
- `ini/EmotionIco.ini` lists IDs 0–67. `ani/EmotionIco.ani` declares 68 sections, 341 ordered frame references and 301 distinct frame paths. A raw count includes two lines outside their sections' declared frame counts. The reference renderer at `0x53A600–0x53A662` uses a 300 ms tick and the animation's frame count.
- `ani/Control.Ani` supplies the normal and pressed frames for Button50–55, Button57 and Button510–514. The candidate keeps the existing Dialog5 control hitboxes and popup input ownership. The picker uses the project's popup layout. Exact native picker geometry, original Add semantics and native handling of ambiguous manually typed tokens remain `[UNVERIFIED]`.
- The selected ASCII token travels in the existing 1004 message text. The focused probe verified encoding and decoding through production client code. Authenticated peer delivery and on-screen rendering remain pending.

## Reproduction

Run from the Windows workspace parent. `ChatHudAssets` holds existing locally qualified resources. Keep the extracted files and the built client in the isolated local workspace.

```powershell
$repo = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$base = "$repo\WORLD-INTEGRATION-5517"
$dotnet = "$repo\dotnet\dotnet.exe"
$authority = "$repo\REUSE-MOVEMENT-09\StableRealm\Public\authority.json"
& $dotnet run --project "$base\ChatEmotionAssets\ChatEmotionAssets.csproj" -c Release -- 'D:\CQ GPT\5517 client' "$base\ChatHudAssets" "$base\ChatEmotionArtwork-Verified"
& $dotnet build "$base\Source\src\OpenConquer.Client\OpenConquer.Client.csproj" -c Release --no-restore "-p:ClassicChatArtworkRoot=$base\ChatEmotionArtwork-Verified" "-p:OpenConquerCatalogAuthorityFile=$authority"
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$base\Stage-ChatEmotionHud.ps1"
```

The staging script runs the following checks against the candidate.

```powershell
$candidate = "$base\Candidate-ChatEmotionHud"
& $dotnet run --project "$base\ChatEmotionProbe\ChatEmotionProbe.csproj" -c Release
& $dotnet exec --runtimeconfig "$candidate\OpenConquer.Client.runtimeconfig.json" --depsfile "$candidate\OpenConquer.Client.deps.json" "$candidate\OpenConquer.Client.Tests.dll"
```

The authority SHA-256 matched the existing trusted pin `C3F52B86FB4047F7A3F461FFE4F7BB992F73CA6D07EC86D593AF32D23B0FE986`. The staging receipt records the exact candidate hashes and process exit codes.

## Results

- Client Release build PASS with zero errors and warnings. Client probe 20/20 PASS. Catalog preflight PASS with `SIGNED_REALM_READY` sequence `1796921322`. The patch passed both Git apply preflight and the reverse check against the applied Windows source.
- The first extraction encountered a reused DDS path. Staging now extracts each path once. The first probe counted two extra ANI lines and was corrected to use declared frame counts. The first signed preflight returned `System.Exception: Realm authority missing`. The successful rebuild passed the pinned authority explicitly.
- Candidate `Candidate-ChatEmotionHud` is staged and has SHA-256 `DDDBFDCFF0E925E28F1C47D8A4C1E023E8480D8A81F10A9EC3F01EF44332A767` for `OpenConquer.Client.dll`. Game/Login verified at PIDs 23576/15272 during this slice. The checkpoint contains source deltas and text receipts.
