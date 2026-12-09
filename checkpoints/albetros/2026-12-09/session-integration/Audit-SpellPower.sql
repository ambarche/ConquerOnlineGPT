-- Read-only audit of the SpellTable UInt16 contract; no changes.
USE albetros_recovery_task02_20261129;
SELECT id, type, Name, level, sort, power FROM spellinfo WHERE id=1105;
SELECT id, type, Name, level, use_mp, power, `range`, distance, weapon_subtype, next_magic
FROM spellinfo
WHERE type NOT BETWEEN 0 AND 65535 OR use_mp NOT BETWEEN 0 AND 65535
   OR power NOT BETWEEN 0 AND 65535 OR `range` NOT BETWEEN 0 AND 65535
   OR distance NOT BETWEEN 0 AND 65535 OR weapon_subtype NOT BETWEEN 0 AND 65535
   OR next_magic NOT BETWEEN 0 AND 65535
ORDER BY id;
