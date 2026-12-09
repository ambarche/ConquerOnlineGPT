-- Read-only Albetros realm inspection. Use an authorized database account.
-- Run against albetros_recovery_task02_20261129 explicitly.
-- No DDL, DML, credentials, or game/account row contents.
SELECT DATABASE() AS selected_realm, VERSION() AS server_version;
SELECT schema_name FROM information_schema.schemata
 WHERE schema_name = 'albetros_recovery_task02_20261129';
SELECT table_name, table_type, engine
 FROM information_schema.tables
 WHERE table_schema = 'albetros_recovery_task02_20261129'
 ORDER BY table_name;
SELECT routine_name, routine_type, security_type
 FROM information_schema.routines
 WHERE routine_schema = 'albetros_recovery_task02_20261129'
 ORDER BY routine_name;
SELECT event_name, status FROM information_schema.events
 WHERE event_schema = 'albetros_recovery_task02_20261129'
 ORDER BY event_name;
SELECT trigger_name, event_object_table FROM information_schema.triggers
 WHERE trigger_schema = 'albetros_recovery_task02_20261129'
 ORDER BY trigger_name;
