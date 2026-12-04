-- Candidate migration only. Apply only to an authorized isolated database after schema review.
-- Item attributes stay in Items. Owner=0 + receipt is the durable escrow identity.
CREATE TABLE GroundItemEscrow (
  ItemUID INT NOT NULL,
  SourceUID INT NOT NULL,
  MapID INT UNSIGNED NOT NULL,
  X SMALLINT UNSIGNED NOT NULL,
  Y SMALLINT UNSIGNED NOT NULL,
  LootOwner INT UNSIGNED NOT NULL,
  CreatedTicks BIGINT NOT NULL,
  ExpiresTicks BIGINT NOT NULL,
  PRIMARY KEY (ItemUID),
  KEY IX_GroundItemEscrow_Expiry (ExpiresTicks),
  CONSTRAINT FK_GroundItemEscrow_Item FOREIGN KEY (ItemUID) REFERENCES items (UID)
) ENGINE=InnoDB;
-- Read-only recovery inventory; do not automatically delete expired or orphaned receipts.
-- SELECT e.*, i.ID, i.Amount, i.Position, i.Owner FROM GroundItemEscrow e JOIN items i ON i.UID=e.ItemUID;
