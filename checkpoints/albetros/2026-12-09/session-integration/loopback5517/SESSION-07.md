# SESSION-INTEGRATION-07 — isolated 5517 candidate
Base: 7e0f4ebf4b06dea3ae36d535e54983193e718a0c.
Owner client build receipt exit 0; verified client SHA256 896C82356377FB912AB2D72405946FC085E22249DFEC9C7DE95830DFD2E91453, authority EF6F0C52D01416BD9FB08509D121A078CB937E754D77697FBEB4FD1AE959D854; content directory exists.
Physical candidate: D:\CQ GPT\Albetros-Validation\SessionIntegration-20261209\Loopback5517\IsolatedRuntime-20261209.
85 pinned runtime/rollback files and 1770 staged assets (including unexecuted NPC scripts). Local IsolatedRuntimeReceipt.json and AssetInventory.json. Existing installation unchanged. Three old EXE and two config rollback copies preserved. No archives, old map EXE, or excluded legacy native crypto copied by staging.
Adapted owner Program.IsolatedLoopback5517.cs uses its own application directory, compiles exit 0, one CS0162 warning from intentional review-only startup rejection; output SHA256 FCBF94167EC1B1A50D373B6CC3211831962F4AB14A75C4535DA899E732C5E620.
Old runtime rights/trust remain incomplete. Isolated candidate is not authorization to start Game/Login. --loopback-check is file/hash verification only; --loopback is intentionally refused in this review build. No server startup or live login verified. No repeated synthetic/transactional tests.
Client launch after authorized local startup (fresh matching signed catalog): 
```powershell
$h = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479'
$c = Join-Path $h 'SessionIntegration06-Client-20261209-155636'
Set-Location $c
& "$h\dotnet\dotnet.exe" "$c\OpenConquer.Client.dll" --content-root "$c\content\retail-5517\payload" --window-size 1280x720 --window-mode resizable --presentation fit
```
Next: resolve exact local-use/runtime trust and review scripted NPC assets; then verify startup and real authentication/world entry. Native 5987 remains reserve; endpoint unverified.