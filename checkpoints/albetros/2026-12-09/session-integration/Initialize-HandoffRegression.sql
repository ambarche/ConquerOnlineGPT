-- Execute only as an authorized local database administrator.
-- Creates a fresh dedicated database; never imports or touches live accounts.
CREATE DATABASE ce_handoff_regression_20261209 DEFAULT CHARACTER SET latin1;
CREATE TABLE ce_handoff_regression_20261209.accounts (
 UID int NOT NULL AUTO_INCREMENT, username varchar(16) NOT NULL,
 password varchar(16) NOT NULL, email varchar(40) DEFAULT NULL,
 emailver varchar(20) DEFAULT NULL, emailstatus int NOT NULL DEFAULT 0,
 answer varchar(22) DEFAULT NULL, question varchar(55) DEFAULT NULL,
 Permission int NOT NULL DEFAULT 1, Hash int DEFAULT NULL,
 Timestamp int unsigned NOT NULL DEFAULT 0, PRIMARY KEY (UID,username)
) ENGINE=InnoDB;
CREATE USER 'ce_handoff_regression'@'127.0.0.1' IDENTIFIED BY RANDOM PASSWORD REQUIRE SSL;
GRANT SELECT, INSERT, UPDATE, DELETE ON ce_handoff_regression_20261209.accounts TO 'ce_handoff_regression'@'127.0.0.1';
-- Keep the generated password locally. Do not paste it into chat or logs.