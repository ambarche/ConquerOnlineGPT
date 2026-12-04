-- Root-only local read-only maintenance observation. No row data or session identities.
SELECT VERSION() AS mysql_version, DATABASE()='albetros_recovery_task02_20261129' AS expected_schema,
 SUBSTRING_INDEX(CURRENT_USER(),'@',1)='root' AS expected_admin,
 @@performance_schema AS performance_schema_enabled;
SHOW SESSION STATUS LIKE 'Ssl_cipher';
SELECT COUNT(*) AS other_foreground_connections
 FROM performance_schema.threads WHERE TYPE='FOREGROUND'
 AND PROCESSLIST_ID IS NOT NULL AND PROCESSLIST_ID<>CONNECTION_ID();
SELECT COUNT(*) AS enabled_events_all_visible_schemas
 FROM information_schema.EVENTS WHERE STATUS='ENABLED';
SELECT COUNT(*) AS active_replication_appliers
 FROM performance_schema.replication_applier_status WHERE SERVICE_STATE='ON';
SELECT COUNT(*) AS active_replication_receivers
 FROM performance_schema.replication_connection_status WHERE SERVICE_STATE='ON';
SELECT COUNT(*) AS recovery_base_tables FROM information_schema.TABLES
 WHERE TABLE_SCHEMA=DATABASE() AND TABLE_TYPE='BASE TABLE';
SELECT COUNT(*) AS recovery_procedures FROM information_schema.ROUTINES
 WHERE ROUTINE_SCHEMA=DATABASE() AND ROUTINE_TYPE='PROCEDURE';
SELECT COUNT(*) AS recovery_triggers FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE();
SELECT COUNT(*) AS invalid_uid_rows FROM accounts WHERE UID<=0;
SELECT COUNT(*) AS duplicate_uid_groups FROM (SELECT UID FROM accounts GROUP BY UID HAVING COUNT(*)>1) AS d;
SELECT COUNT(*) AS index_name_conflicts FROM information_schema.STATISTICS
 WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='accounts' AND LOWER(INDEX_NAME)='ux_accounts_uid';
SELECT COUNT(*) AS account_claim_columns FROM information_schema.COLUMNS
 WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('accounts','characters') AND LOWER(COLUMN_NAME)='novicepackclaimed';
SELECT COUNT(*) AS account_rows FROM accounts;
SELECT AUTO_INCREMENT AS account_next_uid FROM information_schema.TABLES
 WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='accounts';
CHECKSUM TABLE accounts EXTENDED;
