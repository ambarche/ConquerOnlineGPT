# Source audit and selection

Current scope: **22 materialized attachments / 20 unique archive hashes**, plus
the separately acquired NewGeneration client. The latest ten repeated attachments
were not downloaded again because the user said they are already archived locally.

The complete decision matrix is [SOURCE_SELECTION.md](audit/SOURCE_SELECTION.md).
It covers version evidence, static completeness, architecture, defects, licensing
and the role assigned to every unique archive and NewGeneration.
The workspace-availability view and owner-facing comparison are maintained in
[SOURCE_INVENTORY.md](SOURCE_INVENTORY.md).

## Main result

Keep the fresh modular implementation as the current working core and recommended
final policy, pending explicit owner confirmation in `DECISIONS.md`. No legacy source
is simultaneously complete, tested, compatible with all required rules and clearly
licensed for wholesale adoption. This is not a claim that the fresh core is already
playable; transport, auth, storage, world and client integration remain planned.

Ranked reference roles:

1. Redux for organized world/repository/task/NPC architecture ideas.
2. Albetros 1.1/5518 for broader boundaries and later system comparison.
3. Impulse/Korolos for 5165-family protocol and six-class/Reborn comparison.
4. CSV3 for component/packet-registration ideas under explicit GPLv3 obligations.
5. Other families for narrow historical behavior and known-defect evidence.

Do not copy code with unresolved rights, and do not combine messages because IDs
or names match. CSV3 has GPLv3 evidence. ConquerServerBasic has a credit-retention
permission notice. Albetros 5518 has limited credit/community terms. Most other
cores lack a clear overall reuse grant and remain research references.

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
