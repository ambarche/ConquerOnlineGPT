# Monk, Pirate and Dragon-Warrior: set aside
Owner, 2026-12-23: this server has Trojan, Warrior, Archer, Ninja and Taoist (Water, Fire). The other three are not used by anybody; only a GM reaches them, with /job, /itemid and /skill. Nothing was deleted.
- Switch: `Structures.ClosedClasses` in src/ClassicEvolution.NativeBaseline/Game/Structures/Itemtype.cs. `Closed = false` and a build bring everything back.
- Backup copy of the rows and the script: `python scripts/Export-ClosedClasses.py` writes build/ClosedClasses-Backup (not in Git: data of the game). The two original .rar files hold them too.
| Class | Numbers | Items (first three digits) | Skills |
|---|---|---|---|
| Monk | 60 to 65 | 610 prayer beads, 136 frock, 143 headband; packs 720946, 720947 | 10381 RadiantPalm, 10390 Oblivion, 10395 TyrantAura, 10400 Serenity, 10405 SoulShackle, 10410 FendAura, 10415 WhirlwindKick, 10420 to 10424 elemental auras, 10425 Tranquility, 10430 Compassion, 10490 TripleAttack |
| Pirate | 70 to 75 | 611 rapier, 612 pistol, 139 coat, 144 and 145 hats; coats with class 70 to 75 in 132 | 11030 EagleEye, 11040 ScurvyBomb, 11050 CannonBarrage, 11060, 11070 GaleBomb, 11100, 11110 BladeTempest, 11120 BlackSpot, 11130 AdrenalineRush, 11140 Windstorm (names from the client; no server rows) |
| Dragon-Warrior | 80 to 85 | 617 nunchaku, 138 suit, 148 hood | 12120 to 12350 in the client; no server rows |
Closed for everybody below GM: character creation, buying, drops, picking up, wearing, packs, rewards, skill books, the Monk teacher (NPC 8314, not shown) and the Monk choice at rebirth. The build filters Shop.dat and emoneyshopv2.ini for everyone and keeps originals in owner-ini. Signed updates must carry compatible lists.
