-- REVIEW ONLY: do not execute against live or unknown schema.
-- Requires owner-approved isolated realm migration, backup and paused writers.
-- Historical Characters.UID is the PK and Characters/Items use InnoDB.
-- Verify the actual schema and column absence, record pre-migration row count.
-- Step 1: existing characters remain NULL (unknown eligibility); no backfill.
ALTER TABLE Characters ADD COLUMN NovicePackClaimed TINYINT UNSIGNED NULL DEFAULT NULL;
-- Verify all existing rows have NULL and count is unchanged before step 2.
-- Step 2: only fresh character inserts after the controlled cutover get 0.
-- Imports/restores must preserve marker or explicitly use NULL for unknown history.
-- Never rerun the migration or reset claimed rows to 0.
ALTER TABLE Characters ALTER COLUMN NovicePackClaimed SET DEFAULT 0;
-- After isolated qualification: 0 = eligible, 1 = claimed, NULL = unknown/denied.
-- No historical grant inference based on level, current map or inventory.
-- Rollback of a deployed schema requires a reviewed backup/reconciliation plan:
-- do not drop the marker after any claim has been granted.
