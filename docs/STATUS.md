NEXT ACTION: CP03: prepare clean dedicated test schema ce_cp03_native5987_test (42 tables/19 routines expected; review seed data, no existing account data), then adapt launcher to staged paths and dedicated identity; qualify Start/Stop.
# Current state
- Prior HEAD 48d5fd2; current checkpoint via git log -1. Assembly stage PASS: 195/195 existing input pins, generated Game receipt match, 60 assembly mappings, 18 direct non-framework refs.
- Runtime file staging PASS: tools/Stage-Cp03RuntimeFiles.ps1 exit 0; 1094 data files, 8 configurations, 2 Native5987 map pins verified in existing Candidate/Game and Candidate/Login.
- Isolated config uses ce_cp03_native5987_test, ce_cp03_local, 127.0.0.1 DB host and historical 169.254.68.168 game endpoint. Password placeholder only; no credentials copied.
- Existing launcher still targets original Albetros source and recovery DB; must adapt path, identity, config pins and grants before starting. No server or launcher executed.
- Existing PORT-02 Initialize-NewRealm.sql has 42 CREATE TABLE, 19 CREATE PROCEDURE, 46216 INSERT statements; seed safety and routine definers UNVERIFIED; no import or DB changes.
- Existing MySQL listener 3306; game/login ports were free during read-only check. Prior rightsComplete=false; runtime/dynamic binding and deployment remain UNVERIFIED.
- Old loader Defender read denied previously; EndpointConfiguration remains empty; exact native endpoint/launch args UNVERIFIED.
- Packages 1-15 and 17 UNVERIFIED; 16 N/A; 18 parked. Original folders, active realm untouched. Desktop Commander reported 99% quota.
