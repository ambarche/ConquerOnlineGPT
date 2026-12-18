# Native5987 NotSigned static PE audit — 2026-12-18

Scope: 26 unsigned PE files from isolated 51,542-file Native5987 stage; no binaries executed. Static import parser only: dynamic APIs/call sites remain [UNVERIFIED].
Policy: hash pin only when exact hash is present in >=2 independent release-client roots, no PE import classified as hook or injection, and static Conquer.exe dependency/reference established. The absence of strings alone does not prove runtime nonuse.
Conquer.exe directly imports Assist.dll; 5987 Assist.dll exports 16 names vs 2 in 5517/5615. Cross-version binary compatibility is [UNVERIFIED]; no substitution authorized.

| Relative | SHA256 | Company / FileVersion | Conquer: import / strings | hook / injection imports | process APIs | network APIs | identical independent roots | Decision |
|---|---|---|---|---|---|---|---|---|
| Assist.dll | 11971E631029049041E053D40337E5A80C3E09A13E5A57E681868E57D0BB8568 | - / - | I/S | H:- I:- | KERNEL32.dll!CreateToolhelp32Snapshot;KERNEL32.dll!Process32First;KERNEL32.dll!Process32Next;KERNEL32.dll!TerminateProcess | - | 6090 | RETAIN; BLOCKED |
| AutoPatch.exe | 27568CF465C61C7DC86E6EC89664408D2D4FA61926F0F133A4032D9691A9A3E9 | - / 3, 9, 5, 1 | -/- | H:USER32.dll!CallNextHookEx;USER32.dll!SetWindowsHookExA;USER32.dll!UnhookWindowsHookEx I:- | KERNEL32.dll!CreateProcessA;KERNEL32.dll!CreateToolhelp32Snapshot;KERNEL32.dll!Process32First;KERNEL32.dll!Process32Next;KERNEL32.dll!TerminateProcess | - | 5517,5615,6090 | EXCLUDE |
| AutoPatchRestart.exe | 27568CF465C61C7DC86E6EC89664408D2D4FA61926F0F133A4032D9691A9A3E9 | - / 3, 9, 5, 1 | -/- | H:USER32.dll!CallNextHookEx;USER32.dll!SetWindowsHookExA;USER32.dll!UnhookWindowsHookEx I:- | KERNEL32.dll!CreateProcessA;KERNEL32.dll!CreateToolhelp32Snapshot;KERNEL32.dll!Process32First;KERNEL32.dll!Process32Next;KERNEL32.dll!TerminateProcess | - | - | EXCLUDE |
| C3_CORE_DLL.dll | 9730E9F0F526FD606B81CD440799A21F36A297A1019AF7539F0BC3CFE7F98CBB | - / - | -/- | H:- I:- | - | - | 5615,6090 | PIN-CANDIDATE |
| CSV1Hook.dll | 77382BF3DED626ECED06DDE897D8633F001293C23BE034988F40EBA905A71947 | - / - | -/- | H:- I:KERNEL32.dll!WriteProcessMemory | KERNEL32.dll!ReadProcessMemory;KERNEL32.dll!TerminateProcess | - | - | EXCLUDE |
| CSV3Hook.dll | 5D928B7C229E8FC8D479FC86E648DC9BBB07B73F4E0556A4B1CCF1CD33EB68E1 | - / - | -/- | H:- I:KERNEL32.dll!WriteProcessMemory | KERNEL32.dll!ReadProcessMemory;KERNEL32.dll!TerminateProcess | - | - | EXCLUDE |
| DataThread.dll | AF2A283415B3279B677C71581DD75E297D240B5384AEF0805F15EDCA0A33DCC2 | - / - | -/- | H:- I:- | KERNEL32.dll!TerminateProcess | - | 5087,5517,5615,6090 | PIN-CANDIDATE |
| Flash.ocx | 94058FE5343D8D76D313998E1DB44A0BEDD47184B132FA6C3ACE021CB665D703 | Macromedia, Inc. / 7,0,14,0 | -/S | H:- I:- | KERNEL32.dll!CreateProcessA | WININET.dll!HttpOpenRequestA;WININET.dll!HttpSendRequestA;WININET.dll!InternetConnectA;WININET.dll!InternetOpenA;urlmon.dll!RegisterBindStatusCallback | 5087,5517,5615,6090 | EXCLUDE |
| GameInput.dll | EA2968D4362C188156B1D54669B35F1035BD1A4EA0FDA21CAED1E1168D36E1C8 | - / - | -/- | H:- I:- | - | - | 5087,5517,5615,6090 | EXCLUDE |
| GameRole.dll | CC443BB1DE38A12A2FA8CE2BB72C6E698AE3CEAF1A33484CB4E8566CB822C428 | - / - | -/- | H:- I:- | - | - | 5087,5517,5615,6090 | EXCLUDE |
| graphic.dll | 2216C852550998CF0F899F9EEFC009D63D18A939EB23F8BF91E237EBF512E579 | - / - | I/S | H:- I:- | - | - | 5615,6090 | PIN-CANDIDATE |
| GraphicData.dll | 4CAFD5D8C959AD520933FF9FC36ECF7745779BC3A94226450D0C8919BCB0FD58 | - / - | I/S | H:- I:- | - | - | 5615,6090 | PIN-CANDIDATE |
| mfc42.dll | 721232B09C0431B57B2C5D5147114C6A139EA8D2CE98F5644013132DE7C66BCF | Microsoft Corporation / 6.02.4131.0 | -/- | H:USER32.dll!CallNextHookEx;USER32.dll!SetWindowsHookExA;USER32.dll!UnhookWindowsHookEx I:- | KERNEL32.dll!TerminateProcess | - | 5087,5517,5615,6090 | EXCLUDE |
| msvcp60.dll | FED76003F544525783796A22A07B190A8340874C11B5CF1999196C697D51E154 | Microsoft Corporation / 6.02.3104.0 | -/- | H:- I:- | KERNEL32.dll!TerminateProcess | - | 5087,5517,5615,6090 | PIN-CANDIDATE |
| ndCompress.dll | 6C80E3F49FCF561E6A0B52F9B4C81D1D07B22085F7864EE4CFD30DD10F6B3B12 | Igor Pavlov / 4.65 | -/- | H:- I:- | - | - | 5517,5615,6090 | EXCLUDE |
| Net.dll | 89FC6BD533530684ACA82DEE5748CCEA06BC0918986E057E6E158505A49FB3B0 | - / 1, 0, 0, 1 | -/S | H:USER32.dll!CallNextHookEx;USER32.dll!SetWindowsHookExA;USER32.dll!UnhookWindowsHookEx I:- | KERNEL32.dll!TerminateProcess | - | 5087,5517,5615,6090 | RETAIN; BLOCKED |
| Role3D.dll | 6ACD3E5C1FC87D0BE4A843DDD726EF62CF067F2D07C2344652434572B8CB235C | - / - | I/S | H:- I:- | - | - | 5615,6090 | PIN-CANDIDATE |
| TimeDelay.exe | 9B5DAC858DF162048A4DDCCC204AA0331AC7A30E6AFCD03BDCD079B1B81B2198 | - / 1, 0, 0, 1 | -/- | H:- I:- | - | - | 5087,5517,5615,6090 | EXCLUDE |
| TqPackage.dll | BEA784D2B7F697D180F63847F9B7CD91B19493A6BC36056E5B7E51D922369EA1 | - / - | -/- | H:- I:- | - | - | 5615,6090 | PIN-CANDIDATE |
| TqPackageWdf.dll | 51312489C69CE51205CF2B84768A2BC875468E1177B092FED0ACA0B1EE14C571 | - / - | -/- | H:- I:- | - | - | 5517,5615,6090 | PIN-CANDIDATE |
| tqwea.dll | 2EB570F40A6D4884DC5C5B8684743DFCB846DC9B4BA51A1C499B0D38FCBF26B9 | - / - | -/- | H:USER32.dll!CallNextHookEx;USER32.dll!SetWindowsHookExA;USER32.dll!UnhookWindowsHookEx I:- | KERNEL32.dll!TerminateProcess | WININET.dll!InternetConnectA;WININET.dll!InternetOpenA | 6090 | EXCLUDE |
| Help\credit.exe | DF75C318347FB05F9FD684B582035A62D7495CB738B14D2D133601461DF64CF4 | Macromedia, Inc. / 6,0,21,0 | -/- | H:- I:- | KERNEL32.dll!CreateProcessA | - | 5087,5517,5615,6090 | EXCLUDE |
| ini\DatCryptor.exe | 39AC7C97D8274B5864F58BAA0EC6ECB0C4C109AE5001D2E2CCA629DD9F1D81BE | - / 1.0.0.0 | -/- | H:- I:- | - | - | - | EXCLUDE |
| Microsoft.VC90.CRT\msvcm90.dll | 866F51D4416B6A0BFBE8442CC8C1716152E4C3EE3137C375D05185E8171096A7 | Microsoft Corporation / 9.00.30729.1 | -/- | H:- I:- | KERNEL32.dll!TerminateProcess | - | 5615,6090 | EXCLUDE |
| Microsoft.VC90.MFC\mfcm90.dll | 57B6FF7F254EF62B2E7277CE4438BA21E7B92CDB5066BC6615ADA65DC3CE6FD8 | Microsoft Corporation / 9.00.30729.01 | -/- | H:- I:- | KERNEL32.dll!TerminateProcess | - | 5615,6090 | PIN-CANDIDATE |
| Microsoft.VC90.MFC\mfcm90u.dll | FB7BEEA50B6404F3BE9567041F294469195C7378106EF39E85B5B950EBF93EFF | Microsoft Corporation / 9.00.30729.01 | -/- | H:- I:- | KERNEL32.dll!TerminateProcess | - | 5615,6090 | EXCLUDE |

Results: 26 NotSigned files; 9 proposed specific hashed dependency exceptions, but no active launcher promotion until full Verify passes.
The 5987 Assist.dll has one independent matching source (6090), and is required by the Conquer.exe PE import table; it must remain rejected by trust gate.
CSV1Hook/CSV3Hook import WriteProcessMemory; banned. -NewGeneration-.exe was already absent from previous stage; never copied into new stage.
Direct native endpoint mapping, signed UnknownError dependencies, and complete startup compatibility remain [UNVERIFIED].
