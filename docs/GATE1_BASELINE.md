# OWNER GATE 1: cumulative native build - 2026-12-22
BUILD PASS, LIVE SESSION UNVERIFIED: one Git source tree has 146 Game, 11 Login and 11 Launcher files. Final T68 response file was materialized ONCE (not a T44-T68 re-apply loop). See cp03-native-cumulative-source-manifest-20261222.json.
One output folder: build/ClassicEvolution.Native; no original runtime or client modified. All generated binaries, dependencies and credentials remain out of Git. Reuse rights outside owner private repo remain UNVERIFIED.
Game SHA256 37E09BC08CBBBE71C3B07665992841E787D99F8E8543DD86023817A8EBC62656; warnings=4 (historical).
Login SHA256 E7FAF1456403CAC10D801217FF0309952A79C2AC55AD6AFE1EE5214A0481A860; warnings=0.
Launcher SHA256 ABE8B9490DE4F9818027EEA23ECA767C1443B5CBA8419D409CAAFD6E829271AD; warnings=0.
The build generates RuntimePins.Generated.cs from its own just-built Game/Login/Core/dependency/config SHA256 values, then compiles the launcher. No hardcoded earlier Game/Login SHA values in active launcher source.
Game/Login/Launcher build PASS, source-bound checks 10/10 PASS including pin-match and tampered-digest negative guard. No running server baseline was demonstrated.
ONE self-contained Windows PowerShell command to reproduce build and checks:
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "D:\CQ GPT\ConquerOnlineGPT-CP03\scripts\Build-ClassicEvolutionBaseline.ps1"
NO CLIENT LAUNCH: real Game/Login+MySQL startup, SQL readback, login/world, and Twin City remain UNVERIFIED.
Gate2 rebuilt this launcher with exact owner-derived SHA exceptions; actual Verify files still FAIL at Assist.dll. No live deployment.
