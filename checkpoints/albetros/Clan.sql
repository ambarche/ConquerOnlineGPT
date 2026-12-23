-- Clans of the 5987 client. Made once by the owner with Add-ClanTables.cmd in the test realm, after a backup.
-- member_rank: 100 leader, 10 member, 11 spouse of the member mate_of. kind: 1 ally (one row for each side), 2 enemy.
CREATE TABLE clan (
  id INT UNSIGNED NOT NULL AUTO_INCREMENT,
  name VARCHAR(16) CHARACTER SET latin1 COLLATE latin1_swedish_ci NOT NULL,
  announce VARCHAR(127) CHARACTER SET latin1 COLLATE latin1_swedish_ci NOT NULL DEFAULT '',
  money BIGINT UNSIGNED NOT NULL DEFAULT 0,
  level TINYINT UNSIGNED NOT NULL DEFAULT 0,
  tower TINYINT UNSIGNED NOT NULL DEFAULT 0,
  created INT UNSIGNED NOT NULL,
  PRIMARY KEY (id),
  UNIQUE KEY UQ_clan_name (name)
) ENGINE=InnoDB;
CREATE TABLE clanmember (
  uid INT UNSIGNED NOT NULL,
  clan_id INT UNSIGNED NOT NULL,
  member_rank SMALLINT UNSIGNED NOT NULL,
  donation BIGINT UNSIGNED NOT NULL DEFAULT 0,
  mate_of INT UNSIGNED NOT NULL DEFAULT 0,
  joined INT UNSIGNED NOT NULL,
  PRIMARY KEY (uid),
  KEY IX_clanmember_clan (clan_id),
  CONSTRAINT FK_clanmember_clan FOREIGN KEY (clan_id) REFERENCES clan (id)
) ENGINE=InnoDB;
CREATE TABLE clanrelation (
  clan_id INT UNSIGNED NOT NULL,
  other_id INT UNSIGNED NOT NULL,
  kind TINYINT UNSIGNED NOT NULL,
  PRIMARY KEY (clan_id, other_id),
  KEY IX_clanrelation_other (other_id),
  CONSTRAINT FK_clanrelation_clan FOREIGN KEY (clan_id) REFERENCES clan (id),
  CONSTRAINT FK_clanrelation_other FOREIGN KEY (other_id) REFERENCES clan (id)
) ENGINE=InnoDB;
