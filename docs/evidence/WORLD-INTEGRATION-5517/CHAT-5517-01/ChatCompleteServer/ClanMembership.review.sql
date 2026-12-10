-- CHAT-5517-01: additive schema for original 5517 family membership contract.
-- Source: local FoxConquer5517 zf.sql and DbFamily/DbFamilyMember mappings.
-- No existing table altered or data inserted. Apply only after schema preflight
-- and backup in the designated isolated realm. Never import foreign UIDs.
CREATE TABLE IF NOT EXISTS cq_family (
  id INT UNSIGNED NOT NULL AUTO_INCREMENT,
  name VARCHAR(35) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL DEFAULT '',
  announce VARCHAR(128) NOT NULL DEFAULT '',
  leader_id INT UNSIGNED NOT NULL DEFAULT 0,
  leader_name VARCHAR(15) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL DEFAULT '',
  money INT NOT NULL DEFAULT 0,
  del_flag TINYINT UNSIGNED NOT NULL DEFAULT 0,
  amount INT UNSIGNED NOT NULL DEFAULT 0,
  enemy0 INT UNSIGNED NOT NULL DEFAULT 0,
  enemy1 INT UNSIGNED NOT NULL DEFAULT 0,
  enemy2 INT UNSIGNED NOT NULL DEFAULT 0,
  enemy3 INT UNSIGNED NOT NULL DEFAULT 0,
  enemy4 INT UNSIGNED NOT NULL DEFAULT 0,
  ally0 INT UNSIGNED NOT NULL DEFAULT 0,
  ally1 INT UNSIGNED NOT NULL DEFAULT 0,
  ally2 INT UNSIGNED NOT NULL DEFAULT 0,
  ally3 INT UNSIGNED NOT NULL DEFAULT 0,
  ally4 INT UNSIGNED NOT NULL DEFAULT 0,
  occupy INT UNSIGNED NOT NULL DEFAULT 0,
  occupy_days INT UNSIGNED NOT NULL DEFAULT 0,
  level TINYINT UNSIGNED NOT NULL DEFAULT 0,
  bp_tower TINYINT UNSIGNED NOT NULL DEFAULT 0,
  PRIMARY KEY (id),
  UNIQUE KEY uq_family_name (name),
  KEY ix_family_money (money),
  KEY ix_family_amount (amount)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
CREATE TABLE IF NOT EXISTS cq_family_attr (
  id INT UNSIGNED NOT NULL,
  family_id INT UNSIGNED NOT NULL DEFAULT 0,
  money INT UNSIGNED NOT NULL DEFAULT 0,
  `rank` SMALLINT UNSIGNED NOT NULL DEFAULT 0,
  join_date INT UNSIGNED NOT NULL DEFAULT 0,
  PRIMARY KEY (id),
  KEY ix_family_attr_members (family_id, id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
