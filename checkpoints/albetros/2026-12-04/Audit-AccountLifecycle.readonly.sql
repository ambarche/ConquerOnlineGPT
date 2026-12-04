-- Read-only metadata and aggregate counts; no account or character row values.
START TRANSACTION READ ONLY;
SELECT VERSION() AS mysql_version,DATABASE()='albetros_recovery_task02_20261129' AS expected_schema,
 CURRENT_USER()='albetros_recovery_local@127.0.0.1' AS expected_identity;
SHOW SESSION STATUS LIKE 'Ssl_cipher';
SELECT TABLE_NAME,ENGINE FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE()
 AND LOWER(TABLE_NAME) IN ('accounts','characters','items','item','skills','proficiency','friend','itemrefine','guild','guildattr','nobility','title','dyna_rank_rec','grounditemescrow') ORDER BY TABLE_NAME;
SELECT TABLE_NAME,COLUMN_NAME,COLUMN_TYPE,IS_NULLABLE,COLUMN_DEFAULT,EXTRA FROM information_schema.COLUMNS
 WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('accounts','characters','items','item','skills','proficiency','friend','itemrefine','guild','guildattr','nobility','title','dyna_rank_rec','grounditemescrow')
 AND LOWER(COLUMN_NAME) IN ('uid','username','name','owner','owner_id','player_id','userid','friend','id','item_id','guild_id','leader_id','spouse','user_id','obj_id','novicepackclaimed') ORDER BY TABLE_NAME,ORDINAL_POSITION;
SELECT TABLE_NAME,INDEX_NAME,NON_UNIQUE,SEQ_IN_INDEX,COLUMN_NAME,SUB_PART FROM information_schema.STATISTICS
 WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME) IN ('accounts','characters','items','item','skills','proficiency','friend','itemrefine','guild','guildattr','nobility','title','dyna_rank_rec','grounditemescrow') ORDER BY TABLE_NAME,INDEX_NAME,SEQ_IN_INDEX;
SELECT COUNT(*) AS unique_uid_indexes FROM (SELECT INDEX_NAME FROM information_schema.STATISTICS
 WHERE TABLE_SCHEMA=DATABASE() AND LOWER(TABLE_NAME)='accounts' AND NON_UNIQUE=0 GROUP BY INDEX_NAME
 HAVING COUNT(*)=1 AND MAX(CASE WHEN LOWER(COLUMN_NAME)='uid' AND SEQ_IN_INDEX=1 AND SUB_PART IS NULL THEN 1 ELSE 0 END)=1) AS uid_keys;
SELECT COUNT(*) AS duplicate_account_uid_groups FROM (SELECT UID FROM accounts GROUP BY UID HAVING COUNT(*)>1) AS duplicate_uids;
SELECT COUNT(*) AS duplicate_username_groups FROM (SELECT username FROM accounts GROUP BY username HAVING COUNT(*)>1) AS duplicate_names;
SELECT COUNT(*) AS orphan_character_count FROM characters c WHERE NOT EXISTS(SELECT 1 FROM accounts a WHERE a.UID=c.UID);
SELECT COUNT(*) AS duplicate_character_name_groups FROM (SELECT Name FROM characters GROUP BY Name HAVING COUNT(*)>1) AS duplicate_char_names;
SELECT COUNT(*) AS orphan_inventory_count FROM items i WHERE i.Owner<>0 AND NOT EXISTS(SELECT 1 FROM characters c WHERE c.UID=i.Owner);
SELECT COUNT(*) AS duplicate_skill_groups FROM (SELECT Owner,ID FROM skills GROUP BY Owner,ID HAVING COUNT(*)>1) AS duplicate_skills;
SELECT COUNT(*) AS duplicate_proficiency_groups FROM (SELECT Owner,ID FROM proficiency GROUP BY Owner,ID HAVING COUNT(*)>1) AS duplicate_profs;
SELECT TABLE_NAME,COLUMN_NAME,REFERENCED_TABLE_NAME,REFERENCED_COLUMN_NAME FROM information_schema.KEY_COLUMN_USAGE WHERE TABLE_SCHEMA=DATABASE() AND REFERENCED_TABLE_NAME IS NOT NULL ORDER BY TABLE_NAME,COLUMN_NAME;
SELECT COUNT(*) AS enabled_events FROM information_schema.EVENTS WHERE EVENT_SCHEMA=DATABASE() AND STATUS='ENABLED';
SELECT COUNT(*) AS visible_triggers FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE();
SELECT id,stack_limit,amount,amount_limit,gem1,gem2,magic1,magic3 FROM itemtype WHERE id=132006;
COMMIT;
