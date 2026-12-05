-- Aggregate only; never select account names, passwords, tokens or row identifiers.
START TRANSACTION READ ONLY;
SELECT DATABASE()='albetros_recovery_task02_20261129' AS expected_schema;
SELECT Permission,COUNT(*) AS account_count FROM accounts GROUP BY Permission ORDER BY Permission;
COMMIT;
