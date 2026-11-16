# Windows 11 development setup

The assistant owns build/test troubleshooting; these instructions are a
reproduction record, not a requirement that the user know C#.

1. Install official Microsoft .NET SDK 10.0.404 x64. `global.json` pins it and
   disables prereleases. Runtime alone is insufficient.
2. Extract only the fresh solution. Do not merge legacy `bin`/`obj`, OpenSSL/MySQL
   DLLs, account files, clients or machine-specific configs into it.
3. From PowerShell at the solution root run:

```powershell
dotnet restore ClassicEvolution.sln --locked-mode
dotnet build ClassicEvolution.sln -c Release --no-restore
dotnet test ClassicEvolution.sln -c Release --no-build --no-restore
dotnet run --project src/ClassicEvolution.Server -c Release --no-build -- --check-config config/server.json
dotnet run --project src/ClassicEvolution.Server -c Release --no-build -- --show-rules
```

Expected config output: gameplay profile `classic-5165`, candidate client `null`
unless explicitly under investigation, live protocol selection `undecided`, Old
Jump pending and client compatibility false. This is an offline constraint check.

The fresh code is managed and opens no network port. Do not install or run an
archived launcher/server to make tests pass. Later client tests use a separate,
isolated folder, dummy accounts, exact hashes and loopback-first networking.

Windows 11 has not yet been tested in this task. Record OS build, SDK, code hash,
test logs and selected client hash when gate V2 is executed.

For the isolated physical 5517 experiment, do not use this general build list as
a client procedure. Follow `PHASE_6_WINDOWS_GMTEST.md` and its hash-checking
scripts. They bind only loopback, never launch the client and never log payloads.
