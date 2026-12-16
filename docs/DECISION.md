# CP03 Native5987 and isolated database decision (2026-12-16)
- Preserve original NewGeneration 5987 and Albetros; 5517/G parked; endpoint/old loader contract remains UNVERIFIED, never bypass Defender.
- Connector reads launcher-pinned cp03-db-scope.cfg, requires exact configured schema/user, loopback 127.0.0.1, nonempty secret and dedicated ce_cp03 namespace; root and denied active/recovery schemas are rejected with DB_SCOPE_* codes.
- Build derives new handler/config pins from verified isolated outputs; originals unchanged. Existing schema validation is read-only; no import, root prompt or secret persistence.
- Historical launcher findings remain in Git history; runtime Start/Stop and Play require separate recorded acceptance.
