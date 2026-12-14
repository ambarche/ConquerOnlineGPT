# 5517 equipped combat and monster lifetime

Apply after Market. The original Map.cs comes from Native5987-CumulativeSourceReview-20261207/after (SHA-256 8C9ED6C7A42A72D419B6445F1A39FAFC6E07717C01B4E181F9C67E0AA42AF89C). Server/MonsterThread.cs comes from ManagedLegacyIntegration-Checkpoint02-20261206/Source/Albetros.Game/Threads/Monster.cs (00A7E03DA81753EBFB216FE023BF22ED52426E09E0C0B7FBC149270338789EC3). The working overlay has its own copies. Each numbered change is represented by the same-name patch and normalized before/after JSON. Use either Combat601, LifeProbe, ObserverHydration, MobLifetime in sequence or IntegratedCombat601 then IntegratedMobLifetime. Both aggregate patches checked in reverse. Original local inputs, server scripts, image captures, maps and DB remain on Ambaroski.

## What changed

- 3dmotion.ini contains body families 1 to 4, 601, actions 320 and 401. The original loose streams exist and all eight are absent from the package. The build checks paths against the original index and SHA-256 pins. The existing renderer loads those eight resources with the single right-hand model 601000. Other equipment cannot inherit unarmed combat clips. Unknown off-hand combinations remain [UNVERIFIED].
- The local 330 fall track is selected only from the pinned motion and action-sound references (104.999.330 and the d_monster family). This is local playback triggered by the already decoded Kill. No action value was added to the wire. 144 unambiguous index entries qualified, one model observed. There is no claim about alternate retail variants, all rigs or visual effects. Conflicts 222000320, 224000320, 233000320, 233000330 and 233000401 remain excluded. C3RoleCatalog did not resolve them.
- Map.Insert published untracked roles before registration, then Player.UpdateBroadcastSet published the tracked spawn plus HP. The worker sent a raw removal and Revive retired the same registration a second time. Use the tracked player path on entry, route dynamic monster publication after insertion and retire the corpse registration once. Preserve the native path. The client holds the terminal frame until the server removes the role. The same UID receives a fresh playback object and absolute HP when it returns.

## Observed results

- Run-20261214-142120-889 failed at world phase 0. The observer test missed the initial hydration frames. No valid combat result.
- Run-20261214-142349-048 then detected two initial spawns, two removals and a total of three spawns. Its negative log is included.
- Run-20261214-142957-335 passed 23 checks after the publication fixes. Two authenticated accounts, model 104, body 3, 36 attack and 19 hit frames decoded. Actual attack and hit observed, HP 650 to 355 to 67 to 0, 36-frame fall held, one removal at 12.073 s, one return at 16.075 s, 650/650 restored on both clients. Guest ownership readback and both cleanups passed. The interval comes from the guest frequency 14 and the existing randomized worker schedule. This fixture uses an existing monster and item row in a disposable DB. It does not measure production respawn timing.

## Windows commands

~~~powershell
$w='D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517\Integrated5517-20261214B'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Inspect-RoleMotion.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Check-RoleCatalog.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice Combat601
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Integrated5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice LifeProbe
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Integrated5517.ps1" -Run
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice ObserverHydration
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Integrated5517.ps1" -Run
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Apply-Integrated5517.ps1" -Slice MobLifetime
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Build-Integrated5517.ps1"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$w\Stage-Integrated5517.ps1" -Run
~~~

The final build script contains both overlay references. The first build preceded the Map and MonsterThread changes. Use the final script with the combined sources. Combat-Evidence.log preserves each build and stage receipt plus the original Windows hashes. Log copies in Git are normalized to text.
