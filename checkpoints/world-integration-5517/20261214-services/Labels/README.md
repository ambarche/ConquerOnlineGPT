# 5517 — NPC label placement and hit testing

Based on 2774acd3b1e380ea924ef4def52c4c443817e308. Retain the existing client owners and the pinned Game and launcher from B. The native reference comparison for this work is in ../../native5987-reference-integration-20261213.md. No change to any packet, NPC script, authorization check or live realm.

WorldHudRuntime.cs returns the actual rectangle at the final integer text origin after viewport clamping, spacing and overlap adjustment. NpcInteractionView.cs uses those rectangles first. Model bounds are secondary. Blank space between either is ordinary world space. The prior combined rectangle used a pre-layout Y and a post-layout width. A displaced name could be visible but select the wrong role.

## Runtime evidence

* Run-20261214-210911-045 failed on the first Pedlar frame. The subsequent diagnostic establishes owner 423 immediately and the asynchronous texture queue taking several frames. LabelTiming splits the assertions with the existing bounded timeout.
* Run-20261214-211056-550 failed at the center of the ClanOfficer model. There is an actual obstruction. At that location ID 1061 is drawn over the two bodies 1211 and 5533. LabelBody logs the collision, tests 1211 by its own name, and independently proves the unoccluded 10003 model route. The obstructed center is still open for correction.
* Run-20261214-211302-589 25 + 25 graphical checks, authenticated 1024×768 then 800×600. Real label pixels, empty space, two clients run sequentially on one fixture, correct Conductress menu and Pedlar icons on a shared tile, ClanOfficer name and GuildDirector body and portrait. The guest confirms both saves, no movement or debit, clean shutdown and exit 0. Log counts include repeated setup. Server and client assets and BMPs stay local. Raw Windows hashes are in Labels-Evidence.log, exports use LF.
* Client and probes 0 warnings and 0 errors. 377 resource pins, signed production catalog 1797279179. Host pins and evidence in Check-IntegratedLabels.log. OwnerQA.md preserves verdicts. No final owner testing or promotion. No client, Game, Login or supervisor active. Only 3306 listening among checked ports.

## Exact sequence

The preparation body was run inline with the workspace root as $base. Prepare-Labels5517.ps1 documents those operations. It rejects an existing C. Only run on a pristine copy with the local pinned prerequisites. The per-slice backups are stored under Before on Ambaroski. Use either IntegratedLabels.patch or the ordered four deltas. Verify the normalized manifests before applying. To roll back source, check and reverse the combined patch in its normalized tree or restore per-slice backups in reverse order. B is unchanged.

~~~powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214C'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice LabelBounds
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Labels5517.ps1"
foreach ($slice in 'LabelProbe','LabelTiming','LabelBody') {
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice $slice
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Labels5517.ps1" -Run
    # Wait for the isolated guest to exit before any further changes.
}
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Check-IntegratedLabels5517.ps1"
~~~

Those commands record the investigation. Do not rerun the failed probes on this staged candidate. Start-IntegratedLabels5517Sandbox.ps1 at the workspace root launches only the current isolated guest. Inside the guest the existing owner stops via C:\ChatRuntime\StartAlbetros.Loopback5517.exe --stop-local.
