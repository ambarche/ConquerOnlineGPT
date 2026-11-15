> Historical snapshot. Superseded by current PROJECT_SPEC.md and STATUS.md.

# Windows 11 development setup

1. Install official Microsoft .NET **SDK 10.0.404 x64**. `global.json` pins the
   feature band and permits newer patch releases within it; prereleases are off.
   Check `dotnet --list-sdks`. An IDE is optional; use one that supports .NET 10.
2. Extract this clean solution into a user-owned development directory. Preserve
   the `src`, `tests`, `config`, `docs` and `scripts` hierarchy. Do not merge legacy
   `bin`/`obj`, MySQL/OpenSSL DLLs, account files or machine configuration into it.
3. In PowerShell at the solution root, run the restore/build/test commands in
   README.md or `& .\scripts\verify.ps1` if your normal script policy permits it.
   There is no need to disable execution policy: the individual `dotnet` commands
   are sufficient. NuGet access is required for the first test-package restore.
4. Verify `--check-config` reports 5165, pending Old Jump and `false` client
   verification. The output is a project constraint check, not a network test.
5. Inspect the synthetic frame using README.md's command. Expected type 4660,
   declared length 8, payload 4 bytes, wire length 16, compatibility unverified.

The clean code is fully managed and does not require .NET Framework 3.5/4.0,
Visual Studio 2008, an archived launcher, database server or administrator rights.
No service or port is opened by this phase. Later local networking should start
with loopback only; port numbers and endpoints need client evidence before being
treated as correct 5165 configuration.

## Troubleshooting

- Missing SDK: compare `dotnet --info`/`--list-sdks` with `global.json`; installing
  Runtime alone does not supply a compiler.
- Locked restore failure: inspect the NuGet/proxy error or package mismatch.
  Do not silently remove lock files or add legacy DLLs to bypass it.
- Configuration failure: fields are camelCase, required, unique, exact and typed;
  use `config/server.json` as the baseline. `clientCompatibilityVerified` must be
  false and `protocolVersion` must be 5165.
- Incomplete frame or replay error: the diagnostic expects decrypted post-handshake
  game bytes, including the eight-byte trailer; encrypted TCP/PCAP/auth/handshake
  inputs are different formats.

Windows commands are provided for reproduction but were not executed on Windows
in this task. Save OS build, SDK version, build/test output and the source artifact
hash when that validation is performed.
