# Source audit and selection

Current scope: **22 materialized attachments / 20 unique archive hashes**, plus
the separately acquired NewGeneration client. The latest ten repeated attachments
were not downloaded again because the user said they are already archived locally.

The complete decision matrix is [SOURCE_SELECTION.md](audit/SOURCE_SELECTION.md).
It covers version evidence, static completeness, architecture, defects, licensing
and the role assigned to every unique archive and NewGeneration.
The workspace-availability view and owner-facing comparison are maintained in
[SOURCE_INVENTORY.md](SOURCE_INVENTORY.md).

## Main result — updated reuse evaluation

The owner reopened the final server-foundation decision. No legacy source is yet
simultaneously complete, runtime-tested, compatible with the confirmed rules and
clearly licensed for wholesale adoption; the fresh core is also not playable and
would require substantial gameplay implementation. Therefore this audit proposes
a **controlled hybrid bake-off**, not an immediate code hybrid:

1. primary legacy source candidate: **Albetros 1.1**, with the 5518-labelled fork
   used only to identify deltas;
2. primary client candidate: the already hashed physical **5517** client;
3. preserved safety layer: the current 20-project fresh solution and its 214
   recorded tests for contracts, transport, auth, RBAC/config and evidence;
4. independent classic reference: Korolos/Impulse for 5165-family behavior and
   six-class/Reborn comparison.

No folder is merged and no legacy binary/build is run by this recommendation.
Albetros must first pass source-rights, dependency, clean compile-readiness,
protocol-capture, persistence and bounded runtime gates. Failure returns the plan
to controlled behavior transfer into the fresh core without deleting either body
of evidence.

Ranked reference roles:

1. Albetros 1.1/5518 for the primary broad reuse bake-off and 5517 lineage check.
2. Redux for organized world/repository/task/NPC architecture ideas.
3. Impulse/Korolos for 5165-family protocol, classic behavior and six-class/Reborn comparison.
4. CSV3 for component/packet-registration ideas under explicit GPLv3 obligations.
5. Other families for narrow historical behavior and known-defect evidence.

Do not copy code with unresolved rights, and do not combine messages because IDs
or names match. CSV3 has GPLv3 evidence. ConquerServerBasic has a credit-retention
permission notice. Albetros 5518 has limited credit/community terms. Most other
cores lack a clear overall reuse grant and remain research references.

## Serious-candidate system matrix

Legend: `I` = implementation observed by static source reading only; `P` = partial
or ambiguous coverage; `B` = a concrete blocker/contradiction/defect was observed;
`U` = insufficient evidence; `T` would mean saved runtime evidence. Combined cells
such as `I/B` mean substantial code exists but a material defect blocks promotion.
**No legacy candidate has a `T` result.** Character “selection” is partial where
the source exposes only create/load for one role.

| Candidate | Auth/Login | Character create/select | World entry | Movement / 5065 Old Jump | Combat/skills | Six target classes |
| --- | --- | --- | --- | --- | --- | --- |
| Albetros 1.1 / 5518 delta | I/B | P | I/P | I / U | I/B | I, plus unwanted Monk |
| Korolos3 / Rikardo | I/B | P | I | I / U | I/B | I |
| Impulse Base 5165 | I/B | P | I/P | I / U | I | I |
| Redux 3.05 | I/B | P | P/B | I / U | I | B: no Ninja profession |
| CSV3 | B: client hook | P | P | I / U | I/B: Chi/later drift | B: Monk/Pirate drift |
| CoServer v2/V3 lineage | I/B | P | I/P | I / U | I | I |

| Candidate | Monsters/hunting/drops | Inventory/equipment | Composition | Banking/trading | NPC/quests | Reborn | Guild War | PvP/PvE events | DB/persistence | Anti-cheat/security |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Albetros 1.1 / 5518 delta | I | I | I | I | P | B: current invariants differ | I | I | I/B | B |
| Korolos3 / Rikardo | I | I | I | I | P | B: 3rd/4th paths and wrong 2nd threshold | I | P | B | B |
| Impulse Base 5165 | P | I | P | I | P | B: reviewed entry lacks required thresholds | U | U/P | I/B | B |
| Redux 3.05 | I | I | P | I | I/P | B: persisted model can reach three | P | P | I/B | B |
| CSV3 | I | I | P | I | P | U | P | P | B | B |
| CoServer v2/V3 lineage | I | I | I | I/B | P | P | I | P | B | B |

These statuses describe observed source, not correctness. Examples of concrete
breakage include fragmented-frame loss and ignored partial sends across several
families; plaintext/weak credential handling; SQL concatenation; Korolos combat
Potency and NPC paths for third/fourth Reborn; Redux missing Ninja and map
payloads; CSV3's password hook, missing CO2_CORE_DLL and Chi combat coupling;
Albetros native x86/global state/incomplete persistence transition; and v2/V3
unsafe framing, non-atomic item/economy writes and hash-identity defects. None
implements the new incident/test/Guide contracts.

## Strategy comparison — recommendation awaits owner approval

| Option | Reuse benefit | Main risk | Current conclusion |
| --- | --- | --- | --- |
| A. Modernize one legacy source | Maximum immediate gameplay/content code | Unknown runtime, unsafe coupling, dependencies and unresolved rights can make repair larger than it appears | Bake off Albetros; do not approve yet |
| B. Fresh core plus controlled transfers | Keeps 214-test foundation and clean ownership/security | Recreating missing world/gameplay may duplicate usable legacy work | Valid fallback, not automatically selected |
| C. Evidence-backed combined approach | Preserves tested infrastructure while validating one broad legacy donor | Becomes two engines if ownership is not decided before integration | **Recommended evaluation path**: one Albetros bake-off, no parallel gameplay implementations |

The smallest practical confirmation is a private Windows 11 5517 observation:
first prove a safe endpoint/bootstrap method, capture/redact the login request and
response boundaries, and compare them with Albetros 1.1/5518. This is a V0–V2
pair test, not approval to import gameplay. A mismatch or blocked rights/dependency
review prevents Albetros promotion.

## Important limitations

- CoEmu v2 has encrypted RAR headers and remains unread without a legitimate
  password and compatible reader.
- ExodusBinaries.zip is mislabeled RAR4. One IDE `.suo` is corrupt; all 60 selected
  source/project files were recovered with valid CRCs. Other payloads remain
  metadata-only and unverified.
- NewGeneration is a modified client labelled 5987, not a verified server/client
  baseline. Its binary behavior and 240 nested asset archives were not audited.
- Filename labels 5165, 5290, 5518, 6012/6020 and release numbers are not runtime
  proof. No real client or Windows compatibility gate has passed.
- Static review is not a security audit, load test or verification of historical
  account/database data. No credentials or legacy account records are reused.

## Detailed evidence

- [Latest family A audit](audit/SOURCE_FAMILY_A.md)
- [Latest family B audit](audit/SOURCE_FAMILY_B.md)
- [Archive recovery and nested audit](audit/ARCHIVE_RECOVERY.md)
- [Anti-cheat design](audit/ANTICHEAT_DESIGN.md)
- [Earlier Korolos findings](audit/KOROLOS3_FINDINGS.md)
- [Earlier Albetros/CoFuture findings](audit/OTHER_SOURCES_FINDINGS.md)
- [NewGeneration findings](audit/NEWGENERATION_FINDINGS.md)

Per-entry CSV inventories, source-comparison JSON and nested manifests are retained
under `docs/audit/`. Archived document instructions were treated as data rather
than user commands, and no unknown executable or assembly was run.
