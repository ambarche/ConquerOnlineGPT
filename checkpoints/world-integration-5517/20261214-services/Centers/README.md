# Preserve a clickable center for visible NPCs

Parent 61b6eeb7ce5cc562a664f4b508d5069b2b171741 keeps the earlier failing test and the diagnostic. This fixes the observed overlap of the 1061 name across the center of role 1211. Both 1211 and 5533 share one guest tile. The underlying issue was using one pass to arrange labels without knowing later actor bounds.

NpcInteractionView.DrawLabels first gathers visible models and label anchors. It reserves the middle quarter of each projected body using the existing HUD exclusion mechanism, then draws and registers only visible labels. This is a client layout choice based on the rendered bounds. It contains no NPC IDs, scene constants, new game contracts or input priority overrides. The original stable order for two overlapping models remains. Either role can be selected by its own visible name.

Run-20261214-211737-340 reproduced the prior center coordinates (478,344) and (366,260). The overlapping ID list changed from 1061,1211,5533 to 1211,5533. The test requires a real click and a script response for 1211, a separate label click, 1061 still visible, center clearance for every drawn model and the existing adjacent hit and blank area assertions. Both viewports passed 28 graphical assertions each, with some shared setup. Server cleanup, position and currency readback passed. Sandbox exit 0. Production TLS and signature verified catalog 1797279454. Client and probe built with 0 errors and 0 warnings. Reused the unmodified Game and launcher from B. No full-package or host acceptance.

The preparation body was run inline with C as the parent. The following sequence documents the patch, build, guest launch and subsequent audit on Ambaroski. Use Before/ModelCenters for rollback. Patches and manifests are normalized LF. The unmodified C binaries and the two sets of Windows logs are preserved separately. No BMP, database, key or protected art is committed.

~~~powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214D'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice ModelCenters
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Centers5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Centers5517.ps1" -Run
# After the guest exits
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Check-IntegratedCenters5517.ps1"
~~~

See ../Labels/OwnerQA.md for the unchanged 21 historical verdicts and proposed future checks.
