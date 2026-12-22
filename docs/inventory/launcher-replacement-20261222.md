# What the old launcher does and how the new one replaces it (2026-12-22)
Read-only: files were streamed from `-NewGeneration-.rar` and compared with the open source of a hook of the same family (`ClientCandidates\ConquerLoader-v1.0.1.0\Source\ConquerLoader-1.0.1.0\ConquerHook\CLHook.cpp`). Nothing was run.

| Step in `-NewGeneration-.exe` + `CSV3Hook.dll` | Evidence | Replacement without touching the client |
|---|---|---|
| Starts `Conquer.exe blacknull` | string in the exe; imports CreateProcessA, VirtualAllocEx, WriteProcessMemory, CreateRemoteThread | Start the same file with the same argument, normally |
| Loads CSV3Hook.dll into the running game | the same imports; this technique is what Defender names Trojan:Win32/Patcher | Not needed |
| Hooks `connect`: ports 9950-9970 go to host and port from csv3config.ini | compares with 9950 and 9970 | Server.dat holds one address for all 121 servers, 184.175.115.24. Give that address to this PC and forward 9959 and 9960 to the local login server |
| Hooks `_snprintf` and `send`: appends the typed password at byte 72 of the login packet and encrypts the packet again with the fixed old login cipher, so the server can read the password | its send hook appends the captured password at buffer + 0x48 | Not needed: the present Login server speaks the client's own SRP6 login |

- The exe imports only KERNEL32 and USER32, the hook also WS2_32. No download, autostart or registry function is among the imports; the registry names in the strings sit next to MSPDB100.DLL, as in the Visual C++ debug runtime. That explains the detection; it does not prove the files are harmless.
- The new launcher must not inject, patch or hide anything, and must never depend on a Defender exclusion.

## Launcher gate after this unit
All 23 program files of the staged client were put through the built launcher's own trust check: 22 allowed, 1 refused (Assist.dll, owner rule: Windows Sandbox only). Before: 19 allowed, 4 refused. Pin tests 12/12: exact files accepted, a wrong file and all six swapped names refused.

## Still in the way of Play
- `BlockedInstallationPins.cs`: `EndpointConfiguration` is empty, so the client check refuses Play every time. `Arguments` is empty too; the old launcher passes `blacknull`.
- All of this comes from reading the files. Only a real run proves that the client starts and logs in this way.
- 184.175.115.24 is not assigned on this PC and no loopback adapter of the kind the old script asks for is installed.
