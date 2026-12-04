-- Review-only live metadata audit for the existing isolated recovery schema.
-- Run using the dedicated runtime account, TLS required, private local password prompt.
-- No account/character/item rows, identifiers, secrets, DDL, DML or migrations.
START TRANSACTION READ ONLY;
SELECT VERSION() AS mysql_version,
       DATABASE()='albetros_recovery_task02_20261129' AS expected_schema,
       CURRENT_USER()='albetros_recovery_local@127.0.0.1' AS expected_identity,
       CURRENT_ROLE()='NONE' AS no_active_roles;
SHOW SESSION STATUS LIKE 'Ssl_cipher';

SELECT TABLE_NAME, ENGINE, TABLE_TYPE
FROM information_schema.TABLES
WHERE TABLE_SCHEMA=DATABASE()
AND LOWER(TABLE_NAME) IN ('characters','items','itemrefine','grounditemescrow','skills','proficiency','guild','guildattr','events','eventspawns','vote2','itemtype','itemaddition','cq_map','npcs')
ORDER BY TABLE_NAME;

SELECT TABLE_NAME,COLUMN_NAME,COLUMN_TYPE,IS_NULLABLE,COLUMN_DEFAULT,EXTRA
FROM information_schema.COLUMNS
WHERE TABLE_SCHEMA=DATABASE()
AND LOWER(TABLE_NAME) IN ('characters','items','itemrefine','grounditemescrow','skills','proficiency','guild','guildattr','events','eventspawns','vote2','itemtype','itemaddition','cq_map','npcs')
ORDER BY TABLE_NAME,ORDINAL_POSITION;

SELECT TABLE_NAME,INDEX_NAME,NON_UNIQUE,SEQ_IN_INDEX,COLUMN_NAME
FROM information_schema.STATISTICS
WHERE TABLE_SCHEMA=DATABASE()
AND LOWER(TABLE_NAME) IN ('characters','items','itemrefine','grounditemescrow','skills','proficiency','guild','guildattr','itemaddition','vote2')
ORDER BY TABLE_NAME,INDEX_NAME,SEQ_IN_INDEX;

SELECT TABLE_NAME,CONSTRAINT_NAME,COLUMN_NAME,REFERENCED_TABLE_NAME,REFERENCED_COLUMN_NAME
FROM information_schema.KEY_COLUMN_USAGE
WHERE TABLE_SCHEMA=DATABASE()
AND LOWER(TABLE_NAME) IN ('characters','items','itemrefine','grounditemescrow','skills','proficiency','guild','guildattr','itemaddition','vote2')
ORDER BY TABLE_NAME,CONSTRAINT_NAME,ORDINAL_POSITION;

-- Count-only schema gates; missing columns/tables are results, not migration instructions.
SELECT COUNT(*) AS claim_marker_columns
FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE()
AND LOWER(TABLE_NAME)='characters' AND LOWER(COLUMN_NAME)='novicepackclaimed';
SELECT COUNT(*) AS escrow_innodb_tables
FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()
AND LOWER(TABLE_NAME) IN ('items','grounditemescrow','itemrefine') AND ENGINE='InnoDB';
SELECT COUNT(*) AS guild_innodb_tables
FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()
AND LOWER(TABLE_NAME) IN ('characters','guild','guildattr') AND ENGINE='InnoDB';

-- Static game catalog only. No player-owned item or character data.
SELECT id,stack_limit,amount,amount_limit,gem1,gem2,magic1,magic3
FROM itemtype WHERE id BETWEEN 727026 AND 727050
OR id IN (410005,410901,601005,610005,421005,1050000,1001010,1000010,1060020,1060022,1060023,
721624,721623,1000020,1001020,1000030,1001030,1088001,1200000,1002000,1001040,723017,300000,
1002010,723700,721936,721939,721937,721938,722089,720946,1060024,120188,121188,1060021,
130109,131109,133109,134109,135109,136109)
ORDER BY id;
-- Existing ItemAdditionRepository normalizes non-weapons to type/10*10.
SELECT typeid,level,COUNT(*) AS matching_catalog_rows
FROM itemaddition WHERE typeid IN (130100,131100,133100,134100,135100,136100) AND level=2
GROUP BY typeid,level ORDER BY typeid;

COMMIT;
