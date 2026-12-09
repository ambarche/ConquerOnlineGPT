-- Read-only; no credentials or character identifiers.
USE albetros_recovery_task02_20261129;
SELECT COLUMN_NAME,COLUMN_TYPE,IS_NULLABLE,COLUMN_DEFAULT
FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='characters'
AND COLUMN_NAME IN ('Language','Donation');
SELECT COUNT(*) AS legacy_nobility_records FROM nobility;
SELECT COUNT(*) AS ranked_records FROM dyna_rank_rec;
SELECT COUNT(*) AS monster_definitions,
 SUM(action>65535) AS action_exceeds_uint16,
 MAX(action) AS largest_action
FROM monsterinfos;
SELECT COUNT(*) AS spawn_rows,
 SUM(m.id IS NULL) AS missing_monster_reference
FROM mobspawns s LEFT JOIN monsterinfos m ON m.id=s.SpawnMob;
SELECT COUNT(*) AS out_of_range_spawn_fields
FROM mobspawns WHERE Amount NOT BETWEEN 0 AND 65535
 OR Spread NOT BETWEEN 0 AND 65535 OR X NOT BETWEEN 0 AND 65535
 OR Y NOT BETWEEN 0 AND 65535;