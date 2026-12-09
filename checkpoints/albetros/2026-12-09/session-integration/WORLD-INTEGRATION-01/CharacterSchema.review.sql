-- REVIEW ONLY: schema repair proposal for the verified legacy snapshot.
-- Apply only after an authorized backup, graceful server shutdown, and live
-- audit confirms BOTH columns absent and both nobility tables empty.
-- MySQL ALTER TABLE commits implicitly; no transaction rollback guarantee.
-- If either column exists, or nobility records exist, reconcile first.
-- Do not run this file on a production database.
ALTER TABLE albetros_recovery_task02_20261129.characters
  ADD COLUMN Language VARCHAR(8) NOT NULL DEFAULT 'xxx',
  ADD COLUMN Donation BIGINT NOT NULL DEFAULT 0;
-- xxx is the existing Language enum "Not chosen"; existing NPC code accepts it.
-- Donation is Int64 in PullLogin and is also written by the Player property.