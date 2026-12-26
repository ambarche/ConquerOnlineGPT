-- CF1: what the Confiscator keeps. The thing stays in items with its owner at position 250; ItemUID NULL means redeemed, the CPs wait for the hunter.
-- Added by the owner with Add-DetainedItems.cmd, which makes a copy of the database first. No other table is changed.
CREATE TABLE DetainedItem (
  ID INT UNSIGNED NOT NULL AUTO_INCREMENT,
  ItemUID INT NULL,
  LoserUID INT UNSIGNED NOT NULL,
  LoserName VARCHAR(32) NOT NULL,
  HunterUID INT UNSIGNED NOT NULL,
  HunterName VARCHAR(32) NOT NULL,
  Price INT UNSIGNED NOT NULL,
  DetainedAt INT UNSIGNED NOT NULL,
  PRIMARY KEY (ID),
  UNIQUE KEY UX_DetainedItem_Item (ItemUID),
  KEY IX_DetainedItem_Loser (LoserUID),
  KEY IX_DetainedItem_Hunter (HunterUID),
  CONSTRAINT FK_DetainedItem_Item FOREIGN KEY (ItemUID) REFERENCES items (UID) ON DELETE CASCADE
) ENGINE=InnoDB;
