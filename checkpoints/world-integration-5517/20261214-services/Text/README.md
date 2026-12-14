# 5517 — Overhead names and world chat

Parent 50c196d585d7742d002d9b424fb17b40b21f6c80. Candidate-Integrated5517-20261214E on Ambaroski is an internal Windows Sandbox build. No live activation. The earlier host launcher targets a different binary set.

## Result

The previous world-label path inherited the general HUD font style. Yellow on stone, black on dark scenery and white chat on pale ground had low contrast. This slice uses the existing 5517 NativeTextRenderStyle.MultiOffsetOutline and NativeTextRenderPassSequence. The eight single-pixel edge passes precede the original colored glyph. The light edge for black names and dark edge for other names and chat are presentation decisions. Exact retail use of these colors and this style in each scene remains [UNVERIFIED]. No new font, sprite, channel value, packet, gameplay rule or database schema.

Only the world log requests outlined chat. The text entry, log window, other HUD text, icons and inline Emotion parser retain their own behavior. World label origins allow for the one-pixel border and the chat exclusion area includes the outline. Actor-center protection and NPC selection are inherited from C and D.

| File under the workspace or candidate folder | Change since B |
|---|---|
| Source/src/OpenConquer.Client/UI/Hud/Rendering/WorldHudRuntime.cs | Actual post-layout label bounds, spacing and contrast |
| Source/src/OpenConquer.Client/World/NpcInteractionView.cs | NPC label and model rectangles, protected center strip |
| Source/src/OpenConquer.Client/World/ClientWorld.cs | Reserve space for the chat outline |
| Source/src/OpenConquer.Client/World/WorldServicesView.cs | Apply the style to world messages only |
| ProbeProject/Program.cs | Two login sessions, delivered Whisper, pixel sampling, model and label assertions |
| ProbeProject/VisualProbe.csproj | Bind the probe to each staged candidate |
| Input/ChatSandboxGuest.ps1 | Guest-only overlapping NPC scenario, both viewport runs and four cleanup receipts |

WorldText.patch and TextProbe.patch are the ordered D to E changes. IntegratedText.patch is the same combined delta. LabelsToText.patch and LabelsToText.json are the cumulative changes from Handoff 2774acd3b1e380ea924ef4def52c4c443817e308 to E. Use one representation only. Check-TextSources5517.ps1 verified all seven current source hashes and 16 pre-edit backups on Ambaroski. All source patch manifests use UTF-8 with LF and one terminal newline. The prior D candidate remains in its own directory. To undo the source change, check the after-hashes before restoring the Before/TextProbe and Before/WorldText backups in reverse order. For the entire series, continue with D and C in reverse order. Keep the staged copies and logs. No host rollback or live data migration was performed.

## Evidence

* Run-20261214-212323-641, production TLS and signature verification 1797279800. Network-disabled Windows Sandbox, actual login UI, two distinct authenticated characters per viewport. 39 + 39 graphical checks including setup. No synthetic owner verdict.
* NPC clicks resolved 10050, 423, 1211 and 10003. Guard1 level 200 vs hero level 50 retained black glyphs, 109 adjacent light pixels at each size. Plain messages and the received Light#09Dark Whisper rendered with an outline. The reply has 456 contrasting edge pixels on each viewport. Checked both saved frames. ChatAlice and ChatBob were test identities.
* Four session cleanups, two graceful realm stops, two zero-listener receipts, unchanged map, position, Silver and CP. SANDBOX_EXIT=0. Client and graphical probe built with zero warnings and errors. 377 resource hashes passed. No Game or launcher source change. Staged Game and supervisor are byte-identical to the previously built B pair. Check-IntegratedText.log and TextReceipt.json contain the exact pins. Host process count 0. Only MySQL on 3306 among the five inspected ports.
* Earlier 8-channel and Family lifecycle tests at 61a3a22d8ef8bd445c0a433c51da4e84d41e8285 and 56e49391e92be8e2880c010af33992f446c4aefa are historical headless results. The current graphical run exercises the affected rendered text and two-way Whisper. All-channel graphical acceptance on E is [UNVERIFIED]. See ../Labels/OwnerQA.md for all 21 unchanged owner outcomes.
* Original rendering source references on Ambaroski, read only. NativeTextRenderStyle.cs SHA256 9522FD86B89D9175B50516E7AA3A483D5A8793A000D6E8A27F15D9E0F8E1C285 and NativeTextRenderPassSequence.cs SHA256 B01DBEE596EAB1411A4472C26D1B43AA03B669B24595A831F893AAEF614D3415. Original images, binaries, DB, credentials and raw server logs stay local.

## Executed build and verification commands

Preparation ran inline using the contents documented by Prepare-Text5517.ps1. The following commands describe the recorded process and require the pinned local files. Do not reapply patches to the already patched workspace.

~~~powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214E'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice WorldText
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Text5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice TextProbe
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Text5517.ps1" -Run
# After the guest completed
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Check-IntegratedText5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Check-TextSources5517.ps1"
~~~

## Inspect or launch the same isolated guest

The first command checks existing pins, process paths, listening ports and recent log lines without starting services. The second starts the existing automatic Sandbox test. Neither starts a host gameplay session.

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214E\Check-IntegratedText5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Start-IntegratedText5517Sandbox.ps1"
~~~

Graceful shutdown is automatic inside the guest, with the following owner command only inside that guest. The owner log must contain GAME_GRACEFUL_STOP_CONFIRMED before checking listeners. Do not use a launcher from a different host build.

~~~powershell
& "C:\ChatRuntime\StartAlbetros.Loopback5517.exe" --stop-local
~~~

The archived guest and host checks record Run-20261214-212323-641. New runs produce distinct log directories. To inspect the latest evidence on Ambaroski use the read-only check or the following commands.

~~~powershell
Get-Process -Name OpenConquer.Client,Albetros.Game,Albetros.Login,StartAlbetros.Loopback5517 -ErrorAction SilentlyContinue | Select-Object Id,Path
Get-NetTCPConnection -State Listen | Where-Object { $_.LocalPort -in 443,5816,9959,9960,3306 } | Select-Object LocalAddress,LocalPort,OwningProcess
$last=Get-ChildItem -LiteralPath "D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214E" -Directory -Filter 'Run-*' | Sort-Object Name -Descending | Select-Object -First 1
Get-Content -LiteralPath "$($last.FullName)\SandboxRun.log" -Tail 18
Select-String -LiteralPath "$($last.FullName)\launch-loopback5517.log" -Pattern 'GAME_GRACEFUL_STOP_CONFIRMED|SESSION_CLEANUP_STEPS_|CCE_PACKET_FAILURE' | Select-Object -Last 10
~~~

## Remaining gates

No full-package or host acceptance. No new host runtime was activated. The existing startup path requires a local interactive TEST confirmation and the approved database secret. Full control and skill effect parity, five conflicting motion keys, original lottery admission and prize rules, player listing transactions, historical currency failure attribution, unconfirmed travel destinations and Family action 21 remain open. Verify against the matching 5517 scripts, assets and packet contracts before introducing behavior. Preserve the 3 PASS, 17 FAIL and 1 NETESTIRANO owner verdicts pending integrated qualification.
