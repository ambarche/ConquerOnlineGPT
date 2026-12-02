-- Recovery schema adaptation of existing Audit-LiveDatabase.sql.
-- Review only; run solely in a separately authorized local TLS session.
-- This script does not create, grant, rotate, import or update anything.
-- Privilege visibility is limited to the connected account; no full isolation claim.
SELECT CURRENT_USER()='albetros_recovery_local@127.0.0.1' AS expected_runtime_identity,
       CURRENT_ROLE()='NONE' AS no_active_roles,
       DATABASE()='albetros_recovery_task02_20261129' AS expected_default_schema;
SELECT @@GLOBAL.bind_address AS configured_bind_address,
       @@GLOBAL.require_secure_transport AS secure_transport_required,
       @@GLOBAL.port AS configured_port;
SHOW SESSION STATUS LIKE 'Ssl_cipher';

-- The direct schema grants expected by the reviewed existing launcher.
SELECT COUNT(DISTINCT CASE WHEN PRIVILEGE_TYPE IN
 ('SELECT','INSERT','UPDATE','DELETE','EXECUTE') THEN PRIVILEGE_TYPE END) AS required_schema_privileges,
 SUM(CASE WHEN PRIVILEGE_TYPE NOT IN
 ('SELECT','INSERT','UPDATE','DELETE','EXECUTE') OR IS_GRANTABLE='YES'
 THEN 1 ELSE 0 END) AS unexpected_or_grantable_schema_privileges
 FROM information_schema.SCHEMA_PRIVILEGES
 WHERE GRANTEE=CONCAT(QUOTE('albetros_recovery_local'),'@',QUOTE('127.0.0.1'))
 AND TABLE_SCHEMA='albetros_recovery_task02_20261129';
SELECT COUNT(*) AS visible_global_non_usage_privileges FROM information_schema.USER_PRIVILEGES
 WHERE GRANTEE=CONCAT(QUOTE('albetros_recovery_local'),'@',QUOTE('127.0.0.1'))
 AND (PRIVILEGE_TYPE<>'USAGE' OR IS_GRANTABLE='YES');
SELECT COUNT(*) AS visible_other_schema_privileges FROM information_schema.SCHEMA_PRIVILEGES
 WHERE GRANTEE=CONCAT(QUOTE('albetros_recovery_local'),'@',QUOTE('127.0.0.1'))
 AND TABLE_SCHEMA<>'albetros_recovery_task02_20261129';

-- Read-only validation. Run through an authorized local MySQL session.
-- No passwords, account names or tokens are selected.
SELECT VERSION() AS mysql_version, @@SESSION.sql_mode AS session_sql_mode;
SELECT COUNT(*) AS tables_found FROM information_schema.TABLES
 WHERE TABLE_SCHEMA='albetros_recovery_task02_20261129' AND TABLE_TYPE='BASE TABLE';
SELECT COUNT(*) AS procedures_found,
 SUM(SECURITY_TYPE='INVOKER') AS invoker_procedures
 FROM information_schema.ROUTINES
 WHERE ROUTINE_SCHEMA='albetros_recovery_task02_20261129' AND ROUTINE_TYPE='PROCEDURE';
SELECT TABLE_NAME,ENGINE FROM information_schema.TABLES
 WHERE TABLE_SCHEMA='albetros_recovery_task02_20261129'
 AND TABLE_NAME IN ('accounts','characters','item','items','patch_notes');
SELECT TABLE_NAME,COLUMN_NAME,COLUMN_TYPE,IS_NULLABLE
 FROM information_schema.COLUMNS
 WHERE TABLE_SCHEMA='albetros_recovery_task02_20261129'
 AND TABLE_NAME IN ('accounts','characters','item','items','patch_notes')
 ORDER BY TABLE_NAME,ORDINAL_POSITION;
SELECT ROUTINE_NAME,SQL_MODE,SECURITY_TYPE FROM information_schema.ROUTINES
 WHERE ROUTINE_SCHEMA='albetros_recovery_task02_20261129'
 AND ROUTINE_NAME IN ('GetLatestPatchNotesVersion','GetLatestPatchNotes',
 'GetUserEquipment','GetUserPackage','DeleteUserRefineries');
SELECT COUNT(*) AS account_count FROM albetros_recovery_task02_20261129.accounts;
SELECT COUNT(*) AS character_count FROM albetros_recovery_task02_20261129.characters;
SELECT COUNT(*) AS duplicate_username_groups FROM
 (SELECT username FROM albetros_recovery_task02_20261129.accounts
 GROUP BY username HAVING COUNT(*)>1) AS duplicate_groups;
SELECT COUNT(*) AS orphan_characters FROM albetros_recovery_task02_20261129.characters c
 LEFT JOIN albetros_recovery_task02_20261129.accounts a ON a.UID=c.UID WHERE a.UID IS NULL;
SELECT COUNT(*) AS patch_note_count FROM albetros_recovery_task02_20261129.patch_notes;
