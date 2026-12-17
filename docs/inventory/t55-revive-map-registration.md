# T55 — Monster revive map/observer persistence
- Current cumulative Monster.Generate inserts monster once into Map and Kernel.Monsters; Revive does not itself remove/reinsert map object.
- Current Revive checks map and candidate tile, publishes Remove, clears Killed/Removed, updates Location/Health and publishes Spawn + Followup.
- Current Player.AddToScreenMobList resolves Map.Search(id), requires eligible live monster and successful SendWire, records screen entry and registers observer; ActiveMonsters re-enrolled in RegisterMonsterTarget.
- Source-bound 13/13 anchor checks PASS; previous exact cumulative BroadcastToScreen method fixture freshly run PASS 10/10.
- UNVERIFIED: external map worker may alter index/ownership; no full live Map.Insert/Search post-revive integration or client rendering was executed.
- No gameplay runtime promotion, server stop/restart or client wire change.
