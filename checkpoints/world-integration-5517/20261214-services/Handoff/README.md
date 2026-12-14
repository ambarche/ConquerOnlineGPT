# Same-build map and service checks

The Map.Insert and character motion changes in 922caaf directly affect world entry, visible NPC delivery, scene handoff and appearance after reconnect. Only affected cases were selected. This checkpoint changes guest sequencing and adds a read-only audit. There was no further production compilation. Client, Game, launcher and probe hashes match ../Combat/CombatReceipt.json. The guest restores the original disposable Pedlar position before the Conductress fixture reuses that tile. No changes to the host database.

| Run | Graphical checks | Observed result |
| --- | ---: | --- |
| Run-20261214-142957-335 | 23 | Two observers, armed attack, death, removal and fresh spawn |
| Run-20261214-143204-789 | 24 | Phoenix Castle to Market and back, then Twin City, negative slot check and 601 appearance |
| Same | 13 | Persistent item UID and Dura, authenticated re-entry and portal position |
| Same | 20 | Pedlar purchase, unauthorized pre-open request refused |
| Same | 19 | Pharmacist purchase, persisted balances and both items |
| Same | 25 | LadyLuck rules, two authenticated players contest one ShopFlag |

Both guests exited 0. Signed catalog sequences 1797254994 and 1797255122. The read-only script checks both pairs of raw logs, original receipt, source of the guest input, launcher and staged binary copies. It prints live processes and ports separately. The host process check found zero Game, Login, client or supervisor processes and only MySQL listening on 3306 among the selected ports. See the normalized log exports and SHA256SUMS. Assets and complete raw server logs stay on Ambaroski.

~~~powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214B'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice ServiceHandoff
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Integrated5517.ps1" -Run
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Check-IntegratedServices5517.ps1"
~~~

The two guest tests are engineering evidence. SandboxQualified and HostAccepted for the entire package remain false. No live promotion or owner QA is requested.
