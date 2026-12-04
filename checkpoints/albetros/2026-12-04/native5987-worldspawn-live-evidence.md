# Native5987 WorldSpawn live evidence

Installed Game SHA256: 692DAB754581223C4C80A14D4EEF2E1369320715E981CDCB42C7CB55C4DC90B5 (verified on device).

Owner runtime screenshots: native proof and handoff accepted, login completion stage 4, walk and jump accepted, position saved, HUD 1006/10017 and item 1008 full socket sends. NPC/monster visuals absent. Screen counts zero for displayed coordinates around (299,264) through (278,252) on map 1002. No visible entity send evidence in those excerpts. HUD rendering still fails; full socket send is not receiver acceptance.

Existing Albetros sql/FullBackup.sql contains 43 NPC rows and 86 monster spawn groups (624 requested monsters) for map 1002. Nearest NPC to (299,264) in that backup is (350,321), Chebyshev distance 57; nearest monster group (350,333), distance 69. At (278,252) nearest NPC distance 72. Both outside the existing screen radius of 18. These are backup data, not a live database query.

Read-only native map collision check: (350,321), (350,333), (350,340), (400,388), (409,388), (398,392), (406,390) all walkable; (342,318) blocked. Use (350,333) as first test area: existing backup NPCs at (350,321), (353,325), (350,327), (350,335), (350,337); monster groups at (350,333) and (350,340), both type 900. Actual runtime population, placement and type rendering unverified. Relog there to reset bounded screen diagnostic counter.

No game source, launcher, database or live process changed. Next: obtain live screen/entity logs in populated area, then qualify native map data against existing sources before any relocation. Do not extend screen radius or fabricate spawn rows.
