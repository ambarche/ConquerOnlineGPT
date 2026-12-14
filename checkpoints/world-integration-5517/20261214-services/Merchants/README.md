# 5517 retail services on Ambaroski

Incremental source checkpoint on top of the 20261214-repair/Travel source. Start from the exact integrated source, the new B overlay and the existing local references. Merchants.patch then MerchantProbe.patch are the applied changes with normalized pre/post SHA-256 manifests. IntegratedMerchants.patch is the combined alternative, checked in reverse against the patched mirror. The Windows patch tool checks each original, saves backups, then validates forward and reverse applications. Preserve the previous candidate and copy of the server.

The local 5517 Npc.ini, Shop.dat, zf.sql cq_npc (dump SHA256 02387CE6332897EB5D7EC200AA71FD90586F4F1A031DB9013E5C3B6B2484505D) and Albetros Shop.dat agree on the two type 1 merchants. 26 and 16 items verified. Prices come from itemtype. The existing OpenShop, OpenUpgrade, item purchase and TryNativeShopBuy routes provide the wire and mutation contracts. First click selects and shows price, second click buys one. This local UI choice is not a claim of exact retail mouse parity. Client prices are informative. The server rechecks stock, price, merchant identity, owner, distance, inventory, session and funds. Both shop tests used the signed catalog and isolated guest provisioning. Test screen images, local resources, certificates and the database remain on Ambaroski.

## Commands from the Windows workspace

~~~powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214B'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice Merchants
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Integrated5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice MerchantProbe
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Integrated5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Integrated5517.ps1" -Run
~~~

First compiler attempt produced nine analyzer diagnostics in Build-135906.log. Corrected in MerchantProbe. See Build-140056.log and Stage-140108.log for the successful runs including signed catalog sequence 1797253276. MerchantReceipt.json records pre-run identity only. Run-20261214-140119-922.log and the server excerpt establish guest results. Both negative requests were rejected. Each valid purchase delivered one item and left CP unchanged. Both persisted after the guest database restarted. No host activation, full qualification or owner signoff. Unrelated previous scenarios were skipped.
