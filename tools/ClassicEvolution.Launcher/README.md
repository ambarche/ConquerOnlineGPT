# Classic Evolution private launcher

Single launcher owner for the existing WindowsLogin GMTest client.

- First run installs or repairs the four approved files from a verified local cache or the private HTTP patch host (127.0.0.1:18765).
- The launcher build pins the exact release manifest SHA-256 and runtime host SHA-256. Files are allowlisted, downloaded with bounded size/time and retry, verified before replacement, and the installation is verified before launch.
- The optional runtime bundle includes the local reviewed Microsoft .NET host, required shared runtimes and accompanying notices. The launcher supports a relative runtime path.
- PatchHost.exe takes the approved release directory; the `--test-interrupt` flag deliberately interrupts the first DLL transfer for private acceptance testing only. Do not expose this host publicly.
- The preview client connects to the existing GMTest server at port 18080. It is not the original Conquer client and cannot be used to claim Albetros compatibility.

## Modes

`--patch`: install/update/repair without opening a window.

`--check`: verify the installed target only.

`--startup-test`: patch, open the actual Windows client, verify responsive window and close normally.

No arguments: graphical launcher with progress display, automatic update, Repair / Update and Play.

## Release boundaries

This is a fixed-build private distribution, not a signed rolling production channel. A new target release requires a rebuilt launcher with a new manifest pin. Production self-update, authenticated public HTTPS distribution, mandatory version enforcement in the game server, final graphics/runtime compatibility, full game packaging, clean-machine validation and original-client login/world are not delivered. The runtime host pin does not verify every runtime DLL. No third-party Conquer binaries or assets may be added to the package.
