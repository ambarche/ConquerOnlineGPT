# Future quests, garments and skins

Status: **PROPOSED**. This focused cosmetic/quest note is subordinate to
`ROADMAP.md`, `EVENT_IDEA_BACKLOG.md`, `EVOLUTION_STAGES.md` and
`ECONOMY_DESIGN.md`; it does not approve assets, rewards or a client version.

Classic 5165 is the gameplay target; the client version remains open. Server
sources, a launcher and map data cannot be merged into a complete client.

| Desired feature | Server work | Client/acceptance constraint |
| --- | --- | --- |
| Progression quests | Fresh quest state, prerequisites, counters, chains, atomic rewards and migrations | Use selected adapter's supported UI/messages; do not assume a modern quest tracker |
| Easier garment access | Quest/event/crafting rewards with validated ownership and persistence | Verify IDs, slots and appearance with two clients |
| New garments/skins | Versioned asset manifest and reviewed import/mapping pipeline | Validate rights, models, textures, animations, observers and missing-resource fallback |
| Modern systems | Separate opt-in feasibility work after login/movement baseline | Must not alter classic class/RB/combat rules or mix later packet layouts blindly |

Recommended order: selected client and world entry, authoritative movement/Old
Jump, one end-to-end quest, one garment reward, then a small validated cosmetic
pack. No quest engine, garment import or client patch is implemented yet.
