-- Local-only restore comparison; run against quiescent source and qualified isolated target separately.
-- Never upload result: checksums/definition digests are private integrity evidence.
SELECT DATABASE() AS inspected_schema,VERSION() AS mysql_version;
SELECT TABLE_NAME,TABLE_TYPE,ENGINE,TABLE_COLLATION,AUTO_INCREMENT
 FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() ORDER BY TABLE_NAME;
SELECT TABLE_NAME,ORDINAL_POSITION,COLUMN_NAME,COLUMN_TYPE,IS_NULLABLE,COLUMN_DEFAULT,EXTRA,COLLATION_NAME
 FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() ORDER BY TABLE_NAME,ORDINAL_POSITION;
SELECT TABLE_NAME,INDEX_NAME,NON_UNIQUE,SEQ_IN_INDEX,COLUMN_NAME,SUB_PART
 FROM information_schema.STATISTICS WHERE TABLE_SCHEMA=DATABASE() ORDER BY TABLE_NAME,INDEX_NAME,SEQ_IN_INDEX;
SELECT ROUTINE_NAME,ROUTINE_TYPE,SECURITY_TYPE,SQL_MODE,SHA2(ROUTINE_DEFINITION,256) AS definition_digest
 FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA=DATABASE() ORDER BY ROUTINE_NAME;
SELECT COUNT(*) AS visible_triggers FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA=DATABASE();
SELECT COUNT(*) AS visible_events FROM information_schema.EVENTS WHERE EVENT_SCHEMA=DATABASE();
SELECT 'accounts' AS table_name,COUNT(*) AS exact_rows FROM `accounts`
UNION ALL
SELECT 'bugs' AS table_name,COUNT(*) AS exact_rows FROM `bugs`
UNION ALL
SELECT 'characters' AS table_name,COUNT(*) AS exact_rows FROM `characters`
UNION ALL
SELECT 'chatlogging' AS table_name,COUNT(*) AS exact_rows FROM `chatlogging`
UNION ALL
SELECT 'cq_map' AS table_name,COUNT(*) AS exact_rows FROM `cq_map`
UNION ALL
SELECT 'droprules' AS table_name,COUNT(*) AS exact_rows FROM `droprules`
UNION ALL
SELECT 'dyna_rank_rec' AS table_name,COUNT(*) AS exact_rows FROM `dyna_rank_rec`
UNION ALL
SELECT 'events' AS table_name,COUNT(*) AS exact_rows FROM `events`
UNION ALL
SELECT 'eventspawns' AS table_name,COUNT(*) AS exact_rows FROM `eventspawns`
UNION ALL
SELECT 'friend' AS table_name,COUNT(*) AS exact_rows FROM `friend`
UNION ALL
SELECT 'guild' AS table_name,COUNT(*) AS exact_rows FROM `guild`
UNION ALL
SELECT 'guildattr' AS table_name,COUNT(*) AS exact_rows FROM `guildattr`
UNION ALL
SELECT 'item' AS table_name,COUNT(*) AS exact_rows FROM `item`
UNION ALL
SELECT 'itemaddition' AS table_name,COUNT(*) AS exact_rows FROM `itemaddition`
UNION ALL
SELECT 'itemrefine' AS table_name,COUNT(*) AS exact_rows FROM `itemrefine`
UNION ALL
SELECT 'items' AS table_name,COUNT(*) AS exact_rows FROM `items`
UNION ALL
SELECT 'itemtype' AS table_name,COUNT(*) AS exact_rows FROM `itemtype`
UNION ALL
SELECT 'levexp' AS table_name,COUNT(*) AS exact_rows FROM `levexp`
UNION ALL
SELECT 'message' AS table_name,COUNT(*) AS exact_rows FROM `message`
UNION ALL
SELECT 'mobspawns' AS table_name,COUNT(*) AS exact_rows FROM `mobspawns`
UNION ALL
SELECT 'mobspawnsold' AS table_name,COUNT(*) AS exact_rows FROM `mobspawnsold`
UNION ALL
SELECT 'monsterinfos' AS table_name,COUNT(*) AS exact_rows FROM `monsterinfos`
UNION ALL
SELECT 'monsterinfosold' AS table_name,COUNT(*) AS exact_rows FROM `monsterinfosold`
UNION ALL
SELECT 'news' AS table_name,COUNT(*) AS exact_rows FROM `news`
UNION ALL
SELECT 'nobility' AS table_name,COUNT(*) AS exact_rows FROM `nobility`
UNION ALL
SELECT 'npcs' AS table_name,COUNT(*) AS exact_rows FROM `npcs`
UNION ALL
SELECT 'npcscript' AS table_name,COUNT(*) AS exact_rows FROM `npcscript`
UNION ALL
SELECT 'patch_notes' AS table_name,COUNT(*) AS exact_rows FROM `patch_notes`
UNION ALL
SELECT 'portals' AS table_name,COUNT(*) AS exact_rows FROM `portals`
UNION ALL
SELECT 'proficiency' AS table_name,COUNT(*) AS exact_rows FROM `proficiency`
UNION ALL
SELECT 'refinery' AS table_name,COUNT(*) AS exact_rows FROM `refinery`
UNION ALL
SELECT 'refinerytype' AS table_name,COUNT(*) AS exact_rows FROM `refinerytype`
UNION ALL
SELECT 'skills' AS table_name,COUNT(*) AS exact_rows FROM `skills`
UNION ALL
SELECT 'sobs' AS table_name,COUNT(*) AS exact_rows FROM `sobs`
UNION ALL
SELECT 'spellinfo' AS table_name,COUNT(*) AS exact_rows FROM `spellinfo`
UNION ALL
SELECT 'title' AS table_name,COUNT(*) AS exact_rows FROM `title`
UNION ALL
SELECT 'vote' AS table_name,COUNT(*) AS exact_rows FROM `vote`
UNION ALL
SELECT 'vote2' AS table_name,COUNT(*) AS exact_rows FROM `vote2`
UNION ALL
SELECT 'website' AS table_name,COUNT(*) AS exact_rows FROM `website`
UNION ALL
SELECT 'websitefaq' AS table_name,COUNT(*) AS exact_rows FROM `websitefaq`
UNION ALL
SELECT 'websitenews' AS table_name,COUNT(*) AS exact_rows FROM `websitenews`
UNION ALL
SELECT 'websitevote' AS table_name,COUNT(*) AS exact_rows FROM `websitevote`;
CHECKSUM TABLE `accounts`,`bugs`,`characters`,`chatlogging`,`cq_map`,`droprules`,`dyna_rank_rec`,`events`,`eventspawns`,`friend`,`guild`,`guildattr`,`item`,`itemaddition`,`itemrefine`,`items`,`itemtype`,`levexp`,`message`,`mobspawns`,`mobspawnsold`,`monsterinfos`,`monsterinfosold`,`news`,`nobility`,`npcs`,`npcscript`,`patch_notes`,`portals`,`proficiency`,`refinery`,`refinerytype`,`skills`,`sobs`,`spellinfo`,`title`,`vote`,`vote2`,`website`,`websitefaq`,`websitenews`,`websitevote` EXTENDED;
