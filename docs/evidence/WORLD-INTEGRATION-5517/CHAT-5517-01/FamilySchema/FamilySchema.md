# CHAT-5517-01 Family schema adoption

The adopter uses the existing `ClanMembership.review.sql` from the 5517 Family mappings. It checks the pinned named-pipe fixture's data directory and verifies its network setting, the `characters.UID` key, storage engines, mapped columns, defaults, name collation, indexes and triggers before writing. The DDL creates absent tables and checks the resulting layout. Reapplying it preserves rows. [DDL](../ControlsTransportResume/ChatControlsResumeServer/ClanMembership.review.sql)

## Verified on Windows MySQL 8.4

```powershell
$base = 'D:\CQ GPT\OpenConquerClient-Evaluation-cd02479\WORLD-INTEGRATION-5517'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$base\Check-ChatFamilySchema.ps1"
```

The script started a new MySQL data directory and a unique named pipe with TCP disabled. It tested initial adoption, reapplication, incompatible column rejection before DDL, restore into a fresh schema, fixture-row persistence after restart and graceful shutdown. Exit code 0. [Raw receipt](FamilySchema.log)

## Backup and rollback

The adopter takes a single-transaction dump of the quiesced isolated schema before DDL and records its SHA-256. MySQL DDL commits independently. If the second table creation fails, correct the cause and rerun the compatibility checks, or restore the verified pre-adoption dump into a fresh isolated schema. Verify the restored character rows and table inventory before pointing a stopped isolated candidate at the restored schema. Retain the original instance and dump until the restored candidate is verified.

The probe restored `BeforeAdoption.sql` into a fresh schema using the exact bytes and recovered both character rows. Both dump hashes and the local fixture directory appear in the receipt. Membership rows in this probe were seeded by SQL for schema verification. Transactional gameplay mutations and authenticated restart acceptance remain pending.
