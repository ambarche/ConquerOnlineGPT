NEXT ACTION: Run tools/Invoke-Cp03StartStop.ps1 -Interactive with the existing isolated ce_cp03_local password; inspect CP03/result.json; qualify Start/Stop before resolving native Play endpoint.
# Current state
- Prior HEAD d770ffe; current checkpoint via git log -1. Assembly/runtime staging PASS (60 assemblies, 1094 data files, 8 configs, 2 native map pins).
- Prior owner run created isolated schema (42 tables, 19 procedures, zero accounts/characters); actual launcher log confirms MySqlHandler rejected the old hardcoded DB scope at Game startup. Login not started.
- Cp03DbScope config guard and exact connector rebuild PASS; 11/11 offline fixture assertions. Handler SHA256 636F578C716FDF7F3C0E09CEC008F2C4A327471F23D5D88B2FFDBAB16FABC5F9.
- Isolated launcher Build-v2 PASS; SHA256 915AADB658125631C3942F41662E9EF5D12BF941F9B55CC7489B8B148663E1BF. Both handler pins and scope/config pins generated from build outputs. Runtime-v2 only; original staging preserved.
- Rerun validates existing exact table/procedure names and DB identity with dedicated credential; no DDL/root prompt. Phase-specific reason codes and last five allowlisted log lines implemented. Live validation UNVERIFIED.
- First pending step Credentials: ISOLATED_CREDENTIAL_REQUIRED. Start/Stop not run on v2; native endpoint pin empty, Play UNVERIFIED. No active realm changes or credential copying.
- Packages 1-15 and 17 UNVERIFIED; 16 N/A; 18 parked.
